"""Offline XNA transform, safety and sightline checks for the native md_s5s vault."""
from PIL import Image
import hashlib
import math,numpy as np, json,csv
from pathlib import Path
here=Path(__file__).parent.resolve()
src=here.parent.parent/'rebuild_all/output/geometry_obj/MountainDale'
name='md_s5S'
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
origin=np.array([2.2545,0,-23.4698])
basis=np.array([[.858836,0,-.512261],[0,1,0],[.512261,0,.858836]])
local={k:(ts-origin)@basis for k,ts in tris.items()}
assert hashlib.sha256((here.parents[2]/'Content/Levels/MountainDale/md_s5S.xnb').read_bytes()).hexdigest().upper()==fields['source_sha256'].upper()
assert roots[1]['visible_in_game'] and roots[1]['effect']=='RenderDeferredEffect'
assert roots[1]['index_start']==0 and roots[1]['uv0_exported']
captured=np.loadtxt(here/'matrix.txt')
assert captured.shape==(8,21)
caps=[]
for i in range(0,8,2):
 a,b=captured[i:i+2]
 np.testing.assert_array_equal(a[:3],[1,92,77])
 np.testing.assert_array_equal(b[:3],[1,211,62])
 np.testing.assert_array_equal(a[3:],b[3:])
 mat=a[3:15].reshape(4,3)
 rock=tris[1][np.r_[92:169,211:273]]
 transformed=rock@mat[:3]+mat[3]
 assert (transformed>=a[15:18]).all() and (transformed<=a[18:]).all()
 caps.append((transformed-origin)@basis)
 print('surface',i//2,'world extents',box(transformed))
# A separating plane proves the complete triangle is clear of every
# navigation polygon and the script, not only a sample at its center.
nav=np.loadtxt(here.parent/'r13_map/md_s5s-nav.tsv',skiprows=1,usecols=range(1,10)).reshape(-1,3)
nav=(nav-origin)@basis
points=[]
with open(here.parent/'r13_map/md_s5s.tsv',encoding='utf-8-sig')as f:
 for row in csv.reader(f,delimiter='\t'):
  if row[0]=='point':
   points.append([float(q)for q in row[2:5]])
   if row[1]=='exit':exitpoint=(points[-1]-origin)@basis
  if row[1]=='trigger_goback':
   p,u,v,w=np.array(row[-12:],float).reshape(4,3)
   trigger=(np.array([p+i*u+j*v+k*w for i in [0,1]for j in [0,1]for k in [0,1]])-origin)@basis
points=(np.array(points)-origin)@basis
for i,n in enumerate([[0,1,0],[0,1,0],[.323,0,1],[1,0,0]]):
 n=n/np.linalg.norm(n)
 def gap(g):return np.min(caps[i]@n)-np.max(g@n)
 gapnav,gaptr,gappts=[gap(g) for g in [nav,trigger,points]]
 print('separation',i,'nav %.3f, trigger %.3f, locators %.3f'%(gapnav,gaptr,gappts))
 assert gapnav>[6.,6.,1.,.90][i] and gaptr>0 and gappts>0
print('exit beyond trigger, distance to end return >= %.3f m'%(caps[3][:,:,0].min()-exitpoint[0]))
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
  j,k=np.where(mask)
  dep=s[j]/np.maximum(1.e-10,np.einsum('ij,ij->i',normal[j]*sided[j],rays[k]))
  depth=np.full(len(rays),float(far))
  np.minimum.at(depth,k,dep)
  part=np.full(len(rays),-1)
  valid=(dep>1.e-3)&(dep==depth[k])&(s[j]>1.e-8)
  part[k[valid]]=j[valid]
  out.append(depth); idx.append(part)
 return np.concatenate(out),np.concatenate(idx)
def fan(xyz,step=5,through=False):
 yaw,pitch=np.meshgrid(np.deg2rad(np.arange(.155,360,step)),np.deg2rad(np.arange(-.114,90,step)))
 rays=np.stack([np.cos(yaw)*np.cos(pitch),np.sin(pitch),np.sin(yaw)*np.cos(pitch)],axis=-1).reshape(-1,3)
 shell=np.concatenate([local[r] for r in (1,3,4,6)]+caps)
 d,j=hits(shell,xyz,rays)
 miss=j<0
 if through and miss.any():
  dd,jj=hits(np.concatenate([local[2],local[5]]),xyz,rays[miss])
  miss[miss]=jj<0
 return np.stack((np.rad2deg(yaw).ravel(),np.rad2deg(pitch).ravel()),axis=1)[miss]

poses=[[-7,1.8,0],[-34,1.8,7],[-34,1.8,-1],[-28,1.8,10],[-20,1.8,4],[0,1.8,0],[4.5,1.8,0]]
for pos in poses:
 gaps=fan(pos,step=2,through=True)
 print('horizon and upper hemisphere',pos,len(gaps),'uncovered of 8280')
 assert len(gaps)==0
# caveBack does not provide a camera transform. Cast a fan through the
# complete aperture from the known pre-turn position and right up to exit.
y,z=np.meshgrid(np.linspace(.1,8.6,22),np.linspace(-2.61,4.14,25))
aperture=np.stack([np.full_like(y,5.25),y,z],axis=-1).reshape(-1,3)
for eye in [[-7.75,1.76,.86],[0,1.76,0],exitpoint+[0,1.47,0]]:
 d,j=hits(np.concatenate(caps),eye,aperture-eye)
 # At the script exit the aperture subtends the sides of the tunnel.
 # A ray missing the added return there must hit the native geometry.
 assert (d>1).all()
 if (j<0).any():
  d2,j2=hits(np.concatenate([local[r]for r in range(1,7)]),eye,aperture[j<0]-eye)
  assert (j2>=0).all()
 print('aperture rays past 5.25 m',eye,len(d))
# The donor's open edge loops must stay buried inside rock. Sample each
# external edge seven times from all seven positions.
def boundary(rock):
 edges={}
 for tri in rock:
  for a,b in zip(tri,np.roll(tri,1,axis=0)):
   key=tuple(sorted((tuple(a.round(3)),tuple(b.round(3)))))
   if key in edges:del edges[key]
   else:edges[key]=(a,b)
 ab=np.array(list(edges.values()))
 return np.concatenate([ab[:,0]*t+ab[:,1]*(1-t) for t in np.linspace(.05,.95,7)])
ends=np.concatenate([boundary(c) for c in caps])
full=np.concatenate([local[r] for r in range(1,7)]+caps)
for pos in poses:
 dep,tri=hits(full,pos,ends-pos)
 assert (dep<.99990).all()
print('open edges were buried at',len(ends)*len(poses),'samples')
vis=here.parent/'r13_run/live-28248'
def xyz(o):
 return np.array([o[a]for a in 'xyz'])
def screen(camera):
 forward=xyz(camera['direction'])
 right=np.cross(forward,[0,1,0])
 right/=np.linalg.norm(right)
 up=np.cross(right,forward)
 focal=225/math.tan(camera['fov']/2)
 y,x=np.mgrid[3:450:6,3:800:6]
 rays=forward+(x[...,None]-399.5)*right/focal+(224.5-y[...,None])*up/focal
 return y,x,(xyz(camera['position'])-origin)@basis,rays.reshape(-1,3)@basis
def frame(name):
 state=json.loads((vis/(name+'-state.json')).read_text(encoding="utf-8-sig"))
 assert state['scene']['scene_name'].lower()=='md_s5s'
 y,x,pos,dirs=screen(state['camera'])
 px=np.array(Image.open(vis/(name+'.png')).convert('RGB'))[y,x].reshape(-1,3)
 black=px.max(1)<=4
 old=np.concatenate([local[r]for r in [1,3,4,6]])
 d,j=hits(old,pos,dirs)
 # Only test small rocky props on camera rays that missed the main shell.
 miss=j<0
 d[miss],j[miss]=hits(np.concatenate([local[2],local[5]]),pos,dirs[miss])
 dn,jn=hits(np.concatenate(caps),pos,dirs)
 gaps=(j<0)&(jn<0)
 print(name,'black',int(black.sum()),'black + open',int((black&(j<0)).sum()),
       'new closer on black',int((black&(dn<d)).sum()),'remaining open rays',int(gaps.sum()))
 assert not gaps.any()
for name in ['caveRoof','fridgeGuardian3','forestHideout','fridgeDoor']:
 frame(name)
print('OK. Geometry only. Lighting, XNA culling and appearance require a live check.')

