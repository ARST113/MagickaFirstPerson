from Coverage import *
import Coverage
Coverage.img=faces()
def nav(s):
 t,k=model(s);n=np.loadtxt(R/'r13_map'/(s.lower()+'-nav.tsv'),skiprows=1)[:,1:].reshape(-1,3,3)@rot
 centre=n.mean(1)+[0,1.58,0]
 print(s,'nav centroids',len(centre),'range',bounds(centre))
 origin=[];rays=[];test=[]
 for i,(p,out) in enumerate(wins(s)):
  tangent=np.array([-out[2],0,out[0]])
  good=(p-centre)@out>1.
  dist=np.linalg.norm(p-centre,axis=1)
  pts=centre[np.where(good)[0][np.argsort(dist[good])[:10]]]
  for e in pts:
   for x in [-1.4,-1.24,-.78,-.44,0,.40,.73,1.24,1.40]:
    for y in [-2.84,-2.62,-2.2,-1,.3,1.,1.62,2.0,2.2,2.7]:
     origin.append(e);rays.append(p-e+tangent*x+[0,y,0]);test.append([i,x,y])
 a,d=np.array(origin),np.array(rays);addr=np.array(test)
 keep=mask(s,a,d)
 idx=cast(t,a,d,False)
 for i in range(len(wins(s))):
  nearest=(addr[:,0]==i)&keep
  through=np.sum(nearest&(idx<0))
  assert through>0
  print('  window',i,'open',through,'foreground',np.sum(nearest&(idx>=0)))
 print('outside own aperture and exposed in another mask',np.sum(keep&(idx<0)&((np.abs(addr[:,1])>1.16)|(np.abs(addr[:,2])>2.55))))
 assert not np.any(keep&(idx<0)&((np.abs(addr[:,1])>1.16)|(np.abs(addr[:,2])>2.55)))
for scene in ['sw_s6','sw_s7BF']:nav(scene)
real(25)

