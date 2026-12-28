"""Run with Python + NumPy in this directory. Reads saved reference XNB data and static XML only."""
from pathlib import Path
import math,csv,struct,re,subprocess
import numpy as np
D=Path(__file__).resolve().parent
R=D.parent
G=D.parents[2]
import xml.etree.ElementTree as ET
L=G/'Content/Levels'
maps={}
for n in ('Niflheim','Ruins','EndofWorld2'):
 for node in ET.parse(L/(n+'.lvl')).findall('Scenes/Scene'):
  path=L/node.text
  name=path.stem.lower()
  data={r['name'].lower():r for r in csv.DictReader(open(R/f'r13_map/{name}.tsv',encoding='utf-8-sig'),delimiter='\t')}
  maps[name]=(ET.parse(path).getroot(),data)
def pt(a,d):
 if a is None:return '-'
 q=d.get(a.lower())
 return a+str(tuple(round(float(q[t]),1) for t in 'xz')) if q else a

assert len(maps)==13
secrets=[];moose=[]
for name,(root,d) in maps.items():
 for el in root.iter():
  t=el.tag.lower()
  if t in ('spawnitem','assignitem','unlockmagick','spawnmagick','foundsecretarea','foundmoose'):
   print(name,t,el.get('item') or el.get('id') or el.get('magick') or el.get('magicktype'),pt(el.get('area'),d))
   if t=='foundsecretarea':secrets.append(name)
   if t=='foundmoose':moose.append(name)
assert secrets==['ru_s1','ru_s3s','ru_s4s'] and moose==['nh_s1','ru_s2','ew2_s2']
for name in ['fire_mechanism','cog_mechanism']:
 b=(D/(name+'.bin')).read_bytes()
 hp,status,n=struct.unpack_from('<i?i',b,171)
 res={k:m for k,m,c in [struct.unpack_from('<iff',b,180+i*12) for i in range(n)]}
 box=struct.unpack_from('<10f',b,b.index(b'box_pCube1')+10)
 if name=='fire_mechanism':assert hp==1 and res[8]==100 and res[16]==0 and np.allclose(box[3:6],[.3,.3,.3])
 else:assert hp==100000000 and res[16]==1 and res[8]==0
 print(name,hp,res,np.round(box[:6],2))
def read(fmt):
 global p
 q=struct.unpack_from('<'+fmt,b,p); p+=struct.calcsize('<'+fmt)
 return q[0] if len(q)==1 else q
def st():
 global p
 i=read('B');s=b[p:p+i];p+=i;return s
for f in D.glob('*.npc'):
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

A=None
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
def mesh(name):return np.loadtxt(R/f'r13_map/{name}-nav.tsv',skiprows=1)[:,1:].reshape(-1,3,3)
def coords(k,d):
 return np.array([float(d[k][i]) for i in 'xyz'])
def groups(A):
 P=list(range(len(A)))
 def root(i):
  while P[i]!=i:i=P[i]
  return i
 seen={}
 for i,(a,b,c) in enumerate(A):
  for u,v in ((a,b),(b,c),(c,a)):
   key=tuple(sorted((tuple(u),tuple(v))))
   if key in seen:P[root(i)]=root(seen[key])
   seen[key]=i
 return np.array([root(i) for i in range(len(P))])
b=(D/'dragon.bin').read_bytes()
zones={}
for m in re.finditer(rb'(?i)effect_lava\d',b):
 p=m.start();q=p+b[p-1]
 zones[int(b[p+11:q])]=np.array(struct.unpack_from('<3f',b,q))
pts=np.array([q[[0,2]] for q in zones.values()])
arr=[int(k) for k in re.findall(r'"effect_lava(\d+)"',(R/'r13_controls_late/Fafnir.cs').read_text('utf-8-sig'))]
groups=[[arr[int(j)] for j in g.split(',')] for g in re.findall(r'new int\[\d+\] \{ ([0-9, ]+) \}',(R/'r13_controls_late/Fafnir.cs').read_text('utf-8-sig'))][:4]

assert len(zones)==25 and sorted(sum(groups,[]))==sorted(zones.keys())
for hp,g in zip([28002,21002,14002,7002],groups):
 print(hp,'lava',[(k,zones[k][[0,2]].round(1).tolist()) for k in g])
for target in [(-1,-14),(-3,-12),(-1,-24.3)]:
 p=near([target[0],.52,target[1]],mesh('ru_s6bf'))[1]
 assert np.linalg.norm(p[[0,2]]-target)<.05
 print(target,'nearest lava emitter [m]',round(float(np.min(np.linalg.norm(pts-target,axis=1))),2))
assert 'mHitPoints < 3500f' in (R/'r13_bosses/Grimnir2.cs').read_text('utf-8-sig')
assert maps['ew2_s1'][0].find(".//trigger[@id='assatur_appears']/then/bossMessage").get('delay')=='11'
assert maps['ew2_s2'][0].find(".//enablePoi[@id='poi_moose']").get('delay')=='27'
print('Life blast radius, 1 vs 5',math.sqrt(1/5)*10,10)
for name in ['ru_s1','ru_s3']:
 d=maps[name][1];p=coords('poi_fire',d)
 print(name,'fire distances from clue',[round(float(np.linalg.norm(p-coords('fire'+str(i),d))),2) for i in range(3)])
a=mesh('ru_s5');b=(D/'ru5.bin').read_bytes();n=len(a);p=13356191
assert struct.unpack_from('<H',b,p-2)[0]==n
mask=np.array(list(b[p+24:p+25*n:25]))==0
S=a[mask];
p=11821962
n=struct.unpack_from('<I',b,p+1)[0]
assert b[p]==4 and b[p+5+n]==5
q=p+5+n; size=struct.unpack_from('<I',b,q+2)[0]
t=q+6+size; assert b[t]==3
h=t+5+8*struct.unpack_from('<I',b,t+1)[0]
stride,nv,nt,solid,canFreeze,auto=struct.unpack_from('<3i3?',b,h)
assert n==nv*stride and size==nt*6 and solid and canFreeze and not auto
v=np.ndarray((nv,3),'<f4',buffer=b,offset=p+5,strides=(stride,4))
tri=np.ndarray((nt,3),'<u2',buffer=b,offset=q+6)
molten=v[tri]
print('Freezable lava:',nv,nt,'solid',solid,'canFreeze',canFreeze,'autoFreeze',auto)
a=np.concatenate([S,molten]);mask=np.arange(len(a))<len(S)
def testline(A,start,end,n=80):
 u=np.linspace(start,end,n)
 p,q,r=A[:,:,[0,2]].transpose(1,0,2)
 M=np.stack((q-p,r-p),axis=2)
 good=np.abs(np.linalg.det(M))>1e-8
 M[~good]=np.eye(2)
 m=np.linalg.inv(M)
 w=np.einsum('tij,tkj->tki',m,u[None]-p[:,None])
 ids=((w>=-1e-4).all(2)&(w.sum(2)<=1.0001)&good[:,None])
 return np.where((mask[:,None]&ids).any(0),0,np.where(ids.any(0),1,2))
for src,dst in [((18,-28),(40,-39)),((40,-39),(40,-74)),((40,-76),(12,-70)),((-39,-144),(-49,-144)),((-62,-115),(-85,-114))]:
 line=testline(a,src,dst,48)
 print(src,dst,'dry/lava/unclassified XZ samples',np.bincount(line,minlength=3))
 assert 2 not in line
print('OK')

