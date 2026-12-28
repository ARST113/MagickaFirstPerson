"""Verify the C#-generated copy against the stock XNB and the sampled camera rays."""
from pathlib import Path
import os,json,re,sys
home=Path(__file__).parent.resolve()
os.chdir(home)
import sys
sys.dont_write_bytecode=True
sys.path.insert(0,'../r15_niflheim')
from survey import *
a=Scene('nh_s2')
piv=np.array([9.906,0,-64.583])
theta=np.radians(7)
s,c=np.sin(theta),np.cos(theta)
R=np.array([[c,0,-s],[0,1,0],[s,0,c]])
def local(t):return (t-piv)@R
def world(t):return t@R.T+piv
def spans(ids):
 ids=np.array(sorted(ids));return [(v[0].item(),len(v))for v in np.split(ids,np.flatnonzero(np.diff(ids)>1)+1)if len(v)]
def boundary(i):
 t=local(a.t[i]);e=Counter()
 for tri in t.round(4):
  for j in range(3):e[tuple(sorted([tuple(tri[j-1]),tuple(tri[j])]))]+=1
 edges=np.array([p for p,v in e.items()if v==1])
 mid=edges.mean(1)
 return edges[np.argsort(mid[:,0])]
edges=boundary(0)
lip=edges[(edges[:,:,1].max(1)<-1.17)&(edges[:,:,1].min(1)>-1.24)&(edges[:,:,2].max(1)<31)]
lp=np.r_[lip[:,0,:],lip[-1,1:,:]]
t=local(a.t[0]);uv=a.u[0]
mask=np.zeros(t.shape[:2],bool)
for v in lp:mask|=np.linalg.norm(t-v,axis=2)<.001
ids=np.where(mask.any(1))[0]
home=Path(__file__).parent.resolve()
db=Path('../r15_coast')
vx=np.fromfile(db/'coast0.vertices',dtype='<f4').reshape(-1,20)
ix=np.fromfile(db/'coast0.indices',dtype='<u2').reshape(-1,3)
v1=np.fromfile(db/'coast1.vertices',dtype='<f4').reshape(-1,20)
i1=np.fromfile(db/'coast1.indices',dtype='<u2').reshape(-1,3)
assert np.allclose(vx[ix,:3],a.t[0],atol=1e-4)
sel=np.unique(ix[ids])
upper=sel[vx[sel,1]>-1.]
lower=sel[vx[sel,1]<-1.]
closest=lower[np.argmin(np.linalg.norm(vx[upper,None,:3]-vx[None,lower,:3],axis=2),axis=1)]

from PIL import Image
def verify():
 src=(home/'CastleDungeon.cs').read_text(encoding="utf-8-sig")
 rng=src.split('private Surface[] MarketBank',1)[1].split('int[] ranges = {',1)[1].split('};',1)[0]
 limits=np.array(list(map(int,re.findall('[0-9]+',rng)))).reshape(-1,2)
 used=np.concatenate([np.arange(i,i+n)for i,n in limits])
 assert np.array_equal(used,ids)
 mirror=np.fromfile(home/'folded.vertices',dtype='<f4').reshape(-1,20)
 assert np.array_equal(np.where((vx!=mirror).any(1))[0],upper)
 assert np.array_equal(mirror[lower],vx[lower])
 assert np.allclose(mirror[upper][:,[0,2]],vx[closest][:,[0,2]])
 assert np.allclose(mirror[upper,1],-88.07)
 assert np.all(mirror[upper,11]==1)
 print('native source verified',a.hash)
 print('matches',len(used),'triangles',len(limits),'draw spans in same surface')
 vv=mirror[ix[used]];p=vv[:,:,:3]
 assert (p>=np.array([-64,-89,-59])).all() and (p<=np.array([70,-1,-30])).all()
 # Count boundary loops after welding the duplicate on the UV seam.
 e=Counter()
 for tri in p:
  for i in range(3):e[tuple(sorted([tuple(tri[i-1]),tuple(tri[i])]))]+=1
 assert max(e.values())==2
 boundaryNew=np.array([v for v,n in e.items()if n==1])
 assert len(boundaryNew)==66
 boundaryNew=boundaryNew[boundaryNew[:,:,1].min(1)>-2]
 assert len(boundaryNew)==len(lip)==32
 errors=[]
 for edge in lip:
  delta=np.abs(local(boundaryNew)-edge[None,:,:])
  errors.append(delta.max((1,2)).min())
 assert max(errors)<.0001
 print('seams',len(errors),'max position rounding error',max(errors),'unchanged upper vertices',len(lower))
 print('new limits',box(p),'native bridge limits',box(a.t[95]),'min nav Y',a.n[:,:,1].min())
 assert p[:,:,1].max()<a.n[:,:,1].min()-1.45
 bridge=local(a.t[95])
 closestBank=local(p)
 dock=closestBank[(closestBank[:,:,0].min(1)<=bridge[:,:,0].max())&(closestBank[:,:,0].max(1)>=bridge[:,:,0].min())]
 gap=bridge[:,:,1].min()-dock[:,:,1].max()
 print('minimum vertical separation from native bridge by AABB',gap)
 assert gap>.01
 for name,n in [('stone00_0',6),('cliff03_0',12)]:
  pts=vv[:,:,n:n+2];u=pts[:,1]-pts[:,0];v=pts[:,2]-pts[:,0]
  det=u[:,0]*v[:,1]-u[:,1]*v[:,0]
  area=np.linalg.norm(np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0]),axis=1)
  assert (det<0).all() and (area>10).all()
  print(name,'UV triangle ratio min/max',np.min(abs(det/area)),np.max(abs(det/area)),'no folds')
 print('other bank high-relief depth',np.percentile(v1[v1[:,1]<-86,1],[0,50,100]))
 # Independently test across all 32 turns of the bank, including the
 # western side not visible in the two primary reference frames.
 starts=[];dirs=[]
 for segment in world(lip):
  a0,b0=segment
  tangent=b0-a0
  dv=np.cross(tangent,[0.,1.,0.]);dv/=np.linalg.norm(dv)
  for u in np.linspace(.001,.999,9):
   at=a0+(b0-a0)*u
   for y in [-1.24,-1.30,-4,-12,-30,-70,-88.06]:
    at[1]=y
    for sign in (-1,1):
     starts.append(at+sign*.2*dv);dirs.append(-sign*dv)
 hits,face=front.segments(np.r_[p,p[:,::-1]],starts,dirs)
 assert (face>=0).all() and (abs(hits-.2)<.0002).all()
 print('lateral closure',len(hits),'of',len(starts),'rays')
 return p
def camera(key,step):
 root=home.parent/'r13_run/live-28028'
 state=key.split('p')[0]
 cam=json.loads((root/(state+'-state.json')).read_text(encoding='utf-8-sig'))['camera']
 e=np.array([cam['position'][axis]for axis in 'xyz'])
 f=np.array([cam['direction'][axis]for axis in 'xyz']);f/=np.linalg.norm(f)
 if key=='cityQ16p2':f=front.fan([-93],[-9])[0]
 if key=='cityQ16p3':f=front.fan([64],[-9])[0]
 right=np.cross(f,[0,1,0]);right/=np.linalg.norm(right);up=np.cross(right,f)
 y,x=np.mgrid[0:450:step,0:800:step]
 d=f+np.tan(cam['fov']/2)*(((x.ravel()[:,None]+step*.5-400)*right+(225-y.ravel()[:,None]-step*.5)*up)/225)
 orig=e+.15*d
 d/=np.linalg.norm(d,axis=1)[:,None]
 img=np.asarray(Image.open(root/(key+'.png')).convert('RGB'))
 return orig,d,img[::step,::step],(np.degrees(np.arctan2(f[0],f[2])),np.degrees(np.arcsin(f[1])))
def raytest(p,step=2):
 keys=['cityQ15','cityQ16p2','cityQ16p3','cityQ18']
 views=[camera(k,step)for k in keys]
 t,roots,jj=a.mesh()
 o=np.concatenate([v[0]for v in views]);d=np.concatenate([v[1]for v in views])
 import hashlib
 key=hashlib.sha256(o.tobytes()+d.tobytes()+t.tobytes()).hexdigest()[:10]
 cache=home/('static-'+key+'.npz')
 if not cache.exists():
  h,hit=front.segments(t,o,d)
  np.savez_compressed(cache,h=h,hit=hit)
 else:
  stored=np.load(cache)
  h,hit=stored['h'],stored['hit']
 wall,vis=front.segments(np.r_[p,p[:,::-1]],o,d)
 print('native deferred rays',len(h),'per camera',len(h)//len(keys))
 for i,(name,view)in enumerate(zip(keys,views)):
  orig,ds,img,angles=view
  H,W=img.shape[:2]
  sl=slice(i*H*W,(i+1)*H*W)
  dist=h[sl].reshape(H,W);w=wall[sl].reshape(H,W)
  ix=hit[sl].reshape(H,W)
  k=np.where(ix<0,-1,roots[ix])
  draw=(w+.0002<dist)
  add=draw&(k<0)
  existing=draw&(k>=0)
  assert not np.any(draw&(k==95))
  changed=Counter(k[existing].tolist())
  # The wall lies entirely below the original floor. Existing walkable faces must stay.
  if existing.any():
   pt=(orig+ds*dist.reshape(-1,1))[existing.ravel()]
   assert pt[:,1].max() < -1.17
  xy=np.argwhere(add)[:,::-1]*step
  print(name,'yaw pitch',np.round(angles,1),'new pixels in formerly exposed background',add.sum(),'/',W*H,'bounds x y',xy.min(0),xy.max(0),'previous far hits',changed)
  assert add.sum()>100
  positions=np.where(add)
  print('  depth',np.round(np.percentile(w[add],[0,50,100]),2),'mean previous RGB',img[add].mean(0))
  y={'cityQ15':183,'cityQ16p2':216,'cityQ16p3':226,'cityQ18':223}[name]//step
  row=spans(np.where(draw[y])[0])
  print('  sample at y',y*step,[(xx*step,(xx+n)*step-1)for xx,n in row])
  # Test that the open gulf between banks remains visible.
  assert ((k[y]<0)&~draw[y]).sum()*step>35
  x0=0 if name=='cityQ16p2'else W//2
  x1=W//2 if name=='cityQ16p2'else W
  assert draw[y,x0:x1].sum()*step>25
  # The added portion must start right under the original strip, with
  # no intervening sky pixels. Count only columns looking at the native edge.
  checks=0;bad=0
  for x in range(W):
   top=np.flatnonzero(draw[:,x])
   if not len(top) or top[0]==0:continue
   j=top[0]-1;up=k[:j+1,x]
   if 0 not in up:continue
   iy=np.flatnonzero(up==0)[-1]
   if j-iy>12:continue
   checks+=1
   if (k[iy:j+1,x]<0).any():bad+=1
  print('  vertical joins',checks,'uncovered',bad)
  assert checks>8 and bad==0
if __name__=="__main__":
 p=verify()
 raytest(p,int(sys.argv[1])if len(sys.argv)>1 else 2)
