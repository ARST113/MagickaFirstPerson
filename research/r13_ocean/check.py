"""Check the supplied ocean model, camera registration and non-overlap offline."""
import hashlib
import math,numpy as np, json,csv
from pathlib import Path
from PIL import Image
here=Path(__file__).parent.resolve()
vis=here.parent/'r13_run/live-30396'
d=np.fromfile(here/'w.dat',dtype='f4',count=23303*15).reshape(-1,15).astype(float)
f=np.fromfile(here/'w.dat',dtype='u2',offset=d.size*4).reshape(-1,3)
xy=d[:,[0,2]]
A=np.c_[xy,np.ones(len(xy))]
uv=np.linalg.lstsq(A,d[:,6:8],rcond=None)[0]
az=math.radians(30)
ax=np.array([[math.cos(az),-math.sin(az)],[math.sin(az),math.cos(az)]])
edges=np.sort(np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]),axis=1)
e,c=np.unique(edges,axis=0,return_counts=True)
ed=e[c==1]
pts=xy[ed]
def xyz(o):
 return np.array([o[a]for a in 'xyz'])
cam=json.loads((vis/'coastSeaI4-state.json').read_text(encoding="utf-8-sig"))["camera"]
forward=xyz(cam['direction'])
right=np.cross(forward,[0,1,0])
right/=np.linalg.norm(right)
up=np.cross(right,forward)
focal=225/math.tan(cam['fov']/2)
eye=xyz(cam['position'])
def screenpts(xyz):
 e=xyz-eye
 norm=e@forward
 return np.stack([399.5+(e@right)*focal/norm,224.5-(e@up)*focal/norm],axis=-1),norm
p,n=screenpts(d[:,:3]); img=np.array(Image.open(vis/'coastSeaI4.png').convert('RGB'))

def digest(path):
 return hashlib.sha256(path.read_bytes()).hexdigest().upper()
sky=(here/'SkyBackground.cs').read_text(encoding="utf-8-sig")
assert digest(here.parents[2]/'Content/Levels/Highlands/hl_s1.xnb') in sky
assert digest(here.parents[2]/'Content/Levels/Textures/Liquids/WaterNormals_0.xnb')=='E6D440DD7D00B50E31DE95D1A570A4ECA4AAFDDEDD99B3FBC87C944E121917F4'
assert 'ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;' in sky
assert 'WaterTime.GetValue(ocean)' in sky and 'WaterNormals' in sky
assert 'if (ocean != null) graphics.Textures[1] = previousWave;' in sky
assert 'scene.Name, "hl_s1"' in sky and 'scene.LevelModel.Waters' in sky
assert 'water.Parent != null' in sky and 'liquid.WaterNormalMap' in sky
assert len(d)==23303 and len(f)==45904 and len(ed)==700
assert np.max(abs(d[:,1]+20.16378))<.00001
fit=np.array([[.063988,-.035296],[.035128,.064243],[1.524169,12.302573]])
err=np.std(A@fit-d[:,6:8],axis=0)
print('UV RMS',err.round(5),'height',d[:,1].mean())
assert np.max(err)<.009
print('static water:',len(d),'vertices,',len(f),'triangles,',len(ed),'edge segments')
# Sample every navigation vertex against the original outer edge vertices.
# Color0 is a scalar depth weight. Near-zero values run under the cliff.
def coast(q):
 return np.maximum(q[...,0]+q[...,1]*.5,-q[...,1]-180)
seaedge=xy[ed[:,0]]; ci=d[ed[:,0],8]
nav=np.unique(np.loadtxt(here.parent/'r13_map/hl_s1-nav.tsv',skiprows=1,usecols=range(1,10)).reshape(-1,3)[:,[0,2]],axis=0)
a=seaedge[None]-nav[:,None]
a/=np.linalg.norm(a,axis=2,keepdims=True)
dist=275
q=nav[:,None]+a*dist
v=coast(q)
for cut in [.28,.4,.6]:
 rr=v[:,ci>cut]
 print('perimeter margin, Color0 >',cut,', directions:',rr.size,'minimum',round(float(rr.min()),3))
 assert rr.min()>4
# A point looking out from the cliff should not render any ridge layers.
for xz in [[12.95,-2.99],[37,-52],[68,-120],[100,-190]]:
 assert coast(np.array(xz)+np.array([275,0]))>4
 assert coast(np.array(xz)+np.array([-275,0]))<4 or xz[1]<-180
iy,ix=np.mgrid[:450,:800]
D=forward+((ix[...,None]-399.5)*right+(224.5-iy[...,None])*up)/focal
D/=np.linalg.norm(D,axis=2,keepdims=True)
h=D[...,1]
a=D[...,[0,2]]
a/=np.linalg.norm(a,axis=2,keepdims=True)
def sin(x,y):return np.sin(a[...,0]*x+a[...,1]*y)
ridge=.105+.032*(sin(8,5)+.46*sin(-13,19))-abs(.023*sin(34,-22)+.012*sin(52,71))+.005*sin(93,-136)
bank=.028+.013*sin(-7,16)+.006*sin(27,44)+.003*sin(126,-94)
def smooth(a,b,h):
 x=np.clip((h-a)/(b-a),0,1)
 return x*x*(3-2*x)
far=np.array([.226,.289,.326])+np.array([.067,.061,.063])*smooth(.01,.16,h)[...,None]
low=np.array([.095,.140,.158])+np.array([.070,.088,.086])*smooth(-.036,.046,h)[...,None]
inside=(ix>309)&(ix<485)&(iy>0)
# Fit frame transfer curve on the existing two layers. 
# The two layers are visible above the far rim in coastSeaI4.
visible=np.concatenate([far[inside&(h<ridge-.01)&(h>bank+.006)],low[inside&(h<bank-.007)&(h>-.12)]])
lit=np.concatenate([img[inside&(h<ridge-.01)&(h>bank+.006)],img[inside&(h<bank-.007)&(h>-.12)]])
cs=np.linalg.lstsq(np.c_[visible.ravel(),(visible*visible).ravel()],lit.ravel(),rcond=None)[0]
def tone(x):return cs[0]*x+cs[1]*x*x
def sea(h):
 t=smooth(.205,.585,-h)
 base=np.array([.272,.372,.433])+(np.array([.233,.331,.386])-np.array([.272,.372,.433]))*t[...,None]
 return np.array([.333,.397,.443])+(base-np.array([.333,.397,.443]))*smooth(0,.175,-h)[...,None]
edge_ids=np.unique(ed)
win=(n[edge_ids]>0)&(p[edge_ids,0]>=135)&(p[edge_ids,0]<789)&(p[edge_ids,1]>90)&(p[edge_ids,1]<299)
# Move 5 px into the rendered water, normal to each edge.
eids=edge_ids[win]
points=p[eids].round().astype(int)
r=[]
for k,(x,y) in zip(eids,points):
 if y>184 and x>696:
  xx,yy=x-5,y
 else:
  xx,yy=x,y+5
 color=img[yy,xx].astype(float)
 if not(color[2]>color[0]+53 and color[2]<239 and color[1]>color[0]+30 and color[2]>130):continue
 if xx>489 and xx<619 or xx>164 and xx<290:continue
 r.append([k,x,y,h[yy,xx],*color,*tone(sea(h[yy,xx]))])
r=np.array(r)

# The transfer curve is fitted to two existing colors in this capture.
# This is a forecast of the untinted mean, not a rendered output comparison.
predicted=r[:,7:].mean(0)
native=r[:,4:7].mean(0)
print('coastSeaI4 edge: usable samples',len(r))
print('    input native RGB',native.round(2),'estimated offshore mean',predicted.round(2))
print('    absolute mean shift',np.abs(native-predicted).round(2))
assert len(r)>63 and np.max(np.abs(native-predicted))<7
# Check the camera registration by looking immediately on both sides of
# the projected far edge: dark known old bank just above and blue just below.
test=r[(r[:,1]>290)&(r[:,1]<480)]
upper=img[test[:,2].astype(int)-4,test[:,1].astype(int)]
assert (abs(upper.astype(float)-[36,56,63])<4).all(1).mean()>.95
print('old far-edge location matches frame for',len(upper),'water samples')
v=coast(eye[[0,2]]+a*275)
assert v[points[:,1],points[:,0]].min()>4
# At grazing elevation the horizon clamp remains finite, and the plane
# extrapolates world positions independently of camera translation.
dirs=D[::4,::4]
len_sea=(eye[1]+20.16378)/np.maximum(.012,-dirs[...,1])
hit=eye+dirs*len_sea[...,None]
assert np.isfinite(hit).all() and np.abs(hit[dirs[...,1]<-.012,1]+20.16378).max()<1.e-6
print('perspective world plane, horizon clamp, static gate and texture restore verified')
print('OK. Live lighting, animation and driver binding need in-game verification.')

