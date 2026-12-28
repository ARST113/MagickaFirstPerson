"""Offline test of the actual C# transforms and visibility of the throne room."""
import hashlib
import math,numpy as np, json,csv
from pathlib import Path
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/Havindr'
name='havindr_s7BF'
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
axes=basis(-20)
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
for row in np.loadtxt(here/'matrix7.txt'):
 r,s,n=row[:3].astype(int)
 assert roots[r]['index_start']==0 and roots[r]['effect']=='RenderDeferredEffect' and roots[r]['visible_in_game']
 assert s+n<=len(tris[r])
 mat=row[3:15].reshape(4,3)
 world=tris[r][s:s+n]@mat[:3]+mat[3]
 assert (world>=row[15:18]).all() and (world<=row[18:]).all()
 cap.append(world@axes)
 orig.append(r)

assert fields['source_sha256'].upper()==hashlib.sha256((here.parents[2]/'Content/Levels/Havindr/havindr_s7BF.xnb').read_bytes()).hexdigest().upper()
assert set(orig)=={0,1,14,15}
allnew=np.concatenate(cap)
print('shell',len(cap),'ranges,',len(allnew),'triangles')
black={int(i):inds for i,inds in json.loads((here/'tints7.json').read_text()).items()}
structural=[0,1,2,3,4,5,6,7,12,21,23]
ts=np.concatenate([local[r] for r in structural])
ids=np.concatenate([np.repeat(r,len(local[r]))for r in structural])
isblack=np.concatenate([np.isin(np.arange(len(local[r])),black.get(r,[])) for r in structural])
def sphere(pos,step=2):
 yaw,pitch=np.meshgrid(np.deg2rad(np.arange(.155,360,step)),np.deg2rad(np.arange(-85.114,90,step)))
 rays=np.stack([np.sin(yaw)*np.cos(pitch),np.sin(pitch),-np.cos(yaw)*np.cos(pitch)],axis=-1).reshape(-1,3)
 olddist,ori=hits(ts,pos,rays)
 newdist,j=hits(allnew,pos,rays)
 before=(ori<0)|isblack[ori]
 after=before&(newdist>=olddist)
 angles=np.stack([np.rad2deg(yaw).ravel(),np.rad2deg(pitch).ravel()],axis=-1)
 towindow=(21.39636-pos[0])/rays[:,0]
 where=pos+towindow[:,None]*rays
 window=(towindow>0)&(where[:,2]>=-55.81)&(where[:,2]<=-51.77)&(where[:,1]>=.61)&(where[:,1]<6.10)
 topit=(-1.14-pos[1])/rays[:,1]
 where=pos+topit[:,None]*rays
 pit=(topit>0)&(where[:,0]>-2.15)&(where[:,0]<2.35)&(where[:,2]>-54.3)&(where[:,2]<-49.6)
 holes=after&~window&~pit
 return len(rays),int(before.sum()),int(after.sum()),int((after&window).sum()),int((after&pit).sum()),angles[holes],rays[holes],np.where(ori[holes]<0,-1,ids[ori[holes]])
coords=[[0.,.61,-39.8],[-1.,.61,-48.3],[-11.3,.6,-50.6],[-18.5,.6,-52.3],[15.3,.6,-53.8],[.2,1.7,-59.2],[15.6,.6,-61.8],[-14.5,.6,-62.2],[6.,.6,-32.2],[.4,.6,-21.5],[.4,.6,-9.6],[-9.2,.6,-18.3]]
for pos in coords:
 total,before,after,window,pit,angles,dirs,ids0=sphere(pos)
 print('eye',pos,'empty before',before,'after',after,'window',window,'pit',pit,'other',len(angles))
 if len(angles):print("INSIDE",np.stack([*angles.T,ids0],axis=1)[::max(1,len(angles)//4)].round().astype(int).tolist()[:5])
 assert not len(angles),(pos,angles[:4])
assert len(cap)==45 and len(allnew)==154
# Intersect path segments, independent of how the original game animates actors.
def clear(a,b):
 d=b-a
 length=np.linalg.norm(d)
 if length < 1.e-5:return
 depth,_=hits(allnew,a,(d/length).reshape(1,3))
 assert depth[0]>length,(a,b,length,depth[0])
for t in lv:
 for a,b in zip(t,np.roll(t,-1,axis=0)):clear(a,b)
for name,p in lp.items():
 if name.startswith('trigger'):continue
 d,_=hits(allnew,p,np.vstack([np.eye(3),-np.eye(3)]))
 assert d.min()>.44,(name,p,d)
 if name.startswith('start'): clear(p,lp[name.replace('start','move')])
 if name.startswith('spawn_') and name.replace('spawn_','move_') in lp:clear(p,lp[name.replace('spawn_','move_')])
for a,b in [('spawn_warlock','move_warlock0'),('spawn_themachine','camera_machine'),('camera_machine','camera_window')]:
 clear(lp[a],lp[b])
for a,b in [(-16.88,-12.49),(13.23,17.38)]:
 for x in np.linspace(a,b,19):
  for y in [-1.,.61,2.95]:
   clear(np.array([x,y,-72.6]),np.array([x,y,-61.1]))
for z in np.linspace(-55.74,-51.87,26):
 for y in np.linspace(.66,4.55,30):
  clear(np.array([12.,y,z]),np.array([33.,y,z]))
for x in np.linspace(-2.,2.,9):
 for z in np.linspace(-54.,-49.8,11):
  clear(np.array([x,3.,z]),np.array([x,-8.,z]))
# Verify the gable on a regular XZ grid, including its ridge, the capital rows
# and samples behind the eaves. Clipped rays point down from above the roof.
xs,zs=np.meshgrid(np.linspace(-20.71,21.395,93),np.linspace(-64.59,-5.65,114))
# Barycentric projection at the roof triangles, with 0.1 mm tolerance for XNA rounding.
xx,zz=xs.ravel(),zs.ravel()
covered=np.zeros(len(xx),bool)
for a,b,c in np.concatenate(cap[:16]):
 p,q=b-a,c-a
 det=p[0]*q[2]-q[0]*p[2]
 u=((xx-a[0])*q[2]-(zz-a[2])*q[0])/det
 v=((zz-a[2])*p[0]-(xx-a[0])*p[2])/det
 covered|=(u>=-1.e-5)&(v>=-1.e-5)&(u+v<=1.00001)
assert covered.all(),np.logical_not(covered).sum()
print('OK. 12 x',total,'sphere rays,',len(lv)*3,'nav edges, scripted moves, guard passages, 780 window and 99 pit paths,',len(xx),'roof samples.')

