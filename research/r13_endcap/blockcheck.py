"""Offline test of the actual C# transforms and visibility of the Havindr burning street."""
import hashlib
import math,numpy as np, json,csv
from pathlib import Path
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/Havindr'
name='havindr_s4'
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
for row in np.loadtxt(here/'matrix4.txt'):
 r,s,n=row[:3].astype(int)
 assert roots[r]['index_start']==0 and roots[r]['effect']=='RenderDeferredEffect' and roots[r]['visible_in_game']
 assert s+n<=len(tris[r])
 mat=row[3:15].reshape(4,3)
 world=tris[r][s:s+n]@mat[:3]+mat[3]
 assert (world>=row[15:18]).all() and (world<=row[18:]).all()
 cap.append(world@axes)
 orig.append(r)

import re
assert fields['source_sha256'].upper()==hashlib.sha256((here.parents[2]/'Content/Levels/Havindr/havindr_s4.xnb').read_bytes()).hexdigest().upper()
assert set(orig)=={11,15}
allnew=np.concatenate(cap)
print('shell',len(cap),'ranges,',len(allnew),'triangles')
native=np.concatenate([ts for k,ts in tris.items() if 'houses_havindr' in repr(roots[k]['texture_refs'])])
models=[list(map(float,args.replace("f","").split(','))) for args in re.findall(r'BlockHouse\(scene,pieces,([^)]*)\);',(here/'BlockMethods.cs').read_text())]
assert len(models)==7
index=0
for yaw,x,z,width,bottom,cx,cz,upper,sill,top,broken in models:
 axis=basis(-yaw)
 size=34 if width>16 else 21+int(broken>0)
 new=np.concatenate(cap[index:index+size])@axis;index+=size
 original=native@axis
 select=(np.abs(original[:,:,0].mean(1)-x)<upper*.56+.4)&(original[:,:,2].mean(1)<z+3.3)&(original[:,:,2].mean(1)>z-2.2)
 old=original[select]
 xx,yy=np.meshgrid(np.linspace(-.46,.46,71),np.linspace(max(bottom+.12,.01),top-.04,55))
 xx=np.where(yy<sill,x+width*xx,cx+upper*xx)
 target=np.stack([xx,yy,np.where(yy<sill,z,cz)],axis=-1).reshape(-1,3)
 # Do not fill the missing corner of the burned roof.
 if broken:
  bx=cx-upper*.5
  border=top-broken*np.clip(1.-(target[:,0]-bx)/(upper/3.),0,1)
  target=target[target[:,1]<border-.02]
 print("building",x,"angle",yaw,"new",box(new),"original",len(old))
 for o in [[x,1.56,z-15],[x+8.8,1.56,z-10.5],[x-8.8,1.56,z-10.5]]:
  rays=target-o
  length=np.linalg.norm(rays,axis=1)
  dirs=rays/length[:,None]
  d0,j=hits(old,o,dirs)
  d1,j=hits(new,o,dirs)
  before=d0>length+.16
  hole=before&(d1>length+.16)
  print(" rays",len(hole),"empty before",before.sum(),"after",hole.sum(),'gap',box(target[hole])if hole.any() else '')
  assert not hole.any(),(x,box(target[hole]))
 xmin,zmin=new[:,:,[0,2]].reshape(-1,2).min(0)-.025
 xmax,zmax=new[:,:,[0,2]].reshape(-1,2).max(0)+.025
 b=np.array([[xmin,zmin],[xmax,zmin],[xmax,zmax],[xmin,zmax]])
 for t in (nav@axis)[:,:,[0,2]]:
  edges=np.diff(t[[0,1,2,0]],axis=0)
  sides=np.vstack([np.eye(2),np.stack([edges[:,1],-edges[:,0]],axis=1)])
  outside=np.any(((t@sides.T).max(0)<(b@sides.T).min(0))|((t@sides.T).min(0)>(b@sides.T).max(0)))
  assert outside,(x,t.round(1).tolist())
 for name,p in pts.items():
  rx,_,rz=p@axis
  assert not (xmin-.3<=rx<=xmax+.3 and zmin-.3<=rz<=zmax+.3),(name,p)
assert index==len(cap)
print('OK. 7 buildings, 21 views, every nav triangle and XML locator is clear.')

