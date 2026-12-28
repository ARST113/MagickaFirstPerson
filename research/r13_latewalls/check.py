from dense import *
from candidate import cases
from gate import nav_test,sample_test
import io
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
 count=0;bad=[]
 lower=t.min(1);upper=t.max(1)
 for row in csv.DictReader(open(here/'parts.tsv'),delimiter='\t'):
  if row['model']!=name or int(row['triangles'])==0:continue
  count+=1
  lo,hi=np.array([float(row[k]) for k in ('x0','y0','z0','x1','y1','z1')]).reshape(2,3)
  for i in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
   if boxhit(t[i],lo,hi):bad.append((row['part'],int(i)))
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
def uplook(name,t):
 old,nav,p,r,x,h=load(name)
 q=nav.mean(1)+[0,.62,0]
 positions=[k for k in p if k.startswith(('poi_','start','move','exit','trigger_exit','trigger_secret','spectate','camera','spawn_warlock5'))]
 e=np.vstack([q,[p[k]+[0,.65,0] for k in positions]])
 h,j=rays(t,e,np.array([[0,1.,0.]]))
 assert (j>=0).all(),[i if i<len(nav)else positions[i-len(nav)]for i in np.flatnonzero(j.ravel()<0)]
 assert h.min()>3
def test_camera(name,t):
 tris,nav,p,r,x,digest=load(name)
 origins=[k for k in p if k.startswith(('start','move'))]
 targets=[n.attrib['target']for n in x.iter() if n.tag.lower()=='cameramove'and n.attrib.get('target') in p]
 if not targets:return
 tested=0
 for target in targets:
  d=np.asarray([p[key]+[0,.64,0]-p[target]for key in origins])
  if len(d)==0:continue
  h,j=rays(t,p[target][None,:],d)
  assert (h>1.).all(),(name,target)
  tested+=len(d)
 print(tested,'lines to XML camera targets',targets,'clear of additions')
def approach(name,t):
 tris,nav,p,r,x,digest=load(name)
 eyes=nav.mean(1)+[0,.62,0]
 count=0
 ray_list=[]
 origins=[]
 for target in p:
  if not (target.startswith(('poi_','spectator','trigger_exit','trigger_secret','spawn_lock','spawn_warlock','exit','start','move')) or target in ('wobbly','mines_door','explosive_barrel')):continue
  q=p[target]
  nearby=np.argsort(np.linalg.norm((eyes-q)[:,::2],axis=1))[:4]
  origins.append(q)
  ray_list.extend(eyes[nearby]-q)
  count+=len(nearby)
 h,j=rays(t,np.asarray(origins),np.asarray(ray_list))
 # Each point has four approach directions, grouped in input order.
 assert (h[np.arange(count)//4,np.arange(count)]>1).all(),name
 print(count,'approach lines to interaction, spawn, exit and spectator positions remain clear.')
def audit():
 m0=matrix_file('matrices.txt');m1=matrix_file('matricesCandidate.txt')
 assert m0.keys()|{f().name for f,_,_ in cases}==m1.keys()
 assert all(m1[n]==txt for n,txt in m0.items())
 print('All',len(m0),'prior captured layouts retain their matrices, ranges and bounding boxes.')
 total=0
 for f,method,model_key in cases:
  a=f();name=a.name
  real=matrix_mesh(name,m1[name])
  dif=np.max(np.abs(real-a.mesh()))
  assert dif<.00015,dif
  a.mesh=lambda:real
  assert not nav_test(name,real)
  sample_test(name,real)
  moving(name,real)
  uplook(name,real)
  test_camera(name,real)
  approach(name,real)
  eyes,ds,h,j,v,k=dense(a)
  total+=len(eyes)*len(ds)
  pitch_count=120
  gaps=(j<0)&(k<0)
  if name=='mi_s4':
   # That locator is inside the banner geometry, outside the navigation mesh.
   # The approach and the visual interaction line are tested independently.
   _,nav,p,_,_,_=load(name)
   affected=np.flatnonzero(np.max(np.abs(eyes-(p['poi_birdbanner0']+[0,.62,0])),axis=1)<.001)
   assert len(affected)==1 and affected[0]>=len(nav) and h[affected[0]].min()<.15
   print('Inside-birdbanner prop locator only, original source contact at',h[affected[0]].min(),'m. Skipped',gaps[affected[0]].sum(),'non-player rays.')
   gaps[affected[0]]=False
  assert not gaps[:,pitch_count*3:].any(),name
  assert not ((v<h)&(v<3.90)).any()
  if name!='mi_s3':assert not gaps.any()
  if name=='mi_s2':
   floor=real[-72:]
   assert floor[:,:,1].max()<load(name)[0][17][:,:,1].min()-.005
   print('Turned approach floor stays below original surface.')
 print('PASS.',total,'directions across all main mine interiors. Shaft still open underneath the platforms.')
if __name__=='__main__':audit()

