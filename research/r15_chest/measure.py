from verify import *
from PIL import Image
def relevant(a,o):
 roots=[0,3,9,14,64,65,67] 
 tris=np.concatenate([a.t[r] for r in roots])
 ids=np.concatenate([np.full(len(a.t[r]),r)for r in roots])
 q=tris[:,0]
 dot=(np.cross(tris[:,1]-q,tris[:,2]-q)*(q-o)).sum(1)
 return tris[dot>0],ids[dot>0]
def grid(a,name,m,step=2,reuse=True):
 o,d,_,_,_=view(name,step)
 t,ids=relevant(a,o)
 path=here/(name+'-stone-'+str(step)+'.npz')
 if reuse and path.exists():
  data=np.load(path)
  h=data['d'];k=data['k']
 else:
  h,i=rays(t,o[None,:],d.reshape(-1,3))
  h=h.reshape(d.shape[:2]);i=i.reshape(h.shape)
  k=np.where(i<0,-1,ids[i])
  np.savez_compressed(path,d=h,k=k)
 u,j=rays(m,o[None,:],d.reshape(-1,3))
 u=u.reshape(h.shape);j=j.reshape(h.shape)
 j=np.where(u<h,j,-1)
 f=np.minimum(h,u)
 rgb=np.asarray(Image.open(shots/(name+'.png')))[::step,::step,:3]
 return o,d,h,k,f,j,rgb
def evaluate(a,name,m):
 o,d,h,k,f,j,rgb=grid(a,name,m)
 x,y=np.meshgrid(np.arange(0,800,2),np.arange(0,450,2))
 if name=='alderStaff15a':
  print(name,'new',np.sum(j>=0))
  return
 gaps=(h>100)&(d[:,:,1]<0)
 if name=='chestGap15d':gaps&=x>198
 bad=gaps&(f>100)
 loc=np.copy(rgb)
 void=np.all(np.abs(rgb.astype(float)-[36,56,63])<2,axis=2)
 z=o+d*np.minimum(h,f)[:,:,None]
 print(name,'total',gaps.sum(),'after',bad.sum(),'rgb',void.sum(),'still',np.sum(void&(f>100)),'wall occluded',np.sum((j>=0)&(k==64)&(f<h-.02)),'closer',np.sum((j>=0)&(f<1.5)))
 if bad.any():
  yy,xx=np.where(bad)
  print('  xy',np.min(xx)*2,np.max(xx)*2,np.min(yy)*2,np.max(yy)*2)
  mask=(9.4-o[1])/d[:,:,1]
  pos=o+mask[:,:,None]*d
  print('  at ground',box(pos[bad]),pos[bad][::max(1,bad.sum()//5)].round(2).tolist())
 if void.any():
  m=np.argmax(np.bincount(j[void]+1))-1
  print('  sky',np.unique(k[void],return_counts=True),'new max',m)
if __name__=="__main__":
 for soil in (True,):
  a=yard(soil=soil);m=a.mesh()
  for name in names:evaluate(a,name,m)

