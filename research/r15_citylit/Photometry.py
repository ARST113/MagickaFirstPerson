from pathlib import Path
import math,sys,json
import numpy as np
from PIL import Image
D=Path(__file__).parent.resolve()
R=D.parent
sys.path.insert(0,str(R/'r15_late'))
import scan
s=scan.Scene('nh_s2')
u=s.u[9];t=s.t[9];mask=(u[:,:,4:7]==0).all((1,2))
assert mask.sum()==64
for pid,prefix,frames in [('28028','Q',[5,11]),('29476','V',[5,6,11,12])]:
 for n in frames:
  p=R/f'r13_run/live-{pid}/city{prefix}{n}.png'
  c=json.loads(p.with_name(p.stem+'-state.json').read_text('utf-8-sig'))['camera']
  img=np.asarray(Image.open(p))[:,:,:3]
  h,w,_=img.shape
  eye=np.array(list(c['position'].values()))
  look=np.array(list(c['direction'].values()))
  r=np.cross(look,[0,1,0]);r/=np.linalg.norm(r)
  a=np.cross(r,look)
  f=h/2/math.tan(c['fov']/2)
  flags=np.where(mask)[0];b=t[flags]
  normals=np.cross(b[:,1]-b[:,0],b[:,2]-b[:,0]);dist=((b[:,0]-eye)*normals).sum(-1)/(normals@look)
  valid=(dist>0)&(dist<10)
  inside=(scan.project(b[valid],eye+dist[valid,None]*look).min(1)>-1e-4)
  ix=flags[valid][inside]
  assert len(ix)==1
  tri=t[ix[0]]
  near=flags[(np.linalg.norm(b.mean(1)-tri.mean(0),axis=-1)<1.25)]
  assert len(near)==2
  y,x=np.mgrid[:h,:w]
  rays=look+(x[...,None]-w*.5+.5)/f*r+(h*.5-y[...,None]-.5)/f*a
  pixels=[];heights=[]
  for j in near:
   tri=t[j];nx=np.cross(tri[1]-tri[0],tri[2]-tri[0])
   dy=(tri[0]-eye)@nx/(rays@nx)
   hit=eye+dy[...,None]*rays
   bary=scan.project(np.broadcast_to(tri,(h*w,3,3)),hit.reshape(-1,3))
   keep=(bary.min(1).reshape(h,w)>.055)&(y<.71*h)&(x<.62*w)&(((x-w*.5)**2+(y-h*.5)**2)>180)
   # Exclude additive ice in Q11 and V5. Compare stone pixels, not the HUD.
   keep&=(img[:,:,2].astype(float)<img[:,:,0].astype(float)+3)&(img.max(2)<32)
   pixels.extend(img[keep]);heights.extend(hit[:,:,1][keep])
  rgb=np.array(pixels);ht=np.array(heights)
  gain=(.94-.080*ht)/(.24-.038*ht)
  assert len(rgb)>2000
  luma=rgb@[.2126,.7152,.0722]
  print(p.stem,'triangles',near,'samples',len(ht),'median RGB',np.median(rgb,axis=0),'Y p10,50,90',np.round(np.percentile(luma,[10,50,90]),2),'median RGB multiplier vs V',round(np.median(gain),2))
  if prefix=='Q':assert np.median(luma)<1
  else:assert 3<np.median(luma)<10

