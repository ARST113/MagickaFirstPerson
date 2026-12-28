from pathlib import Path
import numpy as np,hashlib,sys,json
from PIL import Image
np.set_printoptions(linewidth=180)
root=Path(__file__).resolve().parent.parent
content=root.parent.parent/'Content'
xnb=content/'Levels/Mines/mi_s4.xnb'
digest=hashlib.sha256(xnb.read_bytes()).hexdigest().upper()
obj=root/'r8_native_collision_all/collider_obj_y_up'/(digest[:16]+'_mi_s4.obj')
def load(p):
 v=[]; f=[]; slots=[]
 for line in p.open(encoding='utf-8-sig'):
  if line.startswith('# source_xnb_sha256='): assert line.split('=')[1].strip()==digest
  if line.startswith('o '): name=line.split()[1]
  if line.startswith('v '): v.append(tuple(map(float,line.split()[1:4])))
  if line.startswith('f '):
   f.append([int(i.split('/')[0])-1 for i in line.split()[1:4]])
   slots.append(name)
 return np.array(v)[f],np.array(slots)
def limits(t):
 q=t.reshape(-1,3)
 if not len(q):return 'empty'
 return str(len(t))+' tri '+str(q.min(axis=0).round(3))+' ... '+str(q.max(axis=0).round(3))
def near(t,a=-10,b=39,c=-99,d=-44):
 lo=t.min(axis=1);hi=t.max(axis=1)
 return (lo[:,0]<=b)&(hi[:,0]>=a)&(lo[:,2]<=d)&(hi[:,2]>=c)
def surfaces(t):
 normals=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])
 lengths=np.linalg.norm(normals,axis=1)
 return normals[:,1]>.7*np.maximum(1e-8,lengths)
T,slots=load(obj);s=slots!='camera_mesh'
print('XNB validated for collision',digest)
for n in np.unique(slots):
 print(n,limits(T[slots==n]),'near:',limits(T[near(T)&(slots==n)]))
print('Ground contacts in region',limits(T[near(T)&s&surfaces(T)]))
for tag in np.unique(slots):
 m=(slots==tag)&near(T,7,17,-90,-63)&surfaces(T)&(T.min(axis=1)[:,1]>3.)
 print('Upper bridge',tag,limits(T[m]))
print('Ground contacts map',limits(T[s&surfaces(T)]))
nav=np.loadtxt(root/'r13_map/mi_s4-nav.tsv',skiprows=1,usecols=range(1,10)).reshape(-1,3,3)
print('Nav',limits(nav),'near',limits(nav[near(nav)]))
vis=root.parent/'rebuild_all/output/geometry_obj/Mines/mi_s4.obj'
assert json.loads(vis.with_suffix('.export.json').read_text(encoding="utf-8-sig"))['source_sha256'].upper()==digest
V,visible=load(vis)
assert abs(V[:,:,1].min()+21.58985)<.0001 and abs(T[s,:,1].min()+21.58985)<.0001
print('Visible map',limits(V),'near',limits(V[near(V)]))
run=root/'r13_run/live-29428'
def vec(p):return np.array([p[k] for k in ('x','y','z')])
samples={}
for i in [20,21,22,23,24]:
 s0=json.loads((run/f'lockI{i}-state.json').read_text(encoding='utf-8-sig'));p=s0['player']
 samples[i]=p
 image=np.asarray(Image.open(run/f'lockI{i}.png').convert('RGB'))
 print('RGB max<=8, %.2f%%'%(100*np.mean(image.max(axis=2)<=8)),'I%d'%i,vec(p['position']).round(4),vec(p['body']['velocity']).round(3),p['current_state'].split('.')[-1],p['body']['is_touching_ground'],p['dead'])
x0=vec(samples[22]['position']);x1=vec(samples[23]['position']);v0=vec(samples[22]['body']['velocity'])
dt=(x1-x0)[[0,2]]/v0[[0,2]]
assert abs(dt[0]-dt[1])<.001 and .63<dt[0]<.65
head=x0[1]+1.
assert head<T[s,:,1].min() and head<V[:,:,1].min()
print('I22 Y cap %.5f, static min %.5f, reconstructed flight %.5f/%.5f s (XZ)'%(head,T[s,:,1].min(),*dt))
if len(sys.argv)>1:
 moving=[];names=[]
 for ln in Path(sys.argv[1]).read_text().splitlines():
  if ln.startswith('mi_s4 '):
   print(ln)
   continue
  row=ln.split('\t')
  moving.append(np.array(row[1:],float).reshape(3,3));names.append(row[0])
 Tm=np.array(moving); names=np.array(names)
 for n in np.unique(names):
  if near(Tm[names==n]).any():print('Animated',n,limits(Tm[names==n]))
if len(sys.argv)>2:
 def mat(k):
  tx,ty,tz,x,y,z,w,sx,sy,sz=k
  m=np.eye(4)
  m[:3,:3]=np.diag([sx,sy,sz])@np.array([[1-2*(y*y+z*z),2*(x*y+z*w),2*(x*z-y*w)],[2*(x*y-z*w),1-2*(x*x+z*z),2*(y*z+x*w)],[2*(x*z+y*w),2*(y*z-x*w),1-2*(x*x+y*y)]])
  m[3,:3]=[tx,ty,tz]
  return m
 parts={}
 for line in Path(sys.argv[2]).read_text().splitlines():
  a=line.split('\t');parts.setdefault(a[0],[]).append((float(a[1]),mat(list(map(float,a[2:12])))))
 for n in np.unique(names):
  key=n.split('/')[0]
  if key not in parts:continue
  t=Tm[names==n].reshape(-1,3)
  v=np.column_stack([t,np.ones(len(t))])
  p=parts[key]
  frames=np.array([(v@np.linalg.inv(p[0][1])@m)[:,:3]for _,m in p])
  if key=='bridge_anim':
   lo=frames.min(axis=(0,1))
   assert -24.68<lo[1]<-24.66
   end=x0+v0*((head-lo[1])/-v0[1])
   assert end[0]+1<lo[0] and end[2]+1<lo[2]
   print('I22 swept, through min of bridge, XZ max/min %.3f %.3f m, X clearance inc.1m margin %.3f m'%(end[0],end[2],lo[0]-end[0]-1.))
  print(n,'all keys min/max',np.min(frames,axis=(0,1)).round(3),np.max(frames,axis=(0,1)).round(3),'end',np.min(frames[-1],axis=0).round(3),np.max(frames[-1],axis=0).round(3))
