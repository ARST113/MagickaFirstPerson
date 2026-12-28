"""Offline dynamic eye, projected rim, fog, and prior-coast checks."""
import hashlib
import math,numpy as np, json,csv
from pathlib import Path
from PIL import Image
here=Path(__file__).parent.resolve()
vis=here.parent/'r13_run/live-18296'
def xyz(o):
 return np.array([o[a]for a in 'xyz'])
def view(frame):
 cam=json.loads((vis/(frame+'-state.json')).read_text(encoding="utf-8-sig"))["camera"]
 fw=xyz(cam['direction'])
 rt=np.cross(fw,[0,1,0])
 rt/=np.linalg.norm(rt)
 up=np.cross(rt,fw)
 focal=225/math.tan(cam['fov']/2)
 eye=xyz(cam['position'])
 iy,ix=np.mgrid[:450,:800]
 D=fw+((ix[...,None]-399.5)*rt+(224.5-iy[...,None])*up)/focal
 D/=np.linalg.norm(D,axis=2,keepdims=True)
 im=np.array(Image.open(vis/(frame+'.png')).convert('RGB')).astype(float)
 def screen(xyz):
  e=xyz-eye
  norm=e@fw
  return np.stack([399.5+(e@rt)*focal/norm,224.5-(e@up)*focal/norm],axis=-1),norm
 return im,eye,D,fw,screen

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest().upper()
sky=(here/'SkyBackground.cs').read_text(encoding="utf-8-sig")
for name in ['hl_s1','hl_s2']:
 assert sha(here.parents[2]/('Content/Levels/Highlands/'+name+'.xnb')) in sky
assert 'ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;' in sky
assert 'if (ocean != null) graphics.Textures[1] = previousWave;' in sky
assert 'scene.Liquids : scene.LevelModel.Waters' in sky
assert 'FlightPanel(secondPanel,channel' in sky
assert 'FrameMaterial.GetValue(frame)' in sky
assert 'FrameTime.GetValue(frame)' in sky
for id in [1230912,5493588]:
 verts=np.fromfile(here/('w%d.dat'%id),dtype='f4',count=60).reshape(-1,15)
 assert np.all(verts[:,1]==-70)
 assert set(verts[:,2])=={0,1000}
 uv=np.array([2.404675,43.11741])-verts[:,[0,2]]*.08523482
 assert np.max(abs(uv-verts[:,6:8]))<.00002
 print('native panel',id,'UV error',np.max(abs(uv-verts[:,6:8])))
frames=np.loadtxt(here/'anim.txt')
anim={k:frames[frames[:,0]==k,1:]for k in [839710,843360,1231779,5494411]}
def pose(k,t):
 # Piecewise linear translation and scale. Shortest spherical interpolation
 # of unit quaternions. XNA poses use row vectors and scale the columns.
 keys=anim[k]
 i=min(len(keys)-1,max(1,np.searchsorted(keys[:,0],t)))
 a,b=keys[i-1:i+1]
 u=max(0,min(1,(t-a[0])/(b[0]-a[0])))
 v=(1-u)*a+u*b
 left=a[4:8];right=b[4:8];d=left@right
 if d<0:right=-right;d=-d
 if d>.999:
  q=left+(right-left)*u
 else:
  arc=math.acos(d)
  q=(left*math.sin(arc*(1-u))+right*math.sin(arc*u))/math.sin(arc)
 x,y,z,w=q/np.linalg.norm(q)
 m=np.eye(4)
 m[:3,:3]=np.array([[1-2*(y*y+z*z),2*(x*y+z*w),2*(x*z-y*w)],
                    [2*(x*y-z*w),1-2*(x*x+z*z),2*(y*z+x*w)],
                    [2*(x*z+y*w),2*(y*z-x*w),1-2*(x*x+y*y)]])*v[8:11]
 m[3,:3]=v[1:4]
 return m
def pick(eye,t,crash=0):
 parent=pose(843360,t)@pose(839710,crash)
 mats=np.array([pose(k,t)@parent for k in (1231779,5494411)])
 inv=np.linalg.inv(mats)
 local=np.r_[eye,1]@inv
 k=np.argmin(((local[:,:3]-[25,-70,500])**2).sum(1))
 return k,mats,inv,local

_,start,_,_=pick(np.array([20,3.319,72]),0)
meta=json.loads((here.parents[1]/'rebuild_all/output/geometry_obj/Highlands/hl_s2.export.json').read_text(encoding='utf-8-sig'))
objects=next(arr for arr in meta.values() if type(arr)==list and len(arr)>2 and type(arr[0])==dict and 'kind' in arr[0])
authored=np.array([g['authored_initial_world_matrix_row_major']for g in objects if g['kind']=='animated_liquid']).reshape(-1,4,4)
np.testing.assert_allclose(start,authored,rtol=0,atol=.0002)
print('both initial transforms match independent native recovery')
def motionTrial():
 eye=np.array([19.809,3.319,72.197])
 times=[0,0.04,.05,.083,.1,20.86,20.9,20.949,20.967,41.66]
 for crash in [False,True]:
  records=[]
  for t in sorted(times+list(np.linspace(0,41.6667,640))):
   k,mats,inv,local=pick(eye,t,t if crash else 0)
   shift=mats[0,3,:3]-mats[1,3,:3]
   shift=shift@inv[k,:3,:3]
   rec=[t,k,*local[k,:3],*shift]
   assert abs(shift[1])<.001
   assert abs(mats[k,1,:3]@mats[k,1,:3]-1)<.0001
   assert np.isfinite(local).all()
   assert local[k,1]>-70 and 0<=local[k,2]<=1000
   # Compare the selected inverse plane to the other section under tilt.
   assert abs(local[0,1]-local[1,1])<.001
   assert np.max(abs(inv[0,:3,1]-inv[1,:3,1]))<.0001
   dirs=np.array([[1,-.28,.001],[-1,-.36,0],[0,-.17,1],[0,0,1]],float)
   rays=dirs@inv[k,:3,:3]
   length=(local[k,1]+70)/np.maximum(.012,-rays[:,1])
   water=(local[k,:3]+rays*length[:,None])
   assert np.isfinite(water).all()
   assert np.allclose(water[rays[:,1]<-.012,1],-70,rtol=0,atol=.00001)
   records.append(rec)
  vals=np.array(records)
  print('crash',crash,'min/max local eye',vals[:,2:5].min(0).round(2),vals[:,2:5].max(0).round(2),
        'panel switches',int(np.count_nonzero(np.diff(vals[:,1]))),'sampled panels',np.bincount(vals[:,1].astype(int)))
  assert np.count_nonzero(np.diff(vals[:,1]))==2
  for i in np.flatnonzero(np.diff(vals[:,1])):
   print('  switch',vals[i,:5].round(2),vals[i+1,:5].round(2))
motionTrial()
def s(l,h,x):
 u=np.clip((x-l)/(h-l),0,1);return u*u*(3-2*u)
def toneInv(rgb):
 return (np.sqrt(356.43**2+4*272.03*rgb)-356.43)/(2*272.03)
def tone(x):return x*(356.43+272.03*x)
def seam(rt):
 x=rt[:,3]; z=rt[:,4]
 f=s(0,179,-z)*(1-s(170,205,-z))*(1-s(.0,60,abs(x+.3421*z-98.78)))
 return (1-f[:,None]*np.array([.112,.110,.113]))
def shipFrame(number):
 im,eye,D,fw,screen=view('shipSeaK'+str(number))
 rows=[]
 for x in range(60,790,5):
  if x<300 and number!=7 or 514<=x<=633 or 126<=x<=280: continue
  top=round(102+x*.104) if number==7 else (round(129+x*.071)if number==6 else round(174+x*.123))
  for y in range(top-9,top+18):
   if im[y,x,2]>96 and im[y-2,x,2]<90 and im[y+2,x,2]>95:
    c=im[y+4:y+9,x-2:x+3].mean((0,1))
    if c[2]>c[0]+54 and c[2]>c[1]+13 and c[0]<97:rows.append([x,y,*c])
    break
 data=np.array(rows)
 x,y=data[:,:2].astype(int).T
 def check(t):
  k,mats,inv,local=pick(eye,t)
  ray=D[y,x]@inv[k,:3,:3]
  depth=-(local[k,1]+70)/ray[:,1]
  pos=local[k,:3]+ray*depth[:,None]
  x0=np.where((pos[:,2]<0)|(pos[:,2]>1000),[-196.5702,-198.173][k],[-198.173,-196.5702][k])
  return np.median(abs(pos[:,0]-x0))
 # Render channel's animation time is not included in the old captures.
 # Register an approximate pose against the observed rim for a color estimate.
 best=min(np.arange(0,41.667,.125),key=check)
 k,mats,inv,local=pick(eye,best)
 ray=D[y+6,x]@inv[k,:3,:3]
 p=-(local[k,1]+70)/ray[:,1]
 depth=p*(D[y+6,x]@fw)
 fade=np.clip((depth-230)/250,0,1)
 base=np.array([.104,.211,.268])+fade[:,None]*([.201,.104,.194])
 rgb=tone(base)
 print(number,len(x),'estimated flight phase',best,'rim residual m',round(float(check(best)),2),'native',data[:,2:].mean(0).round(1),'predicted',rgb.mean(0).round(1),'absolute error',abs(rgb-data[:,2:]).mean(0).round(1))
 return data,rgb
for n in [2,6,7]:
 data,rgb=shipFrame(n)
 assert len(data)>60
 assert np.max(abs(rgb-data[:,2:]).mean(0))<7
d=np.fromfile(here/'coast.dat',dtype='f4',count=23303*15).reshape(-1,15).astype(float)
f=np.fromfile(here/'coast.dat',dtype='u2',offset=d.size*4).reshape(-1,3)
xy=d[:,[0,2]]
A=np.c_[xy,np.ones(len(xy))]
uv=np.linalg.lstsq(A,d[:,6:8],rcond=None)[0]
az=math.radians(30)
ax=np.array([[math.cos(az),-math.sin(az)],[math.sin(az),math.cos(az)]])
edges=np.sort(np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]),axis=1)
e,c=np.unique(edges,axis=0,return_counts=True)
ed=e[c==1]
pts=xy[ed]
def shorePoints(name):
 im,eye,D,fw,screen=view(name)
 p,n=screen(d[:,:3]);dirt=[]
 def isblue(s):
  return s[2]>s[0]+38 and s[1]>s[0]+19 and s[2]>95 and s[2]<239
 for a,b in ed:
  if n[a]<2 or n[b]<2 or d[a,8]<.29:continue
  mid=.5*(p[a]+p[b]); x,y=mid.round().astype(int)
  if not(11<x<789 and 12<y<437):continue
  r=p[b]-p[a];norm=np.array([-r[1],r[0]])/np.linalg.norm(r)
  if np.dot(norm,[0,1])<0:norm=-norm
  dx,dy=(norm*4).round().astype(int)
  water=im[y+dy-1:y+dy+2,x+dx-1:x+dx+2].mean((0,1));back=im[y-dy-1:y-dy+2,x-dx-1:x-dx+2].mean((0,1))
  if isblue(water)and isblue(back):
   dirt.append([x,y,D[y,x,1],d[a,0],d[a,2],d[a,8],*water,*back])
 return np.array(dirt)
frames=['coastSeaK4','villageCheckK','villageCheckK2','villageCheckK3','villageCheckK4']

origin=[];predicted=[]
for frame in frames:
 rt=shorePoints(frame)
 old=rt[:,9:];water=rt[:,6:9]
 pred=tone(toneInv(old)*seam(rt))
 err0=abs(old-water);err1=abs(pred-water)
 print(frame,len(rt),'native rim channel MAE old',err0.mean(0).round(2),'new estimate',err1.mean(0).round(2))
 if frame in ['coastSeaK4','villageCheckK','villageCheckK4']: assert err1.mean()<err0.mean()
 origin.extend(err0);predicted.extend(err1)
assert np.mean(predicted)<np.mean(origin)
print('coast aggregate sample MAE before/estimate',round(float(np.mean(origin)),2),round(float(np.mean(predicted)),2))
print('OK. Estimates only. Confirm lighting, animation and transitions in game.')

