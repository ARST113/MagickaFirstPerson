from portaldata import *
import color,front
from PIL import Image
def layout(a):
 m=matrix_file('matrices.txt')[a.name]
 old=matrix_mesh(a.name,m,'Base.cs')
 t,r,idx=static_view(a)
 return np.vstack([t,old]),np.r_[r,np.full(len(old),-9)],np.r_[idx,np.arange(len(old))]
def prep(a,group,step=3):
 t,r,idx=layout(a)
 for mode in ('front','both'):
  if all((here/(n+mode+'.npz')).exists()for n in group):continue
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
 black=rgb.max(2)<5
 print(n,mode,'black',int(black.sum()),'miss',np.sum(r==-1),'maxd',float(np.max(h)))
 for k in set(r[black]):
  q=(r==k)&black
  if q.sum()<40:continue
  print('  ',k,int(q.sum()),np.percentile(h[q],[5,50,95]).round(2),sortedRanges(idx[q])[:10],box(o+d[q]*h[q,None]))
if __name__=='__main__':
 for name,group in [('mi_s2',['drift15E32']),('mi_s3',names)]:
  a=Room(name)
  prep(a,group)
  for n in group:
   if n in names and n not in [names[0],names[4],names[5],names[7],names[-1]]:continue
   inspectShot(n)
   inspectShot(n,'both')

