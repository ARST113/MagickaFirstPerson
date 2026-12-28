from extra import *
import re
def verify():
 src=(here/'Ledge.cs').read_text(encoding="utf-8-sig")
 span=src[src.index('            BiTreeRootNode ledge = '):src.index('            // Run the two rails ')]
 numbers=lambda s:[float(x)for x in re.findall(r'(?<![A-Za-z])[-+]?(?:\d+(?:\.\d*)?|\.\d+)',s)]
 shift=numbers(span.split('Matrix.CreateTranslation(')[1].split(');')[0])
 rows=span.split('rock.Pieces.Add(new Surface(ledge,')[1:]
 a=Room("mi_s3")
 adjusted=[]
 for row in rows:
  d,start,count=map(int,numbers(row.split('offset')[0]))
  bounds=np.array(numbers(row.split('BoundingBox')[1])).reshape(2,3)
  assert d in (2,5) and a.r[d]['visible_in_game']and tx(a.r[d])and a.r[d]['vertex_stride']==60
  t=a.t[155][start:start+count]+shift
  assert t.shape[0]==count and (t>=bounds[0]).all()and(t<=bounds[1]).all()
  print('donor',d,tx(a.r[d]),'faces',start,start+count-1,'inside bounds')
  adjusted.append(t)
 candidates=np.vstack(adjusted)
 v=verts('vertex',155);f=faces(155)
 assert v.shape==(48,15)and f.shape==(26,3)
 assert np.allclose(v[f,:3]+shift,candidates,atol=.00001,rtol=0)
 assert (v[:,8:11]==0).all() and (v[:,11]==1).all()
 for index in (3,12):assert np.max(np.abs(np.linalg.norm(v[:,index:index+3],axis=1)-1))<.0001
 assert not probe(a.n,candidates)
 n=np.cross(candidates[:,1]-candidates[:,0],candidates[:,2]-candidates[:,0])
 n/=np.linalg.norm(n,axis=1)[:,None]
 frontgap=-n@shift
 assert np.min(frontgap)>.001
 print('matched native XYZ + offset',shift,'unit normal/tangent, 0 navigation intersections, min front displacement in mm',round(float(np.min(frontgap)*1000),2))
 seam=verts('vertex',2)
 for point in v[f[0,:2]]:
  j=np.argmin(np.linalg.norm(point[:3]-seam[:,:3],axis=1))
  assert np.linalg.norm(point[:3]-seam[j,:3])<.0001
  assert np.linalg.norm(point[6:8]-seam[j,6:8])<.0001
 print('Both UV endpoints at the floor seam match root 2.')
 t,r,i=extra();eyes,ds,h,r0,i0=floorHitData()
 h1,k=front.rays(t,eyes,ds)
 pick=(k>=0)&(h1<h)
 base=np.minimum(h,h1)
 edge=pick&(r[k]==155)
 depth,idx=front.rays(candidates,eyes,ds)
 hits=(idx>=0)&(depth<base)
 assert np.array_equal(hits,edge)
 d0=base[hits];d1=depth[hits]
 print('angular checks',hits.size,'native ledge hits',int(edge.sum()),'covered',int(hits.sum()),'other nearer objects replaced',int(np.sum(hits&~edge)))
 print('24-bit depth, 0.15 near plane minimum difference',round(float(np.min(.15*(1/d1-1/d0))*2**24),2))
 assert np.min(.15*(1/d1-1/d0))*2**24>1
 for n in ('shaftMainH9','shaftMainH10','shaftMainH11','shaftMainH12','shaftMainH13','shaftMainH15','shaftMainH25','shaftMainH30'):
  o,d,h,r0,j,rgb=samples(n)
  arr=d.reshape(-1,3)
  h1,k=front.rays(t,o[None,:],arr)
  old=(k[0]>=0)&(h1[0]<h.ravel())&(r[k[0]]==155)
  depth,idx=front.rays(candidates,o[None,:],arr)
  hits=(idx[0]>=0)&(depth[0]<np.minimum(h.ravel(),h1[0]))
  print(n,'existing ledge',int(old.sum()),'covered',int((hits&old).sum()),'new',int((hits&~old).sum()))
if __name__=="__main__":verify()

