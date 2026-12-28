"""Offline test of the actual C# transforms and visibility of the Havindr market building end walls."""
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
for row in np.loadtxt(here/'matrix3stalls.txt'):
 r,s,n=row[:3].astype(int)
 assert roots[r]['index_start']==0 and roots[r]['effect']=='RenderDeferredEffect' and roots[r]['visible_in_game']
 assert s+n<=len(tris[r])
 mat=row[3:15].reshape(4,3)
 world=tris[r][s:s+n]@mat[:3]+mat[3]
 assert (world>=row[15:18]).all() and (world<=row[18:]).all()
 cap.append(world@axes)
 orig.append(r)

assert fields['source_sha256'].upper()==hashlib.sha256((here.parents[2]/'Content/Levels/Havindr/havindr_s3.xnb').read_bytes()).hexdigest().upper()
assert set(orig)=={29,31}
allnew=np.concatenate(cap)
print('shell',len(cap),'ranges,',len(allnew),'triangles')
houses=[(10.5921,[172.325974,1.67050,-90.938747],-1,29,0.),(43.0694,[228.140376,1.67850,28.778488],1,29,1.235),(16.3114,[244.314,1.72259,-85.311],-1,32,0.),(15.,[226.967762,1.490692,-93.982452],1,31,0.)]
cnt=0
for yaw,c,sign,k,setback in houses:
 axis=basis(-yaw)
 c=np.array(c)
 old=(tris[k]@axis-c)*[sign,1,1]
 new=(allnew@axis-c)*[sign,1,1]
 def clipped(t,x,z):return t[(np.abs(t[:,:,0].mean(1))<=x)&(t[:,:,2].mean(1)<=z)&(t[:,:,2].mean(1)>-8.5)]
 old=clipped(old,11,-2.8)
 new=clipped(new,4.25 if k==31 else 11,-2.8)
 print('node',k,'new geometry',box(new),'original triangles',len(old),'new',len(new))
 end=k==31
 tests=[]
 if not end:
  xx,yy=np.meshgrid(np.linspace(-9.75,9.75,105),np.linspace(-2.76,6.54,76))
  tests.append(('main',np.stack([xx,yy,np.where(yy<3,-3.28,-3.89)],axis=-1).reshape(-1,3)))
 mid=0 if end else 4.65
 xx,yy=np.meshgrid(np.linspace(-3.00,3.,51),np.linspace(-2.76,9.94,101))
 zz=np.full_like(xx,-6.02) if end else setback-np.where(yy<3,6.62,6.75)
 test=np.stack([xx+mid,yy,zz],axis=-1)[yy<(10.31-1.11*np.abs(xx))]
 tests.append(('gable',test))
 for label,t in tests:
  eyes=[[0.,-1.2,-28.],[8.,-1.2,-15.],[-7.,-1.2,-14.]]
  for shot in (['havWarlockM13','havMarketSpeechM'] if k==29 else ['havWayOutM3','havWayOutM4']):
   data=json.loads((here.parent/'r13_run'/'live-11468'/(shot+'-state.json')).read_text(encoding='utf-8-sig'))['camera']
   vec=lambda key:np.array([data[key][k]for k in 'xyz'])
   o=vec('position');d=vec('direction')
   r=np.cross(d,vec('up'));r/=np.linalg.norm(r)
   up=np.cross(r,d)
   f=225/np.tan(data['fov']/2)
   view=(o@axis-c)*[sign,1,1]
   if view[2]<-7.:eyes.append(view)
   if label=='gable':
    p=(new.reshape(-1,3)*[sign,1,1]+c)@axis.T-o
    if np.min(p@d)>0.:
     projected=np.stack([400+f*(p@r)/(p@d),225-f*(p@up)/(p@d)],axis=-1)
     print(shot,'bounds',np.round([projected.min(0),projected.max(0)]).astype(int).tolist())
  for eye in eyes:
   rays=t-eye
   distance=np.linalg.norm(rays,axis=1)
   dirs=rays/distance[:,None]
   d0,j=hits(old,eye,dirs);d1,j=hits(new,eye,dirs)
   gap=np.minimum(d0,d1)>distance+.32
   cnt+=len(gap)
   assert not gap.any(),(label,eye,int(gap.sum()),box(t[gap]))
 print('nav bounds')
 for patch in [new[np.abs(new[:,:,2].mean(1))<5],new[np.abs(new[:,:,2].mean(1))>=5]]:
  if not len(patch):continue
  t=patch[:,:,[0,2]].reshape(-1,2)
  xmin,zmin=t.min(0)-.025
  xmax,zmax=t.max(0)+.025
  b=np.array([[xmin,zmin],[xmax,zmin],[xmax,zmax],[xmin,zmax]])
  for t in ((nav@axis-c)*[sign,1,1])[:,:,[0,2]]:
   edges=np.diff(t[[0,1,2,0]],axis=0)
   sides=np.vstack([np.eye(2),np.stack([edges[:,1],-edges[:,0]],axis=1)])
   outside=np.any(((t@sides.T).max(0)<(b@sides.T).min(0))|((t@sides.T).min(0)>(b@sides.T).max(0)))
   assert outside,(k,t.round(1).tolist())
  for n,p in pts.items():
   x,_,z=(p@axis-c)*[sign,1,1]
   assert not (xmin-.3<=x<=xmax+.3 and zmin-.3<=z<=zmax+.3),(n,p)
 print('clear')
assert cnt==211400 and len(allnew)==977
print('OK.',cnt,'rays and all navmesh and script positions clear.')

