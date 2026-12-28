"""Offline test of the actual C# transforms and visibility of the inn shell."""
import hashlib
import math,numpy as np, json,csv
from pathlib import Path
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/Havindr'
name='havindr_s2'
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
axes=basis(15)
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
for row in np.loadtxt(here/'matrix.txt'):
 r,s,n=row[:3].astype(int)
 assert roots[r]['index_start']==0 and roots[r]['effect']=='RenderDeferredEffect' and roots[r]['visible_in_game']
 assert s+n<=len(tris[r])
 mat=row[3:15].reshape(4,3)
 world=tris[r][s:s+n]@mat[:3]+mat[3]
 assert (world>=row[15:18]).all() and (world<=row[18:]).all()
 cap.append(world@axes)
 orig.append(r)
def sphere(pos,step=5):
 yaw,pitch=np.meshgrid(np.deg2rad(np.arange(.155,360,step)),np.deg2rad(np.arange(-50.114,90,step)))
 rays=np.stack([np.sin(yaw)*np.cos(pitch),np.sin(pitch),-np.cos(yaw)*np.cos(pitch)],axis=-1).reshape(-1,3)
 # The only retained exterior view is the existing blast hole through Z=4.8.
 # Restrict to structural elements to avoid counting any props as walls.
 ts=np.concatenate([local[r] for r in [5,6,10,13,14,17,18,19]])
 ids=np.concatenate([np.repeat(r,len(local[r]))for r in [5,6,10,13,14,17,18,19]])
 olddist,ori=hits(ts,pos,rays)
 newdist,j=hits(np.concatenate(cap),pos,rays)
 before=(ori<0)|(ids[ori]==13)|(ids[ori]==14)
 after=before&(newdist>=olddist)
 toward=np.divide(4.795-pos[2],rays[:,2],out=np.zeros(len(rays)),where=rays[:,2]!=0)
 at=pos+toward[:,None]*rays
 exterior=(toward>0)&(at[:,0]>-3.2)&(at[:,0]<5.26)&(at[:,1]>-.03)&(at[:,1]<5.38)&(toward<olddist+.02)
 over=(newdist<olddist)&(newdist<toward-.02)&exterior
 leaks=after&~exterior
 return len(rays),int(before.sum()),int(after.sum()),int(leaks.sum()),int(over.sum()),np.stack([np.rad2deg(yaw).ravel(),np.rad2deg(pitch).ravel()],axis=-1)[leaks]

assert fields['source_sha256'].upper()==hashlib.sha256((here.parents[2]/'Content/Levels/Havindr/havindr_s2.xnb').read_bytes()).hexdigest().upper()
assert len(cap)==25 and set(orig)=={5,6,10}
assert min(t[:,:,1].min() for t in cap[19:])>5.33
allnew=np.concatenate(cap)
# Traverse the actual Y=0.16..3.08 opening, local Z 6.46..9.16.
for height in np.arange(.16,3.11,.1):
 for z in np.arange(6.46,9.17,.08):
  dist,_=hits(allnew,[-4.5,height,z],np.array([[-1.,0,0]]))
  assert dist[0]>8.
# Avatar starts, the scripted exit and points of interaction remain clear.
print('room and landing',len(cap),'ranges,',len(allnew),'triangles')
for k,pos in lp.items():
 if k.startswith('trigger') or k=='sound_catapult':continue
 distances,_=hits(allnew,pos,np.vstack([np.eye(3),-np.eye(3)]))
 assert distances.min()>.23,(k,pos,distances)
coords=[[-3.8,1.76,10.78],[3.29,1.76,14.46],[-1.,1.76,7],[3.,1.76,8.0],[-5.44,1.76,7.97],[-7.,1.76,7.97],[-11.89,1.76,2.28],[-12.25,1.76,8.72]]
for pos in coords:
 total,before,after,ignored,over,m=sphere(pos,2)
 upper=m[m[:,1]>=0]
 print('eye',pos,'rays',total,'empty/untextured before',before,'after including openings',after,'uncovered upper rays excluding breach',len(upper))
 assert len(upper)==0 and over<=1
print('OK. Existing lower floor opening and damaged exterior wall intentionally preserved.')

