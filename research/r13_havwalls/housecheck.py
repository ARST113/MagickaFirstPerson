"""Offline test of the actual C# transforms and visibility of the burning house."""
import hashlib
import math,numpy as np, json,csv
from pathlib import Path
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/Havindr'
name='havindr_s5'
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
axes=basis(-9.5)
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
for row in np.loadtxt(here/'matrix5.txt'):
 r,s,n=row[:3].astype(int)
 assert roots[r]['index_start']==0 and roots[r]['effect']=='RenderDeferredEffect' and roots[r]['visible_in_game']
 assert s+n<=len(tris[r])
 mat=row[3:15].reshape(4,3)
 world=tris[r][s:s+n]@mat[:3]+mat[3]
 assert (world>=row[15:18]).all() and (world<=row[18:]).all()
 cap.append(world@axes)
 orig.append(r)
def sphere(pos,step=2):
 yaw,pitch=np.meshgrid(np.deg2rad(np.arange(.155,360,step)),np.deg2rad(np.arange(-85.114,90,step)))
 rays=np.stack([np.sin(yaw)*np.cos(pitch),np.sin(pitch),-np.cos(yaw)*np.cos(pitch)],axis=-1).reshape(-1,3)
 # Walls, floors and caps only. Ignore beams, props and dynamic doors.
 ts=np.concatenate([local[r] for r in [0,1,3,15,16,17,18]])
 ids=np.concatenate([np.repeat(r,len(local[r]))for r in [0,1,3,15,16,17,18]])
 ids[len(local[0])+38:len(local[0])+52]=99
 olddist,ori=hits(ts,pos,rays)
 newdist,j=hits(allnew,pos,rays)
 before=(ori<0)|(ids[ori]==18)|(ids[ori]==99)
 after=before&(newdist>=olddist)
 angles=np.stack([np.rad2deg(yaw).ravel(),np.rad2deg(pitch).ravel()],axis=-1)
 front=(rays[:,2]<0)&(pos[2]+olddist*rays[:,2]<-9.97)
 return len(rays),int(before.sum()),int(after.sum()),int((after&front).sum()),angles[after&~front],rays[after&~front],angles[after&front]

assert fields['source_sha256'].upper()==hashlib.sha256((here.parents[2]/'Content/Levels/Havindr/havindr_s5.xnb').read_bytes()).hexdigest().upper()
assert set(orig)=={0,1}
allnew=np.concatenate(cap)
print('shell',len(cap),'ranges,',len(allnew),'triangles')
for k,pos in lp.items():
 if k.startswith('fire') or k.startswith('trigger') or k.startswith('sound'):continue
 distances,_=hits(allnew,pos,np.vstack([np.eye(3),-np.eye(3)]))
 assert distances.min()>.23,(k,pos,distances)
coords=[[-19.1,1.76,16.3],[-19.1,1.76,10.8],[-19.1,1.76,5.9],[-21.9,1.76,-4.7],[-12.6,1.76,2.4],[-5.3,1.76,6.7],[-4.5,1.76,-9.6],[-3.4,1.76,-11.8],[5.3,1.76,5.6],[18.4,1.76,-1.7],[20.7,1.76,-8.4],[20.8,1.76,7.8],[21,1.76,15.9]]
for pos in coords:
 total,before,after,front,angles,dirs,street=sphere(pos)
 up=angles[angles[:,1]>=0]
 print('eye',pos,'empty/untextured before',before,'after',after,'past road',front,'inside',len(angles),'inside upper',len(up))
 if len(angles):print("INSIDE",angles[::max(1,len(angles)//4)].round().astype(int).tolist()[:5])
 if front:print("STREET",street[::max(1,len(street)//4)].round().astype(int).tolist()[:5])
 assert after==0, (pos,after)
print("360-degree x 176-degree sample per eye",total,"rays")
assert len(cap)==40 and len(allnew)==164
def accessible(p,q):
 d=q-p
 length=np.linalg.norm(d)
 if length < 1.e-5:return
 depth,_=hits(allnew,p,(d/length).reshape(1,3))
 assert depth[0]>length,(p,q,length,depth[0])
for t in lv:
 for a,b in zip(t,np.roll(t,-1,axis=0)):accessible(a,b)
# Scripted camera targets, avatar entry and both open enemy gates.
for a,b in [('start0','move0'),('start1','move1'),('start2','move2'),('start3','move3'),('spawn_warrior','camera_warrior'),('spawn_orc1','camera_warrior'),('spawn_orc0','camera_lastdoor')]:
 accessible(lp[a],lp[b])
for a,b,z,height in [(-5.59,-1.18,-12.88,3.54),(19.73,21.92,-9.967,4.27),(-20.3,-17.63,8.6,4.22),(19.61,22.17,8.6,4.22)]:
 for x in np.linspace(a,b,15):
  for y in [.04,1.76,height]:
   accessible(np.array([x,y,z-2.2]),np.array([x,y,z+2.2]))
print('OK. Clear navmesh edges, scripted moves and door samples checked.')

