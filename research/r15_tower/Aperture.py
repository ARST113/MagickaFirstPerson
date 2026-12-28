from Geo import *
import subprocess
def model(s):
 m,t,k,ids=load(s)
 if s=='sw_s7BF':
  mk=(k==2)|((k==1)&((ids<156)|(ids>=160)))
  for first,count in [(6,2),(11,36),(51,2),(57,38),(99,36),(136,2),(142,43),(186,30),(217,30),(248,28),(301,30)]:
   mk|=(k==4)&(ids>=first)&(ids<first+count)
  mir=t[mk]*[-1,1,1]+[.489,-.042,0]
  t=np.concatenate((t,mir[:,::-1]));k=np.r_[k,k[mk]]
 return t,k
def cast(t,e,d,both=True):
 w=np.concatenate([t,t[:,::-1]])if both else t
 msg=np.array([len(w),len(e),-1],'<i4').tobytes()+w.astype(float).tobytes()+e.astype(float).tobytes()+d.astype(float).tobytes()
 a=subprocess.run([D/'Front.exe'],cwd=D,input=msg,stdout=subprocess.PIPE,check=True)
 idx=np.frombuffer(a.stdout,dtype=[('d','f4'),('f','i4')])['f']
 return np.where(idx<0,-1,idx%len(t))
def wins(s):
 if s=='sw_s6':return [(np.array([12.30,6.81,-29.85])@rot,np.array([0,0,-1.])@rot)]
 L=[(-4.466,5.085,-.2384-i*5.30102,-1,0)for i in range(4)]+[(-8.901,5.211,-27.655,-1,0),(-6.188,5.150,-34.153,-c,-c),(-6.252,5.137,-21.157,-c,c)]
 return [(np.array([ox+x*sign,y-dy,z]),np.array([nx*sign,0,nz])) for sign,ox,dy in [(1,0,0),(-1,.489,.042)] for x,y,z,nx,nz in L]
def sample(s,r=61):
 for j,(p,n) in enumerate(wins(s)):
  left=np.array([-n[2],0,n[0]])
  off,h=np.meshgrid(np.linspace(-1.65,1.65,r),np.linspace(-2.95,2.95,2*r));off=off.ravel();h=h.ravel()
  for d,l in [(4,0),(2,-2),(4,6),(8,3),(8,-7)]:
   e=p-d*n+l*left; e[1]=1.96 if s!='sw_s6' or d>4 else 6.04
   a=p+off[:,None]*left+h[:,None]*[0,1,0]-e
   yield j,off,h,np.tile(e,(len(h),1)),a
if __name__=='__main__':
 for s in ['sw_s6','sw_s7BF']:
  t,k=model(s);arr=list(sample(s));J,x,y,e,d=zip(*arr)
  seen=cast(t,np.concatenate(e),np.concatenate(d)).reshape(len(e),-1)
  for j in sorted(set(J)):
   open=np.any(seen[np.array(J)==j]<0,0);a,b=x[0][open],y[0][open]
   print(j,len(a),np.round([a.min(),a.max(),b.min(),b.max(),(b+.60*abs(a)).max(),(b+1.65*abs(a)).max()],3))

