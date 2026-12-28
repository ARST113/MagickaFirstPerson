from pathlib import Path
import numpy as np
from PIL import Image
import sys,json,os
sys.dont_write_bytecode=True
base=Path(__file__).parent.resolve()
sys.path.insert(0,str(base.parent/'r15_niflheim'))
from survey import *
def exposure(A,cam):
 e=np.array([cam['position'][axis] for axis in 'xyz'])
 f=np.array([cam['direction'][axis]for axis in 'xyz'])
 f/=np.linalg.norm(f)
 right=np.cross(f,[0,1,0]);right/=np.linalg.norm(right)
 up=np.cross(right,f)
 y,x=np.mgrid[2:450:5,2:800:5]
 x=x.ravel();y=y.ravel()
 ds=f+np.tan(cam['fov']/2)*(((x[:,None]-399.5)*right+(224.5-y[:,None])*up)/225)
 ds/=np.linalg.norm(ds,axis=1)[:,None]
 return e,ds,A[y,x].astype(float),x,y
def run():
 a=Scene('nh_s1')
 t,r,idx=a.mesh();data=base.parent/'r13_run/live-28028'
 cfg=[]
 for i in [10,13,14,19]:
  stem='niflQ'+str(i)
  im=np.asarray(Image.open(data/(stem+'.png')).convert('RGB'))
  cam=json.loads((data/(stem+'-state.json')).read_text(encoding='utf-8-sig'))['camera']
  cfg.append((stem,*exposure(im,cam)))
 ds=np.concatenate([q[2]for q in cfg]);eyes=np.concatenate([np.repeat(q[1][None,:],len(q[2]),axis=0)for q in cfg])
 h,j=front.segments(t,eyes,ds)
 forward=np.array([.6087598,.755686939,.245578647])
 fill=np.array([.085,.112,.175]);gain=np.array([.15,.184,.23])
 # RenderManager starts DrawLights with One / InverseSourceColor.
 # Approximate native composite by C = L + F*(1-L), before postprocessing.
 print('Moon vector to source',forward,'existing fill',fill,'optional diffuse',gain,'matched fill',fill+forward[1]*gain*(1-fill))
 n=np.cross(t[:,2]-t[:,0],t[:,1]-t[:,0])
 n/=np.maximum(np.linalg.norm(n,axis=1)[:,None],1e-10)
 for m,(label,e,d,p,x,y) in enumerate(cfg):
  cut=slice(len(p)*m,len(p)*(m+1));hh=h[cut];jj=j[cut]
  nn=n[jj]
  incident=np.maximum(nn@forward,0.)
  fixed=(fill+gain*forward[1]*(1-fill))/fill
  axis=d.mean(0);axis[1]=0;axis/=np.linalg.norm(axis)
  localDistance=np.linalg.norm(d*hh[:,None]-axis*.65,axis=1)
  lum=p@[.2126,.7152,.0722]
  uniform=(p*fixed)@[.2126,.7152,.0722]
  diffuse=(p*(fill+incident[:,None]*gain*(1-fill))/fill)@[.2126,.7152,.0722]
  print(label,'camera',np.round(e,2),'normal/front',float((np.sum(d[jj>=0]*nn[jj>=0],axis=1)<=0).mean()))
  ok=(jj>=0)&(x>305)&(x<522)&(y<330)&(p.max(1)<50)&(abs(x-400)+abs(y-225)>20)&(lum>2)
  for tag,mask in [('floor',nn[:,1]>.8),('wall',abs(nn[:,1])<.52),('near',hh<5),('far',hh>35)]:
   pick=ok&mask
   if pick.sum()<10:continue
   print(' ',tag,'n',pick.sum(),'fraction light',np.percentile(incident[pick],[10,50,90]),'median luma measured / even / directional',np.round([np.median(w[pick])for w in (lum,uniform,diffuse)],1),'outside local r=8m',round((localDistance[pick]>8).mean()*100,1),'%')
if __name__=='__main__':run()
