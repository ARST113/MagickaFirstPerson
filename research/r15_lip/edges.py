from sight import *
import front
def targets(a,c):
 n=a.n
 starts=n.mean(1)
 watchers=[starts+[0,y,0] for y in (.22,.88)]
 # Additional mouth, interior camera and side-path samples.
 eyes=[[x,.995,z]for x in (-.58,.08,.77,1.05)for z in (-4.2,-2.8,-1.1,-.38,-.1,.12,.33,.72,1.1,1.5,2,2.4,3.8,5.1)]
 watchers.append(world(np.array(eyes)))
 watchers.append(np.array([camera(n)[0] for n in names]))
 watchers=np.vstack(watchers)
 w=np.array([[i,j,5-i-j]for i in range(6)for j in range(6-i)])/5
 # Include samples immediately next to all cap edges.
 w=.998*w+.002/3
 targets=(w@c).reshape(-1,3)
 o=np.repeat(watchers,len(targets),axis=0);d=np.tile(targets,(len(watchers),1))-o
 return o,d
def room(a,t,c,split,mode):
 rt=front if mode=='front' else sys.modules['ray']
 tris=np.concatenate([t,t[split:,::-1]])if mode=='front'else t
 o,d=targets(a,c)
 # Direct views
 mark=len(d)
 ranges=[]
 for name in names:
  p,v=frame(name,6);v=v.reshape(-1,3)
  span=slice(len(d),len(d)+len(v));ranges.append((name,span))
  o=np.vstack([o,np.tile(p,(len(v),1))]);d=np.vstack([d,v])
 book=[]
 for z in [4.5,2.4,1.8,1.2,.7,.25,0,-.17]:
  eye=np.array([.18,.995,z])
  d=np.vstack([d,a.p['spawn_item0']-world(eye)]);o=np.vstack([o,world(eye)])
  book.append((z,len(d)-1))
 h,j=rt.segments(tris,o,d)
 hc,jc=rt.segments(c,o,d)
 pre=(hc>0)&(hc<h)
 changed=pre&(np.arange(len(pre))<mark)
 aa=local(o)
 outward=aa[:,2]>1.4
 exterior=changed&outward
 leak=exterior&(j<0)
 print(mode,len(o[:mark]),'exposure through lip',exterior.sum(),'chamber backing cells',np.sum(exterior&(j>=split)),'leaks',leak.sum())
 if leak.any(): print('  first 4 leaked start points',aa[leak][:4].round(2),'direction', (d[leak][:4]@axis).round(2))
 interior=changed&~outward
 free=interior&(j<0)
 print('From behind cap: exposed',interior.sum(),'sky',free.sum())
 def investigate(mask):
  if not mask.any():return
  p=aa[mask];v=d[mask]@axis
  q=p+((2.12-p[:,2])/v[:,2])[:,None]*v
  print('  free directions z',v[:,2].min().round(4),v[:,2].max().round(4),'mouth silhouette',box(q))
  if (v[:,2]<=0).any():print('  other origins',p[v[:,2]<=0][:4].round(2))
 investigate(free)
 assert ((d[free]@axis)[:,2]>0).all()
 for name,sp in ranges:
  print(name,'cap',int(np.sum(pre[sp])),'cave',int(np.sum(j[sp]>=split)),'sky',int(np.sum(j[sp]<0)),'minD',float(h[sp].min()))
  mask=np.zeros(len(j),bool);mask[sp]=True
  if name=='mines15o':investigate(mask&(j<0))
 for z,key in book:
  print('  book',z,'prev',min(h[key],hc[key]).round(3),'now',h[key].round(3))
  assert h[key]>1
 assert not leak.any()
def run():
 a,t,c,split=layout()
 x=np.fromfile(here/'index.bin',dtype='<u2').reshape(-1,3)
 y=np.fromfile(here/'cut.bin',dtype='<u2').reshape(-1,3)
 assert np.array_equal(np.flatnonzero((x!=y).any(1)),cap)
 assert (y[cap,:]==x[cap,:1]).all()
 assert not probe(a.n,t[split:])
 print('Collapsed only 7 triangles. All',len(a.n),'navigation triangles retained.')
 for i in range(7):
  for j in range(3):
   u,v=c[i,j],c[i,(j+1)%3]
   selected=((np.linalg.norm(a.t[5]-u,axis=2)<.0001).any(1)&(np.linalg.norm(a.t[5]-v,axis=2)<.0001).any(1))
   assert selected.sum()>=2
 if not (here/'Front.exe').exists():front.buildray()
 for mode in ('front','all'):room(a,t,c,split,mode)
if __name__=="__main__":run()

