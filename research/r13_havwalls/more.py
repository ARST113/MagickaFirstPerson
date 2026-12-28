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
for row in np.loadtxt(here/'matrix3.txt'):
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
def vis(k,start,deg):
 c=fcs[k,start];axis=basis(-deg)
 old=np.concatenate([tris[r] for r in tris if roots[r]['effect']=='RenderDeferredEffect' and roots[r]['visible_in_game']]+[allnew])@axis-c
 old=old[(old[:,:,2].min(1)<=-3.00)&(old[:,:,2].max(1)>-60)&(old[:,:,0].min(1)<50)&(old[:,:,0].max(1)>-50)&(old[:,:,1].max(1)>-2.85)]
 eye=nav.mean(1)+np.array([0.,1.22,0.])
 camera=eye@axis-c
 mask=(camera[:,2]<-4.85)&(np.linalg.norm(camera,axis=1)<60)&(np.abs(camera[:,0])<50)
 camera=camera[mask];eye=eye[mask]
 print('house',k,start,'tris',len(old),'eyes',len(eye),'world',np.round(c@axis.T,2).tolist())
 if not len(eye):return
 n=np.zeros(len(camera),int)
 for z in [-3.34,-3.99]:
  for x in [-4.7,-2.3,.7,2.1,4.7]:
   for y in ([-1.3,1.5] if z>-3.6 else [4.]):
    target=np.array([x,y,z]);ray=camera-target
    dist=np.linalg.norm(ray,axis=1)
    hit,_=hits(old,target,ray/dist[:,None])
    n+=(hit>dist-.1)
 print('visible',int((n>0).sum()),'of',len(n),'fraction',n.max(),'/ 15 intervals')
 print('sample',[(int(n[j]),eye[j].round(1).tolist(),camera[j].round(1).tolist())for j in np.argsort(n)[::-1][:3] if n[j]>0])
for row in models:vis(*row)
