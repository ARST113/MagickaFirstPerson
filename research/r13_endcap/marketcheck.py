"""Offline test of the actual C# transforms and visibility of the Havindr riverside houses."""
import hashlib
import math,numpy as np, json,csv
from pathlib import Path
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/Havindr'
name='havindr_s3'
fields=json.loads((src/(name+'.export.json')).read_text(encoding="utf-8-sig"))
roots={r['id']:r for r in fields['roots']}
v=[None]
faces={}
for ln in open(src/(name+'.obj')):
 if ln.startswith('o root_'):r=int(ln.split('_')[1]);faces[r]=[]
 elif ln.startswith('v '):v.append(list(map(float,ln.split()[1:4])))
 elif ln.startswith('f '):faces[r].append([int(k.split('/')[0])for k in ln.split()[1:]])
v=np.asarray([[0,0,0]]+v[1:])
tris={r:v[f]for r,f in faces.items() if f}
def box(ts):return np.round([ts.reshape(-1,3).min(0),ts.reshape(-1,3).max(0)],2).tolist()
nav=np.loadtxt(here.parent/'r13_map'/(name+'-nav.tsv'),skiprows=1,usecols=range(1,10)).reshape(-1,3,3)
pts={k[1]:np.array(k[2:5],float) for k in list(csv.reader(open(here.parent/'r13_map'/(name+'.tsv'),encoding='utf-8-sig'),delimiter='\t'))[1:]}
def basis(deg):
 a=np.radians(deg);return np.array([[np.cos(a),0,-np.sin(a)],[0,1,0],[np.sin(a),0,np.cos(a)]])
axes=basis(0)
local={k:ts@axes for k,ts in tris.items()}
lv=nav@axes
lp={k:v@axes for k,v in pts.items()}
def hits(tri,origin,dirs,far=128):
 # Batch Moller-Trumbore in camera space. Rays and vertices are in XNA order.
 a,b,c=tri.transpose(1,0,2)
 e1=b-a;e2=c-a
 normal=np.cross(e1,e2)
 delta=origin-a
 sided=np.sign(np.einsum('ij,ij->i',-normal,delta))[:,None]
 n1=np.cross(delta,e2)*sided
 n2=np.cross(e1,delta)*sided
 n3=normal*sided-n1-n2
 s=-np.einsum('ij,ij->i',normal,delta)*sided[:,0]
 out=[];idx=[]
 for p in range(0,len(dirs),512):
  rays=dirs[p:p+512]
  uv=np.einsum('ij,kj->ik',n1,rays)
  mask=uv>=-1.e-7
  mask&=np.einsum('ij,kj->ik',n2,rays)>=-1.e-7
  mask&=np.einsum('ij,kj->ik',n3,rays)>=-1.e-7
  mask&=s[:,None]>1.e-8
  j,k=np.where(mask)
  dep=s[j]/np.maximum(1.e-10,np.einsum('ij,ij->i',normal[j]*sided[j],rays[k]))
  dep[dep<=1.e-3]=far+1
  depth=np.full(len(rays),float(far))
  np.minimum.at(depth,k,dep)
  part=np.full(len(rays),-1)
  valid=(dep>1.e-3)&(dep==depth[k])&(s[j]>1.e-8)
  part[k[valid]]=j[valid]
  out.append(depth); idx.append(part)
 return np.concatenate(out),np.concatenate(idx)
cap=[];orig=[]
for row in np.loadtxt(here/'matrix3market.txt'):
 r,s,n=row[:3].astype(int)
 assert roots[r]['index_start']==0 and roots[r]['effect']=='RenderDeferredEffect' and roots[r]['visible_in_game']
 assert s+n<=len(tris[r])
 mat=row[3:15].reshape(4,3)
 world=tris[r][s:s+n]@mat[:3]+mat[3]
 assert (world>=row[15:18]).all() and (world<=row[18:]).all()
 cap.append(world@axes)
 orig.append(r)
def pieces(k):
 t=tris[k]
 e={}
 n=np.arange(len(t))
 def find(a):
  while a!=n[a]:n[a]=n[n[a]];a=n[a]
  return a
 for i in range(len(t)):
  for pt in t[i].round(3):
   q=tuple(pt)
   if q in e:n[find(i)]=find(e[q])
   else:e[q]=i
 g={}
 for i in range(len(t)):g.setdefault(int(find(i)),[]).append(i)
 return list(sorted(g.values(),key=lambda z:z[0]))
models=[(27,1794,30.),(27,2786,15.),(30,194,15.),(30,1134,-.6773),(28,1279,29.0123),(33,2200,9.0164),(13,821,6.2102)]
fcs={}
for k,start,deg in models:
 t=tris[k][next(i for i in pieces(k) if i[0]==start)]@basis(-deg)
 c=.5*(t.reshape(-1,3).min(0)+t.reshape(-1,3).max(0))
 fcs[k,start]=c

assert fields['source_sha256'].upper()==hashlib.sha256((here.parents[2]/'Content/Levels/Havindr/havindr_s3.xnb').read_bytes()).hexdigest().upper()
assert set(orig)=={27}
allnew=np.concatenate(cap)
print('shell',len(cap),'ranges,',len(allnew),'triangles')
def checkwall(k,start,deg,i):
 c=fcs[k,start];axis=basis(-deg)
 old=tris[k]@axis-c
 old=old[(np.abs(old[:,:,0].mean(1))<6.45)&(old[:,:,2].mean(1)<-2.95)&(old[:,:,2].mean(1)>-5.0)]
 added=np.concatenate(cap[i*11:(i+1)*11])@axis-c
 print('house',k,start,'assembly',box(added),'existing pieces',len(old),'new faces',len(added))
 # Cast through almost the entire facade including the projecting ledge.
 x,y=np.meshgrid(np.linspace(-5.79,5.79,97),np.linspace(-2.51,6.6 if k==13 else 5.89,85))
 target=np.stack([x,y,np.where(y>=3,-3.94,-3.3)],axis=-1).reshape(-1,3)
 viewers=[[0.,-1.2,-19.],[6.5,-1.2,-13.7],[-5.7,-1.2,-11.3]]
 if k in [33,13]:
  for shot in ['havSecretTimberM','havSecretHammerM']:
   pos=json.loads((here.parent/'r13_run'/'live-11468'/(shot+'-state.json')).read_text(encoding='utf-8-sig'))['camera']['position']
   viewers.append([float(f)for f in np.array([pos[n]for n in 'xyz'])@axis-c])
 for origin in viewers:
  rays=target-origin
  dist=np.linalg.norm(rays,axis=1)
  rays=rays/dist[:,None]
  d0,j=hits(old,origin,rays)
  d1,j=hits(added,origin,rays)
  miss=np.minimum(d0,d1)>dist+1.
  print('  viewer',origin,'uncovered before',sum(d0>dist+1.),'after',miss.sum(),'/',len(rays))
  assert not miss.any(),box(target[miss])
for i,row in enumerate(models[5:]+models[:4]):checkwall(*row,i)

assert len(cap)==66 and len(allnew)==1548
# Project directly using recorded camera state. The original snapshots were
# 800x450 and the in-game perspective uses the vertical field of view.
for shot in ['havSecretTimberM','havSecretHammerM']:
 data=json.loads((here.parent/'r13_run'/'live-11468'/(shot+'-state.json')).read_text(encoding='utf-8-sig'))['camera']
 vec=lambda key:np.array([data[key][k]for k in 'xyz'])
 o=vec('position');d=vec('direction')
 r=np.cross(d,vec('up'));r/=np.linalg.norm(r)
 up=np.cross(r,d)
 f=225/np.tan(data['fov']/2)
 points=allnew.reshape(-1,3)-o
 screen=[]
 for patch in np.split(points,6):
  if np.mean(patch@d)<0:continue
  proj=np.stack([400+f*(patch@r)/(patch@d),225-f*(patch@up)/(patch@d)],axis=-1)
  lo=proj.min(0);hi=proj.max(0)
  if (hi>0).all() and (lo<np.array([800,450])).all():screen.append(np.round([lo,hi]).astype(int).tolist())
 print(shot,'projected bounds',screen)
 assert len(screen)
for k,start,deg in models[5:]+models[:4]:
 c=fcs[k,start];axis=basis(-deg)
 s=nav@axis-c
 # Separating-axis test on all walkable ground triangles against a padded
 # local footprint of the reflected wall, in both the arena and the docks.
 b=np.array([[-6.24,-4.15],[6.06,-4.15],[6.06,-3.04],[-6.24,-3.04]])
 for t in s[:,:,[0,2]]:
  edges=np.diff(t[[0,1,2,0]],axis=0)
  axes=np.vstack([np.eye(2),np.stack([edges[:,1],-edges[:,0]],axis=1)])
  outside=np.any(((t@axes.T).max(0)<(b@axes.T).min(0))|((t@axes.T).min(0)>(b@axes.T).max(0)))
  assert outside,(k,start,t)
 for name,q in pts.items():
  local=q@axis-c
  assert abs(local[0])>6.49 or abs(local[2]+3.6)>1.0,(k,start,name,local)
print('OK. 181,390 rays, all navmesh triangles and locators, two recorded cameras.')

