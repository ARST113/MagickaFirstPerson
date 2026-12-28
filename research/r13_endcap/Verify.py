from pathlib import Path
import numpy as np,sys,json,math,io
here=Path(__file__).parent.resolve() if __file__!='<stdin>' else Path(sys.argv[1])
archive=here.parent/'r13_havwalls'
sys.path.insert(0,str(here.parent/'r13_havsea'))
from StreetReport import scene, raster,rotate,bounds
raw,nav,_,meta=scene(4)
axis=rotate(-9.5)
nav=nav@axis
tris={k:v@axis for k,v in raw.items()}
def load(fn):
 rows=np.loadtxt(io.StringIO(fn.read_text().split('scene=havindr_s4\n')[1].split('scene=')[0]))
 meshes=[]
 for row in rows:
  r,j,n=row[:3].astype(int)
  m=row[3:15].reshape(4,3)
  new=raw[r][j:j+n]@m[:3]+m[3]
  assert (new>=row[15:18]-.002).all() and (new<=row[18:]+.002).all(), (r,bounds(new),row[15:])
  meshes.append(new@axis)
 return rows,meshes
rows,meshes=load(archive/'combined.txt')
cams={}
for k in ['entryP','havOutsideP2','havOutsideP1','havBladeP2','havGrinderAlleyP2']:
 f=here.parent/'r13_run/live-23764'/(k+'-state.json')
 state=json.loads(f.read_text('utf-8-sig'))
 cam=state['camera']
 eye=np.array([cam['position'][axis] for axis in 'xyz'])@axis
 d=np.array([cam['direction'][axis] for axis in 'xyz'])@axis
 if k=='entryP':
  x,y=np.radians([-92,-4]);d=np.array([np.sin(x)*np.cos(y),np.sin(y),np.cos(x)*np.cos(y)])@axis
 cams[k]=(eye,d,cam['fov'])
base=np.concatenate(list(tris.values())+meshes)
def make(k,x,z,yaw):
 a=tris[k]-({12:[29.245,.44,-4.93],13:[-30.86,.07,9.69]}[k])
 return a@rotate(yaw)+[x,0,z]
sol=[[13,-51,-17.5,32],[12,-85,12,98],[12,-89,-18.7,94],[13,119,23,-145],[12,130,-6.8,-90],[12,158,21.5,-104],[12,-23,41,177],[13,20,39,-162],[13,59,48.5,180],[12,14,-33,-17],[13,32,-33,-13]]
def count(a,b):
 l,h=a.min((0,1)),a.max((0,1))
 mask=((b.min(1)<=h)&(b.max(1)>=l)).all(1)
 return mask.sum()
from StreetReport import facing
import csv
rows2,m2=load(here/'combined.txt')
assert len(rows2)==len(rows)+11 and np.array_equal(rows,rows2[:len(rows)])
add=m2[len(rows):]
# Ground tiles are deliberately under the foundations. Roads & kerbs remain clear.
others=np.concatenate([t for i,t in tris.items() if i!=23]+[t for r,t in zip(rows,meshes) if r[0]!=23])
def aabb(a,b):
 return np.maximum(0,np.maximum(a.min((0,1))-b.max(1),b.min(1)-a.max((0,1))))
areas={}
fires={}
for r in csv.DictReader(open(here.parent/'r13_map/havindr_s4.tsv',encoding='utf-8-sig'),delimiter='\t'):
 if r['type']=='area':
  lo=np.array([float(r['base_'+i]) for i in 'xyz'])
  dv=np.array([[float(r[j+'_'+i]) for i in 'xyz'] for j in ('u','v','w')])
  areas[r['name']]=(lo+np.indices([2]*3).reshape(3,-1).T@dv)@axis
 if r['name'].startswith("fire_"):fires[r['name']]=np.array([float(r[i]) for i in 'xyz'])@axis
print('nav',len(nav),'volumes',len(areas),'fire points',len(fires))
for i,(s,t) in enumerate(zip(sol,add)):
 oracle=make(*s)
 assert abs(t-oracle).max()<.0001
 assert not count(t,nav) and not count(t,others)
 assert not any(count(t,b) for j,b in enumerate(add) if i!=j)
 dist=np.linalg.norm(aabb(t,nav)[:,[0,2]],axis=1).min()
 trig=np.linalg.norm(aabb(t,np.array(list(areas.values())))[:,[0,2]],axis=1).min()
 fire=np.linalg.norm(aabb(t,np.array(list(fires.values()))[:,None,:])[:,[0,2]],axis=1).min()
 e=cams[list(cams)[[0,0,0,1,1,1,3,3,2,4,4][i]]][0]
 n,front=facing(t,e)
 assert n>=200 and front>=.9*n
 print(i+1,s,'nav/area/fire XZ clearance',np.round([dist,trig,fire],2),'front',front,'/',n)
 assert dist>0 and trig>0 and fire>0
print('poses: raster width x height 480x270. Empty horizon strip, below horizon, added geometry samples.')
full=np.concatenate([base]+add)
w,h=480,270
for k,cam in cams.items():
 e,d,f=cam
 y=math.floor(h/2+d[1]/np.sqrt(1-d[1]**2)/math.tan(f/2)*h/2)
 r0,r1=raster(base,*cam,w,h),raster(full,*cam,w,h)
 a,b=[(v[y-4:y+4]<0).sum() for v in [r0,r1]]
 c,d=[(v[y+1:]<0).sum() for v in [r0,r1]]
 print(k,a,'->',b,c,'->',d,'new',(r1>=len(base)).sum())
 assert not ((r0>=0)&(r1<0)).any()
 assert b<.04*a and d<=c
# Stressed side gap, showing the houses behind roots 0,22 near the grinder.
reduced=np.concatenate([v for i,v in tris.items() if i not in (0,22)]+meshes)
cut=np.s_[108:132,418:447]
holes=[(raster(t,*cams['havBladeP2'],w,h)[cut]<0).sum() for t in (reduced,np.concatenate([reduced]+add))]
print('havBladeP2 right side excluding 0/22, sensitivity only',holes)
assert holes[1]==0
print('PASS. Surface additions only',len(add),'trees',len(full)-len(base),'triangles')

