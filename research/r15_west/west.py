from portaldata import *
import color,front,views
from PIL import Image
views.shots=shots=here.parent/"r13_run/live-15636"
def group():
 # Freeze to R15h captures. Later sessions may contain different geometry.
 return sorted('shaftMainH'+str(i) for i in range(1,31))
def verts(name,k):return np.fromfile(here/(name+str(k)+'.bin'),dtype='<f4').reshape(-1,15)
def faces(k):return np.fromfile(here/("index"+str(k)+'.bin'),dtype='<u2').reshape(-1,3)
def layout(a):
 m=matrix_file('matrices.txt')[a.name]
 old=matrix_mesh(a.name,m,'Base.cs')
 t,r,idx=static_view(a)
 return np.vstack([t,old]),np.r_[r,np.full(len(old),-9)],np.r_[idx,np.arange(len(old))]
def prep(a,group,step=3,modes=('front',)):
 t,r,idx=layout(a)
 for mode in modes:
  group=[n for n in group if not (here/(n+mode+'.npz')).exists()]
  if not group:continue
  os=[];ds=[]
  for n in group:
   p,d=frame(n,step)
   ds.append(d.reshape(-1,3));os.append(np.repeat(p[None,:],len(ds[-1]),axis=0))
  if mode=='front':
   pick=r==-9
   q=np.concatenate([t,t[pick,::-1]])
   z=np.r_[r,r[pick]];ids=np.r_[idx,idx[pick]]
   h,j=front.segments(q,np.vstack(os),np.vstack(ds))
  else:
   h,j=segments(t,np.vstack(os),np.vstack(ds));z=r;ids=idx
  for i,n in enumerate(group):
   k=j.reshape(len(group),*d.shape[:2])[i]
   np.savez_compressed(here/(n+mode+'.npz'),h=h.reshape(len(group),*d.shape[:2])[i],r=np.where(k<0,-1,z[k]),idx=np.where(k<0,-1,ids[k]))
def samples(n,mode='front',step=3):
 o,d=frame(n,step)
 rgb=np.asarray(Image.open(shots/(n+'.png'))).astype(int)[::step,::step,:3]
 data=np.load(here/(n+mode+'.npz'))
 return o,d,data['h'],data['r'],data['idx'],rgb
def inspectShot(n,mode='front'):
 o,d,h,r,idx,rgb=samples(n,mode)
 black=rgb.max(2)<7
 print(n,mode,'black',int(black.sum()),'miss',np.sum(r==-1),'maxd',float(np.max(h)))
 for k in set(r[black]):
  q=(r==k)&black
  if q.sum()<40:continue
  print('  ',k,int(q.sum()),np.percentile(h[q],[5,50,95]).round(2),sortedRanges(idx[q])[:10],box(o+d[q]*h[q,None]))
if __name__=='__main__':
 names=group()
 fresh=[s for s in names if not(here/(s+'front.npz')).exists()]
 print('frames',fresh)
 if fresh:
  prep(Room("mi_s3"),fresh)
  for n in fresh:inspectShot(n)

