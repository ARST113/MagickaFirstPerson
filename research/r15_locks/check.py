"""Offline verification. Python + numpy, XNB reads from local decompression helper; no game process needed."""
from pathlib import Path
import math,csv,struct,json,subprocess
import xml.etree.ElementTree as ET
import numpy as np
D=Path(__file__).resolve().parent
R=D.parent
G=D.parents[2]
def expand(kind,src,dst):
 subprocess.run([str(D/'Expand.exe'),str(G/'Content/Data'/kind/(src+'.xnb')),str(D/(dst+'.bin'))],check=True,cwd=D)
for name in ['Boss_Cult_Cold','Boss_Cult_Fire','Boss_Cult_Leader','Boss_Cult_Lightning','Boss_Cult_Nature','Boss_Vlad_Swamp','Ghoul','Necromancer','Swampthing','Zombie']:
 expand('Characters',name,name)
for source,target,hp in [('lock_big','lock',5000),('monastery_doors','doors',4000)]:
 expand('PhysicsEntities',source,target)
 b=(D/(target+'.bin')).read_bytes()
 assert struct.unpack_from('<???fi?i',b,164)==(False,False,True,140,hp,False,0)
 box=np.array(struct.unpack_from('<10f',b,291))
 assert np.allclose(box[3:6],[1.08,2.1,.60])
 print(source,hp,'local box center',box[:3]+box[3:6]/2,'size',box[3:6])
def read(fmt):
 global p
 q=struct.unpack_from('<'+fmt,b,p); p+=struct.calcsize('<'+fmt)
 return q[0] if len(q)==1 else q
def st():
 global p
 i=read('B');s=b[p:p+i];p+=i;return s
for f in D.glob('*.bin'):
 if f.stem in ('lock','doors'):continue
 b=f.read_bytes();p=1;st();read('iBB');name=st();assert name.lower()==f.stem.lower().encode(),(name,p)
 st();read('ii7?')
 for i in range(read('i')):st();read('i')
 for i in range(read('i')):st();read('ff')
 for i in range(read('i')):st();read('8fBff')
 hp,bars,undying,*etc=read('fi?ffifii??i9fi')
 st()
 n=read('i');assert n in range(12),n
 print(f.stem,hp,bars,undying,[read('iff?') for _ in range(n)])

A=np.loadtxt(R/'r13_map/mi_s4-nav.tsv',skiprows=1)[:,1:].reshape(-1,3,3)
def near(pt,arr=A):
 a,b,c=arr.transpose(1,0,2);v=b-a;u=c-a;n=np.cross(v,u);n/=np.linalg.norm(n,axis=1)[:,None]
 closest=pt-n*((pt-a)*n).sum(1)[:,None]
 alternatives=[]
 inside=np.ones(len(a),dtype=bool)
 for p,q in ((a,b),(b,c),(c,a)):
  d=q-p
  inside &= (np.cross(d,closest-p)*n).sum(1)>=-1e-6
  alternatives.append(p+d*np.clip(((pt-p)*d).sum(1)/(d*d).sum(1),0,1)[:,None])
 closest[~inside]=1e6
 candidates=np.stack([closest]+alternatives)
 dist=np.linalg.norm(candidates-pt,axis=2)
 i,j=np.unravel_index(dist.argmin(),dist.shape)
 return j,candidates[i,j].round(2),round(dist[i,j],2)

def data(sc):
 with open(R/f'r13_map/{sc}.tsv',encoding='utf-8-sig') as f:
  return {r['name']:r for r in csv.DictReader(f,delimiter='\t')}
def xyz(m,k=''):
 return np.array([float(m[k+j]) for j in 'xyz'])
def inside(pt,r):
 uvw=np.linalg.solve(np.stack([xyz(r,j+'_') for j in 'uvw']).T,pt-xyz(r,'base_'))
 assert (min(uvw)>=0 and max(uvw)<=1),uvw
 print('Trigger normalized coordinates',uvw)
m=data('mi_s4')
theta=math.radians(20)
dest=np.array([29.,1.,-57.])+10*np.array([math.sin(theta),0,math.cos(theta)])
i,landing,d=near(dest)
print('target, triangle, landing, distance, lower distance',dest,int(i),landing,d,near(dest,A[:159])[2])
assert 159<=i and landing[1]>7
inside(landing,m['trigger_secretarea0'])
inside(xyz(m['spawn_item0']),m['trigger_secretarea0'])
seen=R/'r13_run/live-29428/lockI14-state.json'
if seen.exists():
 observed=xyz(json.loads(seen.read_text('utf-8-sig'))['player']['position'])
 inside(observed,m['trigger_secretarea0'])
 assert np.linalg.norm((observed-landing)[[0,2]])<.2
 print('recorded landing',observed)
for sc,lock,src in [('mi_s4','spawn_lockphys',[34.24,.23,-113.5]),('sw_s2','doors_phys',[-14.81,.75,-64.])]:
 mesh=np.loadtxt(R/f'r13_map/{sc}-nav.tsv',skiprows=1)[:,1:].reshape(-1,3,3)
 idx,p,d=near(src,mesh)
 assert d<.05
 tgt=xyz(data(sc)[lock])+[0,1.049,0]
 print(sc,'floor',p,'lock center',tgt,'pitch from estimated eye',round(math.degrees(math.atan2(tgt[1]-p[1]-1.4,p[2]-tgt[2])),1))
for f in [G/'Content/Levels/Mines/mi_s4.xml', G/'Content/Levels/Mines/mi_s5BF.xml']+sorted((G/'Content/Levels/Swamp').glob('*.xml')):
 xml=ET.parse(f).getroot()
 locations=data(f.stem.lower())
 print(f.stem)
 for node in xml.iter():
  t=node.tag.lower()
  if t in ('spawnmagick','spawnitem','foundsecretarea','foundmoose','changescene'):
   print(t,node.attrib, xyz(locations[node.get('area')]) if node.get('area') in locations else '')
  if t=='trigger' and node.get('id')=='All healed':
   conditions=node.findall('if/characterhealth')
   assert len(conditions)==6 and all(c.get('health')=='1' and c.get('compareMethod')=='equal' for c in conditions)
   print('Village requires 6 full health checks')
print('OK')

