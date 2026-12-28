from views import *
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

