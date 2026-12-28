from collar import *
import color,front,views
from PIL import Image
views.shots=shots=here.parent/"r13_run/live-16856"
names=['minesR'+str(i)for i in range(8,15)]
def bins(name,dt='<f4',w=20):return np.fromfile(here/(name+'.bin'),dtype=dt).reshape(-1,w)
ix=bins('index','<u2',3)
v5=bins('vertex')
def layoutLip():
 a,t,c,split=layout()
 b,r,i=static_view(a)
 keep=~((r==5)&np.isin(i,cap))
 rim=bins('ring')[ix[966:1008],:3].astype(float)
 ids=np.r_[r[keep],np.repeat([-2,-3,-4,-5],[42,12,7,42])]
 faces=np.r_[i[keep],966:1008,966:978,cap,966:1008]
 return np.concatenate([t,rim]),ids,faces
def prep(a,group,step=2):
 t,r,idx=layoutLip()
 for mode in ('front','both'):
  if all((here/(n+mode+'.npz')).exists()for n in group):continue
  os=[];ds=[]
  for n in group:
   p,d=frame(n,step)
   ds.append(d.reshape(-1,3));os.append(np.repeat(p[None,:],len(ds[-1]),axis=0))
  if mode=='front':
   pick=r<0
   q=np.concatenate([t,t[pick,::-1]])
   z=np.r_[r,r[pick]];ids=np.r_[idx,idx[pick]]
   h,j=front.segments(q,np.vstack(os),np.vstack(ds))
  else:
   h,j=segments(t,np.vstack(os),np.vstack(ds));z=r;ids=idx
  for i,n in enumerate(group):
   k=j.reshape(len(group),*d.shape[:2])[i]
   np.savez_compressed(here/(n+mode+'.npz'),h=h.reshape(len(group),*d.shape[:2])[i],r=np.where(k<0,-1,z[k]),idx=np.where(k<0,-1,ids[k]))
def samples(n,mode='front',step=2):
 o,d=frame(n,step)
 rgb=np.asarray(Image.open(shots/(n+'.png'))).astype(int)[::step,::step,:3]
 data=np.load(here/(n+mode+'.npz'))
 return o,d,data['h'],data['r'],data['idx'],rgb
def inspectShot(n,mode='front'):
 o,d,h,r,idx,rgb=samples(n,mode)
 black=rgb.max(2)<22
 print(n,mode,'black',int(black.sum()),'miss',np.sum(r==-1),'maxd',float(np.max(h)))
 for k in set(r[black]):
  q=(r==k)&black
  if q.sum()<40:continue
  print('  ',k,int(q.sum()),np.percentile(h[q],[5,50,95]).round(2),sortedRanges(idx[q])[:10],box(o+d[q]*h[q,None]))
if __name__=="__main__":
 if not (here/'Color.exe').exists():color.compile()
 prep(None,names)
 for n in names:inspectShot(n)

