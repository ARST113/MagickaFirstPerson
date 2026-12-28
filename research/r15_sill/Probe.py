from pathlib import Path
import numpy as np,sys,json,os,subprocess
from PIL import Image
D=Path(__file__).parent
R=D.parent
G=D.parents[2]
live=R/'r13_run/live-35556'
sys.path.insert(0,str(R/'r15_tower'))
from Coverage import mask
from Geo import load,rot
m,t,k,ids=load('sw_s6')
t=t@rot.T
assert np.max(abs(t[k==2,:,1]))<1.e-6 and np.min(t[(k==10)|(k==11),:,1])>4.
assert len(t[k==2])==2
s=(D/'NightSky.cs').read_text('utf-8-sig')
assert 'skyZ = saturate(1 + gap/max(.001,rise));' in s
assert 'float gap = farPoint.y - .075*farPoint.w;' in s
assert 'float rise = .075*InverseViewProjection._34 - InverseViewProjection._32;' in s
assert 'ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;' in s
assert 'min(1.16*slope-width,2.55*slope-abs(height))' in s
assert 'TowerWindow(CameraPosition-float3(12.30,6.81,-29.85)' in s
assert 'camera.NearPlaneDistance = 0.15f;' in (R.parent/'src/RuntimeHooks.cs').read_text('utf-8-sig')
os.environ['TEMP']=os.environ['TMP']=str(D)
cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
front=(R/'r15_ch9/Front.cs').read_text('utf-8-sig')
front=front.replace('new BinaryReader(Console.OpenStandardInput())','new BinaryReader(new BufferedStream(Console.OpenStandardInput(),65536))')
(D/'Ray.cs').write_text(front,encoding='utf-8-sig')
subprocess.run([cc,'/nologo','/optimize','/out:Ray.exe','Ray.cs'],check=True,cwd=D)
def hit(e,d):
 data=np.array([len(t),len(e),-1],'<i4').tobytes()+t.astype('<f8').tobytes()+e.astype('<f8').tobytes()+d.astype('<f8').tobytes()
 a=subprocess.run([D/'Ray.exe'],cwd=D,input=data,stdout=subprocess.PIPE,check=True)
 out=np.frombuffer(a.stdout,dtype=[('d','f4'),('f','i4')])
 return out['d'],out['f']
def norm(x):return x/np.linalg.norm(x)
n,f=.15,500.
def project(z):return f/(f-n)*(1-n/np.maximum(z,n))
def D24(z):return np.rint(z*16777215).astype('i4')
def camera(e,u,v,aspect=800/450,fov=np.radians(78)):
 v=norm(v);r=norm(np.cross(v,u));u=np.cross(r,v)
 V=np.eye(4);V[:3,:3]=np.column_stack([r,u,-v]);V[3,:3]=-e@V[:3,:3]
 P=np.zeros((4,4));P[1,1]=1/np.tan(fov*.5);P[0,0]=P[1,1]/aspect;P[2,2]=-f/(f-n);P[2,3]=-1;P[3,2]=-n*f/(f-n)
 mat=V.astype('f4')@P.astype('f4')
 return v,r,u,P,np.linalg.inv(mat)
def pred(e,d,inverse,q):
 a=q.astype('f4')@inverse
 g=a[:,1]-.075*a[:,3]
 rise=.075*inverse[2,3]-inverse[2,1]
 z=np.clip(1+g/max(.001,rise),0,1)
 slope=d[:,1]
 zref=np.where(slope>=0,1,project((e[1]-.075)/np.maximum(-slope,1.e-9)))
 zref=np.minimum(zref,1.);assert abs(z-zref).max()<2.e-5,abs(z-zref).max()
 return z
todo=[]
def frame(stem,fn):
 x=json.loads((live/(stem+'-state.json')).read_text('utf-8-sig'));assert x['scene']['scene_name']=='sw_s6'
 w=x['camera']
 vec=lambda key:np.array([w[key][a]for a in 'xyz'])
 e=vec('position')
 rgb=np.asarray(Image.open(live/(fn+'.png')).convert('RGB'))
 H,W=rgb.shape[:2];v,r,u,P,inv=camera(e,vec('up'),vec('direction'),W/H,w['fov'])
 y,x=np.indices((H,W));px=(x.ravel()+.5)*2/W-1;py=1-(y.ravel()+.5)*2/H
 d=px[:,None]*r/P[0,0]+py[:,None]*u/P[1,1]+v
 a=mask('sw_s6',e@rot,d@rot)
 if not np.any(a):return
 q=np.column_stack([px[a],py[a],np.ones((a.sum(),2))])
 z=pred(e,d[a],inv,q)
 todo.append((fn,np.tile(e,(len(z),1)),d[a],z,rgb.reshape(-1,3)[a],x.ravel()[a],y.ravel()[a]))
frame('castleP25','castleP25')
frame('castleP25','castleStormP')
nav=np.loadtxt(R/'r13_map/sw_s6-nav.tsv',skiprows=1)[:,1:].reshape(-1,3,3).mean(1)+[0,1.58,0]
centre=np.array([12.30,6.81,-29.85])
xx,yy=np.meshgrid(np.linspace(-1.35,1.35,26),np.linspace(-2.87,2.87,41));w=centre+np.c_[xx.ravel(),yy.ravel(),np.zeros(xx.size)]
for i,e in enumerate(nav):
 if e[2]<centre[2]+.35:continue
 v,r,u,P,inv=camera(e,[0.,1.,0.],centre-e)
 d=w-e;d=d/(d@v)[:,None]
 a=mask('sw_s6',e@rot,d@rot)
 if not np.any(a):continue
 d=d[a]
 q=np.c_[d@r*P[0,0],d@u*P[1,1],np.ones((len(d),2))]
 z=pred(e,d,inv,q)
 todo.append(('nav',np.tile(e,(len(z),1)),d,z,None,None,None))
e=np.concatenate([q[1] for q in todo]);d=np.concatenate([q[2] for q in todo])
dep,idx=hit(e,d)
roots=np.where(idx>=0,k[idx],-1)
count=0;summary=[]
for fn,e,d,z,rgb,x,y in todo:
 sl=slice(count,count+len(e));count+=len(e)
 r=roots[sl];h=dep[sl];old=r<0
 new=old|(D24(z)<=D24(project(h)))
 delta=new&~old
 maskfloor=r==2
 assert np.array_equal(maskfloor,delta),(fn,np.unique(r[delta],return_counts=True),np.sum(maskfloor))
 assert not np.any(new&np.isin(r,[10,11]))
 # Hypothetical nearer NPC at the window, evaluated against D24.
 sill=(centre[2]-e[:,2])/d[:,2]
 assert np.all(D24(project(sill))<D24(z))
 if fn=='nav':
  summary.append([len(e),maskfloor.sum(),np.sum(np.isin(r,[10,11])),np.sum(~new)])
  continue
 dark=np.max(rgb,1)<(12 if fn=='castleP25' else 55)
 print(fn,'masked',len(z),'would change',delta.sum(),'dark in frame',np.sum(dark&delta),'bounds',np.min(x[delta]),np.max(x[delta]),np.min(y[delta]),np.max(y[delta]))
 print(' shielded: frames/bars',np.sum(np.isin(r,[10,11])),'all opaque',np.sum(~new),'floor depth',round(float(h[delta].min()),2),round(float(h[delta].max()),2))
 print(' D24 margin over floor',np.min(D24(project(h[delta]))-D24(z[delta])),'over window',np.min(D24(z)-D24(project(sill))))
 assert delta.sum()>95
 if fn=='castleP25':
  def check(a,b,expect):assert delta[(x==a)&(y==b)].item()==expect
  for a,b,v in [(420,382,True),(427,388,True),(413,376,False),(420,390,False),(405,348,False)]:check(a,b,v)
  assert np.min(y[delta])>=376 and np.max(y[delta])<393
  print(' Exact-black pixels inside mask',np.sum(rgb.max(1)==0),'changed',np.sum((rgb.max(1)==0)&delta),'other',np.unique(r[(rgb.max(1)==0)&~delta],return_counts=True))
print('Nav',len(summary),'poses, samples/ground/bars/all opaque',np.sum(summary,0).tolist())
print('PASS: changed Z tests only on root 2. Unchanged aperture, bars, sill and closer geometry.')


