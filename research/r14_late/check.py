from regions import *
def crossing(q,d,t,pad=.03):
 lo=t.reshape(-1,3).min(0)-pad
 hi=t.reshape(-1,3).max(0)+pad
 a=(lo-q)/np.where(np.abs(d)<1e-9,1e-9,d)
 b=(hi-q)/np.where(np.abs(d)<1e-9,1e-9,d)
 return np.minimum(a,b).max(1).clip(0)<=np.maximum(a,b).min(1)
def uncategorized(a,q,d):
 both=np.ones(len(q),bool)
 t=a.t
 if a.name=='sw_s3':
  for k in (18,19):both&=~crossing(q,d,t[k],.45)
  both&=~crossing(q,d,np.array([[-17.13,7.36,-20.4],[-12.07,13.4,-10.16]]))
 if a.name=='sw_s6':
  both&=~crossing(q,d,t[11],.3)
 if a.name=='sw_s7BF':
  t0=t[2]
  tt=t0[1614:]
  windows=[t0[i:i+538]for i in [0,538,1076]]+[tt[np.abs(tt[:,:,2].mean(1)+.22+5.30*i)<1.9]for i in range(4)]
  assert all(len(w)==538 for w in windows),[len(w) for w in windows]
  for window in windows:
   for win in (window,window*[-1,1,1]+[.489,-.042,0]):
    both&=~crossing(q,d,win,.20)
 return both

def prism_contact(tri,nav):
 # SAT for the full triangular prism, excluding degenerate axes.
 d=np.array([[0,-.25,0],[0,2.1,0]])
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
  lo=p.min(0)-[0,.25,0]
  hi=p.max(0)+[0,2.1,0]
  for j in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
   if prism_contact(t[j],p):bad.append((i,int(j)))
 return bad

from candidate import cases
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
  lo=np.array(boxes)[:,0].min(0);hi=np.array(boxes)[:,1].max(0)
  for i in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
   if boxhit(t[i],lo,hi):bad.append((name+' union',int(i)))
 if swept:print(len(swept),'unions of animated window bounds checked.')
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
def paths(name,t):
 tris,nav,p,r,x,digest=load(name)
 tested=[]
 def add(q,v,title):
  tested.append((q,v,title))
 eyes=nav.mean(1)+[0,.62,0]
 for key,q in p.items():
  if not key.startswith(('poi_','spawn','trigger_','exit','start','move','boss','vlad','intro','camerabox')):continue
  # The nearest two cells always lie in the same room, even along the long approach.
  # A more distant center can be in another wing behind the corner.
  nearby=np.argsort(np.linalg.norm((eyes-q)[:,::2],axis=1))[:2]
  for i in nearby:add(q,eyes[i],key+' to nav'+str(i))
 for n in x.iter():
  target=n.attrib.get('target')
  if n.tag.lower()!='cameramove' or target not in p:continue
  q=p[target]
  off=np.array(n.attrib['offset'].split(','),float)
  add(q,q+off,target+' offset')
  # Positions occupied by the four wizards when the script moves the camera.
  key='intro' if name=='sw_s3' else 'vlad'
  for i in range(4):add(q,p[key+str(i)]+[0,.62,0],target+' to '+key+str(i))
 for k,q in p.items():
  if k.startswith('start'):
   i=k[-1]
   add(q,p['move'+i],k+' arrival')
   if 'intro'+i in p:add(p['move'+i],p['intro'+i],k+' intro')
   if 'vlad'+i in p:add(p['move'+i],p['vlad'+i],k+' boss')
  elif k.startswith('spawn_') and 'move_'+k[6:]in p:add(q,p['move_'+k[6:]],k+' advance')
  elif k.startswith('spawn_window_'):
   target='trigger_window1' if 'left' in k else 'trigger_window2'
   add(q,p[target],k+' to '+target)
 h,j=rays(t,np.array([a for a,b,n in tested]),np.array([b-a for a,b,n in tested]))
 bad=np.flatnonzero(np.diag(h)<=1.)
 assert not len(bad),[(tested[i][2],int(j[i,i]))for i in bad]
 print(len(tested),'lines to interaction, entry, camera target and scripted spawn positions unobstructed.')
def audit():
 m0=matrix_file('matrices.txt');m1=matrix_file('matricesCandidate.txt')
 assert m0.keys()|{f().name for f,_,_ in cases}==m1.keys()
 assert all(m1[n]==txt for n,txt in m0.items())
 print('All',len(m0),'prior captured layouts retain matrices, ranges and bounding boxes.')
 total=navs=before=after=approachable=0
 for f,_,_ in cases:
  a=f();name=a.name
  real=matrix_mesh(name,m1[name])
  dif=np.max(np.abs(real-a.world(a.mesh())))
  print('world transform error',round(dif,6))
  assert dif<.00017,dif
  local=real@a.axis
  bad=probe(a.n,local)
  assert not bad,bad[:10]
  print(len(a.n),'full navigation prisms without contact from -0.25 to +2.10 m')
  moving(name,real)
  paths(name,real)
  axis=np.array([[0,-1.,0.],[0,1.,0.]])
  eye=a.n.mean(1)+[0,.62,0]
  u,r=rays(a.static(),eye,axis);w,s=rays(local,eye,axis)
  assert not ((s<0)&(r<0)).any()
  assert w[:,1].min()>4.5
  if name=='sw_s3':assert np.flatnonzero(r[:,0]<0).tolist()==[6,36]
  print('All navigation centers covered above and below, new floor samples',int((r[:,0]<0).sum()))
  tags,eyes,ds,h,j,v,k=dense(a,actual=local)
  dots=(j<0)&(k<0)
  eligible=np.array([not(name=='sw_s6' and tag=='trigger_exit') for tag in tags])
  # The center of this trigger is two meters beyond the closed door.
  # Check the reachable edge in addition to the navigation and approach tests.
  if name=='sw_s6':
   assert a.n[:,:,2].min() > a.p['trigger_exit'][2]+2
   door=np.array([[.07,5.37,-35.80],[.5,5.37,-35.67],[-.5,5.37,-35.67]])
   dv,dk=rays(local,door,ds)
   assert dv.min()>1.4
  ii,jj=np.where(dots&eligible[:,None])
  missed=uncategorized(a,eyes[ii],ds[jj])
  print(len(ii),'remaining among visible player positions, unclassified',missed.sum())
  assert not missed.any(),[(tags[i],ds[jj[k]])for k,i in enumerate(ii)if missed[k]][:5]
  assert v[:len(a.n)].min()>.74
  total+=len(eyes)*len(ds);navs+=len(a.n)
  before+=int((j<0).sum());after+=int(dots.sum());approachable+=len(ii)
 print('PASS',navs,'prisms,',total,'rays.',before,'unbounded before,',after,'after,',approachable,'towards window openings or the damaged parapet,',after-approachable,'beyond the closed door.')
if __name__=='__main__':audit()

