from collar import *
def verify():
 a,t,c,split=layout()
 b=np.fromfile(here/'tiled.bin',dtype='<f4').reshape(-1,20)
 ring=np.fromfile(here/'ring.bin',dtype='<f4').reshape(-1,20)
 ix=np.fromfile(here/'index.bin',dtype='<u2').reshape(-1,3)
 cut=np.fromfile(here/'cut.bin',dtype='<u2').reshape(-1,3)
 assert np.array_equal(np.flatnonzero((ix!=cut).any(1)),cap)
 assert (cut[cap,:]==ix[cap,:1]).all()
 assert np.array_equal(ring[:,3:],b[:,3:])
 rim=ring[ix[966:1008],:3].astype(float)
 delta=np.max(abs(collar(a)-local(rim)))
 print('rim measured C# vs expected %.7f'%delta)
 assert delta<.00003
 assert np.all(rim>[-26.1,-1.8,6.3])and np.all(rim<[-16.5,5,11.8])
 assert not probe(a.n,t[split:])
 native={i for i,j in probe(a.n,a.t[5][966:1008])}
 result={i for i,j in probe(a.n,rim)}
 print('7 triangles collapsed, other 1172 untouched. Previously touched lip nav',sorted(native),'with collar',sorted(result))
 assert result==native=={341,342}
 # Exact boundary edges of the refitted original 42 triangles.
 q=np.round(local(a.t[5][966:1008]),4)
 edges={}
 for n in range(42):
  for m in range(3):
   pts=(m,(m+1)%3)
   key=tuple(sorted(tuple(x)for x in q[n,list(pts)]))
   edges.setdefault(key,[]).append((n,pts))
 seams=0
 for edge,matches in edges.items():
  if len(matches)==1:
   n,end=matches[0]
   k=0 if q[n,end[0],2]<.7 else 1
   target=a.t[5][966+n] if k==0 else t[split+n]
   assert np.max(abs(rim[n,list(end)]-target[list(end)]))<.00003
   seams+=1
  else:assert len(matches)==2
 print('matched exterior and chamber seams',seams)
 # Eye sweep across the low inner edge. Both lit paths use the same portal.
 eyes=np.stack([np.full(400,.18),np.full(400,.995),np.linspace(-.75,2.4,400)],1)
 d=fan(np.arange(-180,180,4),np.arange(-88,89,6))
 def clearance(tris):
  h,j=rays(tris,eyes,d)
  return float(h.min())
 stock=clearance(local(a.t[5][966:1008]))
 new=clearance(local(rim))
 print('minimum eye clearance around the throat (400 samples), original sides %.4f, new ring %.4f'%(stock,new))
 assert new>=stock-.0001
 a,b,r,i,q,cc=nearby()
 p=np.array([[x,.995,z]for x in (-.64,.08,.72,1.05)for z in (-4.2,-2.8,-1.1,-.38,-.1,.12,.33,.72,1.1,1.5)])
 d=fan(np.arange(-179,180,4),np.arange(-86,88,4))
 base=np.concatenate([b,q]);final=np.concatenate([base,local(rim)])
 h,j=rays(base,p,d)
 f,k=rays(final,p,d)
 print('40 near views; rear gap rays',int(np.sum((j<0)&(d[:,2]<0))),'before,',int(np.sum((k<0)&(d[:,2]<0))),'after')
 assert not ((k<0)&(d[:,2]<0)).any()
 o,d=frame('mines15o',4);p=local(o)
 h,j=rays(final,p[None,:],d.reshape(-1,3)@axis)
 ff,kk=front.rays(np.concatenate([final,q[:,::-1],local(rim)[:,::-1]]),p[None,:],d.reshape(-1,3)@axis)
 assert not ((j>=0)&(kk<0)).any()
 print('mines15o 4px view',int(np.sum(j>=len(base))),'samples touched by ring, front-cull only misses 0')
 t=np.concatenate([t,rim])
 for mode in ('front','all'):room(a,t,c,split,mode)
if __name__=="__main__":verify()

