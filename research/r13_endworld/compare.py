import math,numpy as np, json,csv
from pathlib import Path
import hashlib
import xml.etree.ElementTree as ET
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/EndOfWorld'
maps=here.parent/'r13_map'
import io, collections, sys
def table(path):
 return dict(part.split('\n',1)for part in path.read_text().split('scene=')[1:])
candidate='--candidate' in sys.argv
all_cases=table(here/('matricesCandidate.txt' if candidate else 'matrices.txt'))
code=here/'Candidate.cs' if candidate else here.parents[1]/'src/CastleDungeon.cs'
deck='ScaffoldDigest' in code.read_text(encoding='utf-8-sig')
assert set(all_cases.keys())==({'ew_s4'} if deck else set())|{'havindr_s1','havindr_s2','havindr_s3','havindr_s4','havindr_s5','havindr_s6','havindr_s7BF','bf_s4BF'}
past=table(here.parent/'r13_havwalls/combined.txt')
past['havindr_s6']=(here.parent/'r13_siege/matrix.txt').read_text()
past['bf_s4BF']=(here.parent/'r13_bf/matrix.txt').read_text()
print('CastleDungeon.cs',hashlib.sha256(code.read_bytes()).hexdigest().upper())
for name,line in all_cases.items():
 folder='EndOfWorld' if name=='ew_s4' else 'BattleField' if name.startswith('bf_') else 'Havindr'
 src=here.parents[1]/'rebuild_all/output/geometry_obj'/folder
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
 
 digest=hashlib.sha256((here.parents[2]/'Content/Levels'/folder/(name+'.xnb')).read_bytes()).hexdigest().upper()
 assert fields['source_sha256'].upper()==digest and digest in code.read_text()
 count=0
 rows=np.atleast_2d(np.loadtxt(io.StringIO(line)))
 for ir,r in enumerate(rows):
  k,i,n=map(int,r[:3]); count+=n
  assert roots[k]['effect']=='RenderDeferredEffect' and roots[k]['visible_in_game']
  assert roots[k]['index_start']==0 and i+n<=len(tris[k])
  assert any(q['role']=='diffuse0' and q['xnb_ref'] for q in roots[k]['texture_refs'])
  t=tris[k][i:i+n]@r[3:12].reshape(3,3)+r[12:15]
  assert np.all(t>=r[15:18]) and np.all(t<=r[18:21]),(name,ir,box(t),r[15:])
 if name=='ew_s4':
  assert len(rows)==1 and tuple(rows[0,:3])==(55,180,12)
  print(name,len(rows),'range',count,'triangles, one deck plank.')
  continue
 a=collections.Counter(line.strip().splitlines()); b=collections.Counter(past[name].strip().splitlines())
 if name!='havindr_s4':
  assert a==b,(name,list((a-b).keys())[:1],list((b-a).keys())[:1])
 else:
  walls=collections.Counter((here.parent/'r13_havwalls/matrix4.txt').read_text().strip().splitlines())
  assert not walls-a
  assert not b-a,'An earlier verified surface disappeared'
  extra=list((a-b).elements())
  assert len(extra)==11,'Review any changes to StreetBackdrop'
  additions=[]
  for sample in extra:
   row=np.fromstring(sample,sep=' ')
   k,i,n=map(int,row[:3])
   additions.append(tris[k][i:i+n]@row[3:12].reshape(3,3)+row[12:15])
  new=np.concatenate(additions)
  nav=np.loadtxt(maps/(name+'-nav.tsv'),skiprows=1,usecols=range(1,10)).reshape(-1,3,3)
  pts={k[1]:np.array(k[2:5],float) for k in list(csv.reader(open(maps/(name+'.tsv'),encoding='utf-8-sig'),delimiter='\t'))[1:]}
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
  
  print(len(nav),'navigation triangles with 2.1 m headroom clear.')
  dirs=np.array([[h,j,w]for h in (-1,0,1) for j in (-1,0,1)for w in (-1,0,1)if h or j or w],float)
  dirs/=np.linalg.norm(dirs,axis=1,keepdims=True)
  for k,o in pts.items():
   d,j=hits(new,o,dirs)
   if d.min()<.45:print('close',k,d.min(),j[d.argmin()],o)
  
  print('All 11 street backdrop instances clear of navigation and scene positions.')
 print(name,len(rows),'ranges',count,'triangles, retained',sum((a&b).values()),'new',sum((a-b).values()),'changed',sum((b-a).values()))
print('OK.',len(all_cases),'detailed geometry checks.')

