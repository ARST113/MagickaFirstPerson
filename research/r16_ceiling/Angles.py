from pathlib import Path
import numpy as np
from PIL import Image
import json
D=Path(__file__).parent.resolve()
R=D.parent
live=R/'r13_run/live-23068'
c=json.loads((live/'ruinB1-state.json').read_text('utf-8-sig'))['camera']
eye=np.array(list(c['position'].values()))
rot=np.deg2rad(10)
mat=np.array([[np.cos(rot),0,-np.sin(rot)],[0,1,0],[np.sin(rot),0,np.cos(rot)]])
eye=eye@mat
print('eye',eye)
def direction(angle,pitch):
 a,p=np.deg2rad([angle,pitch])
 return np.array([np.sin(a)*np.cos(p),np.sin(p),np.cos(a)*np.cos(p)])
def rays(yaw,pitch,Y,X):
 f=225/np.tan(c['fov']/2)
 n=direction(yaw,pitch);r=direction(yaw-90,0);up=np.cross(r,n)
 return (n+(X.reshape(-1,1)-400+.5)/f*r+(225-Y.reshape(-1,1)-.5)/f*up)@mat
for shot,yaw,pitch in [('ruinB1',170,-4),('ruinB2p0',170,38),('ruinB2p1',90,38),('ruinB2p2',0,38),('ruinB2p3',-90,38)]:
 pix=np.asarray(Image.open(live/(shot+'.png')))[:,:,:3]
 Y,X=np.mgrid[:450:3,:800:3]
 rgb=pix[Y,X].astype(float)
 if shot=='ruinB2p2':
  mask=(Y>80)&(Y<260)&(X>120)&(X<650)&(rgb[:,:,0]<110)&(rgb[:,:,2]>20)
 else:
  mask=(Y<180)&(rgb[:,:,2]>100)&(rgb[:,:,0]>55)&(rgb[:,:,2]-rgb[:,:,0]>23)
 Y,X=Y[mask],X[mask];rgb=rgb[mask].mean(1)
 def score(yaw,pitch):
  d=rays(yaw,pitch,Y,X)
  if shot=='ruinB2p2':
   t=(22.26-eye[2])/d[:,2];p=eye+d*t[:,None]
   u=(p[:,0]-10.42)/((63.56-10.42)/6);v=(p[:,1]+4.55)/((38.39+4.55)/2)
  else:
   t=(38.19-eye[1])/d[:,1];p=eye+d*t[:,None]
   u=(p[:,0]-.76)/((53.94-.76)/4);v=(p[:,2]+72.07)/((22.38+72.07)/7)
  sign=(np.floor(u)+np.floor(v))%2
  val=np.mean((rgb-np.mean(rgb))*(sign-.5))
  return round(val,2)
 allscores=[(abs(score(y,p)),y,p)for y in range(yaw-11,yaw+12) for p in range(pitch-12,pitch+13)]
 print(shot,score(yaw,pitch),sorted(allscores,reverse=True)[:5])
