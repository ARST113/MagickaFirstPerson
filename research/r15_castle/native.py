"""Read the existing sw_s5 XNB export and the C# test output only."""
from pathlib import Path
import math, json, os, sys
sys.dont_write_bytecode=True
base=Path(__file__).parent.resolve()
os.chdir(base)
from make import model as target,digest
import sys
sys.path.insert(0,"../r15_ch9")
from scan import *
a=Scene('sw_s5')
t,n,p=a.t,a.n,a.p
np.set_printoptions(precision=3,suppress=True,linewidth=150)
def hits(t,x=(19,28),y=(0,12),z=(-120,-90)):
 u=t.min(1);v=t.max(1);return np.flatnonzero(((u<=np.array([x[1],y[1],z[1]]))&(v>=np.array([x[0],y[0],z[0]]))).all(1))
def rows(k,x=None,y=None,z=None,ids=None):
 if ids is None:ids=hits(t[k],x or (19,28),y or (0,12),z or (-120,-90))
 for i in ids:
  tri=t[k][i]; col=a.u[k][i,:,4:8]; print(f'{k}#{i}',*tri,'c',col[:,0],col[:,3])
slide=np.fromfile('door.xyz',dtype='<f4').reshape(-1,151,3,3).astype(float)
lid=np.r_[t[71][[16,22,38,18,20,30]],t[79][16:28:2]]
def contour(k):
 x=t[k]
 v=x[np.isclose(x[:,:,2],-91.438,atol=.0002)]
 return np.unique(v,axis=0)
def clipped(tri,cut=-91.42):
 p=tri.reshape(-1,3)
 q=np.roll(tri,-1,axis=-2).reshape(-1,3)
 m=(p[:,2]<cut)!=(q[:,2]<cut)
 w=(cut-p[m,2])/(q[m,2]-p[m,2])
 return np.r_[p[p[:,2]<cut],p[m]+(q[m]-p[m])*w[:,None]]
def room(kx,ky):
 contour1=contour(71)
 contour2=contour(79)
 hull=np.r_[contour1[:1,:2],contour2[:,:2],contour1[4:5,:2]]
 return (hull-[23.77,2.4])*[kx,ky]+[23.77,2.4]
def distances(hull,pts):
 v=hull[1:]-hull[:-1]
 v=v[:,::-1]*[1,-1]
 v/=np.linalg.norm(v,axis=1)[:,None]
 return np.sum((pts[:,None,:2]-hull[None,:-1])*v,axis=2)

assert (base.parent/'r15_ch9/Front.exe').exists() and digest==a.hash
rowsM=np.loadtxt('matrices.txt')
def placed(row):
 k,i,m=map(int,row[:3])
 b=t[k][i:i+m]@row[3:12].reshape(3,3)+row[12:15]
 assert (b>=row[15:18]).all() and (b<=row[18:21]).all()
 return b
blocks=[placed(row)for row in rowsM]
extra=np.concatenate(blocks)
assert len(extra)==148 and len(blocks)==26
def scene():
 parts=[]
 for k,v in a.dt.items():
  ids=hits(v,(8,39),(-4,30),(-130,-83))
  if len(ids):parts.append(v[ids])
 return np.concatenate(parts)
live=base.parent/'r13_run/live-34864'
def cam(num):
 state=json.loads((live/f'villageO{num}-state.json').read_text('utf-8-sig'))
 c=state['camera']
 assert c['render_active'] and state['scene']['scene_name']=='sw_s5' and abs(np.degrees(c['fov'])-78)<.01
 return np.array([c['position'][axis]for axis in 'xyz']),*np.degrees([c['yaw'],c['pitch']])
def poses():
 for i in [21,22,23,24,25,26]:
  o,yaw,pitch=cam(i)
  if i==25:
   yield '25p0',o,-166,-17
   yield '25p1',o,173,-17
   yield '25p2',o,yaw,pitch
  else:yield str(i),o,yaw,pitch
def screen(yaw,pitch,w=160,h=90):
    y,x=np.meshgrid(1-(np.arange(h)+.5)*2/h,(np.arange(w)+.5)*2/w-1,indexing='ij')
    d=front.fan([yaw],[pitch])[0];s=np.cross(d,[0,1,0]);s/=np.linalg.norm(s);up=np.cross(s,d)
    return (d+(s*x[...,None]*(w/h)+up*y[...,None])*np.tan(np.radians(39))).reshape(-1,3)
