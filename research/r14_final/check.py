from regions import *
from candidate import cases
import io,sys

def prism_contact(tri,nav):
 # SAT for the full triangular prism, excluding degenerate axes.
 d=np.array([[0,-.05,0],[0,2.1,0]])
 vertices=(nav[:,None]+d).reshape(-1,3)
 e=nav-nav[[1,2,0]]
 g=tri-tri[[1,2,0]]
 z=np.array([0,1.,0])
 axes=np.vstack([np.cross(e[0],e[1]),np.cross(g[0],g[1]),np.cross(e,z),np.cross(np.vstack([e,z])[:,None,:],g).reshape(-1,3)])
 p,q=axes@tri.T,axes@vertices.T
 return not (((p.max(1)+1.e-6)<q.min(1))|((q.max(1)+1.e-6)<p.min(1))).any()

def probe(n,t):
 lower=t.min(1);upper=t.max(1);bad=[]
 for i,p in enumerate(n):
  lo=p.min(0)-[0,.05,0]
  hi=p.max(0)+[0,2.1,0]
  for j in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
   if prism_contact(t[j],p):bad.append((i,int(j)))
 return bad
def matrix_file(file):
 return dict(block.split('\n',1) for block in (here/file).read_text().split('scene=')[1:])
def boxhit(t,lo,hi):
 if (t.max(0)<lo).any() or (t.min(0)>hi).any():return False
 edge=t-t[[1,2,0]]
 test=np.vstack([np.cross(edge[0],edge[1]),np.cross(edge[:,None,:],np.eye(3)).reshape(-1,3)])
 projection=test@(t-.5*(lo+hi)).T
 reach=np.abs(test)@(.5*(hi-lo))
 return not ((projection.min(1)>reach+1.e-6)|(projection.max(1)<-reach-1.e-6)).any()
def moving(name,t):
 count=0;bad=[];swept={}
 lower=t.min(1);upper=t.max(1)
 for row in csv.DictReader(open(here/'parts.tsv'),delimiter='\t'):
  if row['model']!=name or int(row['triangles'])==0:continue
  count+=1
  lo,hi=np.array([float(row[k]) for k in ('x0','y0','z0','x1','y1','z1')]).reshape(2,3)
  swept.setdefault(row['part'].split('@')[0],[]).append((lo,hi))
  for i in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
   if boxhit(t[i],lo,hi):bad.append((row['part'],int(i)))
 for name,boxes in swept.items():
  for k in range(len(boxes)-1):
   lo=np.array(boxes[k:k+2])[:,0].min(0);hi=np.array(boxes[k:k+2])[:,1].max(0)
   for i in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
    if boxhit(t[i],lo,hi):bad.append((name+' union '+str(k),int(i)))
 if swept:print(sum(len(a)-1 for a in swept.values()),'consecutive pairs of frame bounds checked.')
 print(count,'animation pose bounds, intersections',len(bad))
 assert not bad,bad[:10]
def matrix_mesh(name,lines,source='Candidate.cs'):
 t,n,p,r,x,h=load(name)
 assert h in (here/source).read_text(encoding="utf-8-sig")
 rows=np.atleast_2d(np.loadtxt(io.StringIO(lines)))
 tr=[]
 for row in rows:
  k,i,j=map(int,row[:3])
  assert 0<=i<i+j<=len(t[k])
  assert r[k]['index_start']==0 and r[k]['visible_in_game'] and r[k]['effect']=='RenderDeferredEffect' and tx(r[k])
  m=row[3:12].reshape(3,3)
  assert abs(np.linalg.det(m))>.001
  a=t[k][i:i+j]@m+row[12:15]
  assert np.all(a>=row[15:18]) and np.all(a<=row[18:21]),(k,i,j,box(a),row[15:])
  tr.append(a)
 print(name,len(rows),'draw ranges,',len(np.concatenate(tr)),'triangles, validated source hashes, materials and bounds')
 return np.concatenate(tr)
def paths(a,t):
 p=a.p;name=a.name
 checked=[]
 def pair(src,dst):
  if src not in p or dst not in p:return
  q=p[src];v=p[dst]
  checked.append((q,v,src+' -> '+dst))
 for i in range(4):
  s=str(i)
  for prefix,target in [('start','move'),('upper','uppermove'),('back','moveback'),('move','move2_')]:
   pair(prefix+s,target+s)
 for k in p:
  if name=='ru_s4' and k.startswith('spawn_warrior'):
   # Four straight spawn-to-destination segments cut through the unmodified
   # masonry. Model the walk through the native open gate at nav59 as well.
   goal='move_'+k[6:]
   gate=a.n[59].mean(0)
   checked.extend([(p[k],gate,k+' -> open gate'),(gate,p[goal],goal+' from open gate')])
   for elem in a.x.iter():
    if elem.attrib.get('area')==k:
     for step in elem:
      target=step.attrib.get('position')
      if target in ('move_up','move_down'):checked.append((p[k],p[target],k+' -> '+target))
  elif k.startswith('spawn_'): pair(k,'move_'+k[6:])
 for key in ['trigger_exit','trigger_exit2','trigger_smith','trigger_move','trigger_secret','fire0','fire1','fire2','poi_fire','poi_moose','spawn_smith','spawn_item0','spawn_outdoors1','spawn_outdoors0','cog','camera_gates','camera_backup','camera_focus','fafnir_spawn','spawn_vlad','spawn_captain0','move_catch','remove_point','exit','upper']:
  if key not in p:continue
  q=p[key];e=a.n.mean(1)+[0,.62,0]
  nearest=np.argsort(np.linalg.norm(e-q,axis=1))[:2]
  for i in nearest:checked.append((q,e[i],key+' to nav'+str(i)))
 for n in a.x.iter():
  target=n.attrib.get('target')
  if n.tag.lower()!='cameramove' or target not in p:continue
  q=p[target];off=np.array(n.attrib.get('offset','0,0,0').split(','),float)@a.axis
  if np.linalg.norm(off)>1e-4:checked.append((q,q+off,target+' offset'))
 h,j=rays(t,np.array([a for a,b,n in checked]),np.array([b-a for a,b,n in checked]))
 bad=np.flatnonzero(np.diag(h)<=1.)
 assert not len(bad),[(checked[i][2],int(j[i,i]))for i in bad]
 print(len(checked),'scripted paths, interactions and camera offsets clear.')
 if name=='ru_s4':
  q=np.array([p['spawn_warrior'+str(i)]for i in range(6)])
  d=np.array([p['move_warrior'+str(i)]for i in range(6)])-q
  h,j=rays(t,q,d)
  v,k=rays(a.t[0][692:714],q,d)
  hits=h.diagonal()<=1
  assert not (hits & (v.diagonal()>1)).any()
  delta=(v.diagonal()-h.diagonal())*np.linalg.norm(d,axis=1)
  assert np.max(np.abs(delta[hits]),initial=0)<.15
  print('Direct chords through existing corridor sides',np.flatnonzero(hits),'new obstructions 0')

def falling(a,local):
 # Fafnir launches debris at target.Y + 50 with random lateral offsets ±3.
 # For trajectories within the authored perimeter, verify the entire new roof clears the path.
 pos=a.n.mean(1)
 d=np.array([[0,1.,0.]])
 probes=np.concatenate([pos+[i,0,j]for i in np.arange(-3,4)for j in np.arange(-3,4)])
 mask=(abs(probes[:,0])<=22)&(probes[:,2]<=11.32)&(probes[:,2]>=-44.75)
 mask&=(probes[:,2]>-39.5)|(np.abs(probes[:,0])<16.1)
 mask&=(probes[:,2]>-33.8)|(np.abs(probes[:,0])<16.1)
 h,j=rays(local,probes[mask],d)
 assert h.min()>50,h.min()
 print(mask.sum(),'falling debris rays inside original vault, minimum overhead clearance',round(float(h.min()),2))
def audit():
 from tint import facelift
 maker=facelift if '--tint'in sys.argv else lambda f:f()
 variant='Tint' if '--tint'in sys.argv else 'Candidate'
 m0=matrix_file('matrices.txt');m1=matrix_file('matrices'+variant+'.txt')
 assert m0.keys()|{f().name for f,_,_ in cases}==m1.keys()
 assert all(m1[n]==txt for n,txt in m0.items())
 print('All',len(m0),'prior captured layouts retain matrices, ranges and bounding boxes.')
 total=navs=before=after=0
 for f,_,_ in cases:
  a=maker(f);name=a.name
  real=matrix_mesh(name,m1[name])
  dif=np.max(np.abs(real-a.world(a.mesh())))
  print('world transform error',round(dif,6))
  assert dif<.00017,dif
  local=real@a.axis
  bad=probe(a.n,local)
  assert not bad,bad[:10]
  print(len(a.n),'navigation prisms without contact from -0.05 to +2.10 m')
  moving(name,real)
  paths(a,local)
  tags,eyes,ds,h,j,v,k=dense(a,actual=local)
  dots=(j<0)&(k<0)
  if name=='ru_s6BF':
   falling(a,local)
   assert not dots[:,ds[:,1]>=0].any()
   lava=np.fromfile(here/'dragon-lava.xyz',dtype='<f4').reshape(-1,3,3)
   w,l=rays(lava,eyes,ds)
   print(len(lava),'lava faces, rays above fissures',dots.sum(),'rays past the lava',(dots&(l<0)).sum())
   dots&=l<0
  assert not dots.any(),[(tags[i],ds[j])for i,j in np.argwhere(dots)[:4]]
  total+=len(eyes)*len(ds);navs+=len(a.n)
  before+=int((j<0).sum());after+=int(dots.sum())
 print('PASS',navs,'prisms,',total,'rays.',before,'unbounded before,',after,'after including native lava.')
if __name__=='__main__':audit()

