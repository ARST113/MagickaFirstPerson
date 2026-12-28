from verify import *
from collections import defaultdict
def liquids():
 for name in ('sw_s1','sw_s2','sw_s4','sw_s5'):
  a=Scene(name);n=samples(a.n)
  eyes=n+[0,.75,0]
  look=np.array([[0,-1.,0]])
  t,k,_=group({i:v for i,v in a.phys.items() if i!=10})
  h,id=front.rays(np.concatenate((t,t[:,::-1])),eyes,look)
  v,x=front.rays(a.mesh()[0],eyes,look)
  water={}
  for row in csv.DictReader(open(here/'waters.tsv'),delimiter='\t'):
   if row['scene']!=name or row['collision']!='True':continue
   wet=np.fromfile(here/(name+'-water-'+row['offset']+'.bin'),'<f4').reshape(-1,3,3).astype(float)
   assert int(row['triangles'])==len(wet)
   water[int(row['offset'])]=wet
  t,r,_=group(water)
  u,y=front.rays(np.concatenate((t,t[:,::-1])),eyes,look)
  dry=id[:,0]<0;miss=x[:,0]<0;wet=y[:,0]>=0
  print(name,len(eyes),'no collision faces',int(dry.sum()),'no front-facing ground',int(miss.sum()),'covered by water',int(((dry|miss)&wet).sum()),'of',int((dry|miss).sum()))
  print('  nearest surface water on',int((wet&(u[:,0]<h[:,0])).sum()),'rays. No ground or water:',int((dry&~wet).sum()))
  for j in np.flatnonzero(dry):print(' ',n[j].round(4),'water id',r[y[j,0]%len(t)] if wet[j]else -1,'level',round(float(eyes[j,1]-u[j,0]),4))
  assert not np.any(dry&~wet)
def cracks():
 a=Scene('sw_s6');eyes=samples(a.n)+[0,.35,0]
 t,k,_=group({i:v for i,v in a.phys.items()if i!=10});mesh=np.concatenate((t,t[:,::-1]))
 d=front.fan(np.arange(-180,180,4),[0])
 h,hit=front.rays(mesh,eyes,d)
 i,l=np.where(hit<0)
 perp=np.cross(d[l],[0,1.,0]);each=eyes[i]
 shifts=np.arange(-.5,.51,.01)
 o=each[:,None,:]+perp[:,None,:]*shifts[None,:,None]
 v=np.broadcast_to(d[l,None,:],o.shape)
 left,right=front.segments(mesh,o.reshape(-1,3),v.reshape(-1,3))
 gaps=(right<0).reshape(o.shape[:2])
 spans=[]
 for eye,z,w,opening in zip(each,d[l],perp,gaps):
  assert opening[50]
  lo=hi=50
  while lo>0 and opening[lo-1]:lo-=1
  while hi<100 and opening[hi+1]:hi+=1
  spans.append((hi-lo+1)*.01)
  print('  open segment',eye.round(2),yaw(z),'sample width',round(spans[-1],3))
 print('sw_s6 maximum sampled width',max(spans),'metres. No changes proposed to any physics data.')
def lamps():
 groups=defaultdict(list)
 for r in csv.DictReader(open(here/'lights.tsv'),delimiter='\t'):
  groups[r['scene']].append(r)
 for name in indoor:
  a=Scene(name);e,d,h,r,j,s=a.data()
  sources=groups[name]
  dirs=[m for m in sources if m['type']=='Directional']
  assert len(dirs)==1
  taps=[m for m in sources if m['type']!='Directional']
  print(name,len(taps),'non-directional lights. Global ambient', [float(dirs[0]['ambient_'+c])for c in 'rgb'])
  pts={}
  if name=='sw_s6':
   pts['upper ring']=(r==1)&(j>=323)&(j<=408)
   pts['faded line']=(r==1)&(j>=409)&(j<=505)&(s<.2)
  if name=='sw_s7BF':pts['entry']=(r==4)&np.isin(j,[135,152,277])
  if name=='sw_s2S':pts['upper steps']=(r==0)&(s<.2)
  for key,f in pts.items():
   i,k=np.where(f)
   p=e[i]+h[i,k,None]*d[k]
   maxdot=np.zeros(len(p))
   for src in taps:
    o=np.array([float(src[q])for q in 'xyz'])
    dist=np.linalg.norm(p-o,axis=1)
    maxdot=np.maximum(maxdot,1-dist/float(src['radius']))
   print(' ',key,len(p),'rays, outside all point/spot radii',int((maxdot<=0).sum()))
if __name__=="__main__":
 liquids();cracks();lamps()

