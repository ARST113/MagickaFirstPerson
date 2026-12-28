from ray import *
from functools import lru_cache
@lru_cache(maxsize=12)
def load(name):
 return model(name)
def sortedRanges(ids,max_gap=0):
 ids=np.array(sorted(set(ids)))
 return [(int(a[0]),int(a[-1]+1))for a in np.split(ids,np.flatnonzero(np.diff(ids)>max_gap+1)+1)if len(a)]
def scan(name,root,y,z,at,sgn=-1,yaw=0,dz=.19,dy=.20,dump=False):
 t=load(name)[0][root]@basis(yaw)
 yp,zp=np.meshgrid(np.linspace(y[0],y[1],int((y[1]-y[0])/dy)+1),np.linspace(z[0],z[1],int((z[1]-z[0])/dz)+1))
 xx=np.full(yp.size,at)
 o=np.c_[xx,yp.ravel(),zp.ravel()]
 h,j=rays(t,o,np.array([[sgn,0,0]]))
 ids=np.unique(j[j>=0])
 print(name,root,'geometry',round(100*(j>=0).mean(),1),'% faces',len(ids))
 P=t[ids].reshape(-1,3)
 a,b,c=np.linalg.lstsq(np.c_[P[:,1:],np.ones(len(P))],P[:,0],rcond=None)[0]
 rel=t[:,:,0]-t[:,:,1]*a-t[:,:,2]*b-c
 print('x = %.3f y + %.3f z + %.3f'%(a,b,c),'range',rel[ids].min().round(1),rel[ids].max().round(1),'bounds',box(P))
 runs=[]
 for i,k in sortedRanges(ids):
  if runs:
   last=runs[-1][1]
   if i-last<8 and abs(rel[last:i]).max()<max(abs(rel[ids]).max(),2.75) and t[last:i,:,1].max()<25 and t[last:i,:,1].min()>-3:
    runs[-1][1]=k
    continue
  runs.append([i,k])
 print(len(runs),'runs',runs)
 if dump:
  for i,k in runs:
   print(i,k,box(t[i:k]),rel[i:k].min().round(1),rel[i:k].max().round(1))
 return runs

