import math,numpy as np, json,csv
from pathlib import Path
import hashlib
import xml.etree.ElementTree as ET
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/BattleField'
maps=here.parent/'r13_map'
name='bf_s4BF'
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
nav=np.loadtxt(maps/(name+'-nav.tsv'),skiprows=1,usecols=range(1,10)).reshape(-1,3,3)
pts={k[1]:np.array(k[2:5],float) for k in list(csv.reader(open(maps/(name+'.tsv'),encoding='utf-8-sig'),delimiter='\t'))[1:]}
def tx(k):return ','.join(Path(i['xnb_ref']).name for i in roots[k]['texture_refs']if i['role'].startswith('diffuse') and i['xnb_ref'])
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
def rays(step=2,hi=89):
 y,x=np.meshgrid(np.deg2rad(np.arange(-hi,hi+.1,step)),np.deg2rad(np.arange(-179,180,step)),indexing='ij')
 return np.column_stack((np.sin(x.ravel())*np.cos(y.ravel()),np.sin(y.ravel()),np.cos(x.ravel())*np.cos(y.ravel())))
def shell(keys):
 return np.concatenate([tris[i]for i in keys]), np.concatenate([np.full(len(tris[i]),i) for i in keys])
keys=[0,1,2,3,4,5,16,21,22,23,45];allgeom,idx=shell(keys)
positions=[(2.66,1.58,-8.5),(3.99,1.80,-28.46),(0,2.60,-37.5),(-8,2.56,-46),(11,1.8,-41),(15,1.8,0),(0,2.6,-53),(0,2.6,-59.2),(-2,1.58,14),(0,1.58,31)]
def readmat():
 rows=np.loadtxt(here/'matrix.txt')
 results=[]
 for ir,row in enumerate(rows):
  k,i,n=map(int,row[:3])
  assert roots[k]['effect']=='RenderDeferredEffect' and roots[k]['visible_in_game']
  assert roots[k]['index_start']==0 and i+n<=len(tris[k])
  assert tx(k)==('wall_cracked01_0'if k==23 else 'troll_wall_0' if k==4 else 'stonetile00_0')
  m=row[3:12].reshape(3,3)
  t=tris[k][i:i+n]@m+row[12:15]
  assert (t>=row[15:18]).all() and (t<=row[18:]).all(),(ir,box(t),row[15:])
  results.append(t)
 return rows, np.concatenate(results)
cap,new=readmat()
scene=np.concatenate([allgeom,new])
sceneidx=np.concatenate([idx,np.full(len(new),-2)])

folder=here.parents[2]/'Content/Levels/BattleField'
assert fields['source_sha256'].upper()==hashlib.sha256((folder/(name+'.xnb')).read_bytes()).hexdigest().upper()
xml=ET.parse(folder/(name+'.xml')).getroot()
assert xml.findtext('model')==name and xml.findtext('Indoor').lower()=='true'
assert len(new)==194 and len(cap)==91
print(len(cap),'native spans,',len(new),'triangles. XNB, original texture, visibility, index and actual transformed bounds checked.')

def clear(a,b):
 v=b-a
 length=np.linalg.norm(v)
 if length<1.e-6:return
 d,j=hits(new,a,(v/length)[None,:])
 assert d[0]>length,(a,b,j[0],a+d[0]*(v/length))

# Conservative vertical extrusion of each nav triangle, plus 2D separating
# axes for each candidate pair, including vertical wall projections.
def overlaps(xz,other):
 for m in (xz,other):
  for e in m-m[[1,2,0]]:
   ax=np.array([e[1],-e[0]])
   if np.linalg.norm(ax)<1.e-9:continue
   p,q=xz@ax,other@ax
   if p.max()<q.min() or p.min()>q.max():return False
 return True

for i,t in enumerate(nav):
 lo=t.min(0);hi=t.max(0)+[0,2.1,0]
 for j in np.flatnonzero(((new.max(1)>=lo)&(new.min(1)<=hi)).all(axis=1)):
  assert not overlaps(t[:,::2],new[j,:,::2]),(i,j,t,new[j])
 for a,b in zip(t,t[[1,2,0]]):
  clear(a,b)
  clear(a+[0,1.58,0],b+[0,1.58,0])
print(len(nav),'nav prisms,',6*len(nav),'edge tests at foot and eye height clear.')

# The endpoint lies at y=1.1137 over the restored stone floor. Confirm space
# overhead and around all locators at body height while allowing this support.
dr=rays(8)
dr=dr[dr[:,1]>=0]
for k,p in pts.items():
 d,j=hits(new,p,dr)
 assert d.min()>.36,(k,p,d.min())
assert {'move_end','king','captain','soldier','boss_spawn'}<=pts.keys()
for e in xml.findall('.//Move'):
 assert e.attrib['position'].lower() in pts
# The fourth move exists but the exported scene contains only start0..start2.
assert {'start0','start1','start2'}<=pts.keys()
pairs=[('start'+str(i),'move'+str(i)) for i in range(4) if 'start'+str(i) in pts]
pairs+=[('move'+str(i),'move_end') for i in range(4)]
pairs+=[('spawnsoldier'+str(i),'movesoldier'+str(i))for i in range(1,13)]
for char in ['king','captain','soldier']:
 pairs += [('spawn_'+char,'move'+char),('move'+char,char)]
for a,b in pairs:
 for h in (0,1.58): clear(pts[a]+[0,h,0],pts[b]+[0,h,0])
npaths=0
for x in np.linspace(-1.12,1.21,23):
 for y in np.linspace(1.13,5.9,11):
  clear(np.array([x,y,-50.5]),np.array([x,y,-59.78]))
  npaths+=1
for x in np.linspace(-6.19,6.17,25):
 for y in np.linspace(.10,4.7,11):
  clear(np.array([x,y,3.8]),np.array([x,y,41.45]))
  npaths+=1
print(len(pts),'locators,',len(pairs),'scripted paths,',npaths,'north/south corridor paths clear.')
def floor_at(o):
 d,j=hits(scene,np.asarray(o),np.array([[0,-1.,0]]))
 assert j[0]>=0 and sceneidx[j[0]]==-2 and .01<d[0]<1.13,(o,d)
for k in ('move_end','king','soldier','captain'):floor_at(pts[k])
for x in (-1.10,0,1.22):
 for z in np.linspace(-59.65,-55.47,90):floor_at([x,1.76,z])
for x in (-6.25,0,6.25):
 for z in np.linspace(32.78,41.31,90):floor_at([x,.5,z])
print('All four scripted endpoints and 540 approach floor samples supported.')
for k in range(6,16):
 t=tris[k].reshape(-1,3)
 for q in t[t[:,1]==t[:,1].max()]:
  d,j=hits(new,q,np.asarray([[0,1.,0]]))
  assert j[0]!=-1 and d[0]>.24,(k,q,d)
print('All ten original capitals clear of restored pitched roof.')

def base_samples():
 for i,t in enumerate(tris[4]):
  lows=t[t[:,1]<.02]
  if len(lows)!=2: continue
  a,b=lows
  vec=(a+b)*.5
  g=np.cross([0,1,0],b-a);g/=np.linalg.norm(g)
  if g@(-vec+[0,0,-15])<0:g=-g
  origin=vec+g*1.1 + [0,1.52,0]
  lowpts=np.array([a+(b-a)*t for t in np.linspace(.001,.999,77)])
  ds=np.concatenate([lowpts*np.array([1.,fraction,1.])-origin for fraction in [.08,.32,.54,.88]])
  yield i,origin,ds
for i,o,d in base_samples():
 depths,j=hits(scene,o,d)
 mm=(j<0)|np.isin(sceneidx[j],[21,22])
 assert not mm.any(),(i,mm.sum())

print('All native plinth seams tested.')
positions += [(0,1.56,6),(15,1.65,5.7),(-12,1.56,-24),(13.66,1.58,-24.3)]
positions += [(-17,1.58,5.6),(16.21,1.58,5.8),(-16.9,1.58,-21.5),(16.45,1.52,-22.2),(-12,1.5,-29.4),(12,1.61,-28),(11.4,1.56,-39.4),(1.2,2.52,-59.6),(-1.1,2.55,-56.4),(6.1,1.56,32.62),(-6.19,1.56,12),(0,1.56,41.28),(-6.45,1.55,13.43),(0,1.58,-14.5)]
d=rays()
total=0
for o in positions:
 _,i0=hits(allgeom,o,d)
 _,i1=hits(scene,o,d)
 old=(i0==-1)|np.isin(idx[i0],[21,22])
 missing=(i1==-1)|np.isin(sceneidx[i1],[21,22])
 print(o,'sky or untextured mask in original',old.sum(),'after',missing.sum())
 assert not missing.any(),(o,d[missing][0])
 total+=old.sum()
print('OK.',len(positions),'positions x',len(d),'directions =',len(positions)*len(d),'rays against structural geometry only,',total,'original misses or untextured masks, zero after.')

