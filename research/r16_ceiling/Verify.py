from pathlib import Path
import numpy as np
from PIL import Image
import sys,struct,io,json,re
D=Path(__file__).parent.resolve()
R=D.parent
sys.path.insert(0,str(R/'r15_late'));import scan
def normals(name):
 d={}
 with open(D/(name+'.norm'),'rb') as f:
  while block:=f.read(8):
   k,n=struct.unpack('<ii',block)
   d[k]=np.fromfile(f,dtype='<f',count=9*n).reshape(n,3,3)
 return d
def source(name):
 src=(R/'r13_run/R15z-sources/CastleRuins.cs').read_text('utf-8-sig')
 num=['ru_s1','ru_s2','ru_s3','ru_s3s','ru_s4','ru_s4s','ru_s6BF'].index(name)
 return src.split('private static Surface[] ')[num+1]
def axis(deg):
 a=np.radians(deg);x,z=np.cos(a),np.sin(a)
 return np.array([[x,0,-z],[0,1,0],[z,0,x]])
def donors(src):
 for m in re.finditer(r'band.Source\((\d+),(\d+),(.*?)\);',src,re.S):
  k,i=map(int,m.group(1,2))
  p,u,v=np.array([[float(z.replace('f','')) for z in xyz.split(',')]for xyz in re.findall(r'new Vector3\((.*?)\)',m[3])])
  yield k,i,p,u,v

def matrixfile(name):
 return {scene:np.loadtxt(io.StringIO(data),ndmin=2) for scene,data in (b.split('\n',1)for b in (D/(name+'.txt')).read_text().split('scene=')[1:])}
def geom(scene,rows,nm):
 points=[];angles=[];ints=[]
 for idx,row in enumerate(rows):
  k,i,n=map(int,row[:3])
  m=row[3:12].reshape(3,3)
  t=scene.t[k][i:i+n]@m+row[12:15]
  points.append(t)
  assert (t>=row[15:18]).all() and (t<=row[18:21]).all()
  a=nm[k][i:i+n]@m
  a/=np.maximum(np.linalg.norm(a,axis=2,keepdims=True),1e-8)
  angles.append(a)
  ints.append(np.full(n,idx))
 return points,angles,ints
def frontmesh(scene,points,index):
 t,_,_=scan.group(scene.dt)
 v=np.concatenate(points)
 ids=np.concatenate(index)
 return np.concatenate([t,v,v[:,::-1]]),np.r_[np.full(len(t),-1),ids,ids]
def direction(angle,pitch):
 a,p=np.deg2rad([angle,pitch])
 return np.array([np.sin(a)*np.cos(p),np.sin(p),np.cos(a)*np.cos(p)])
def ruinview(scene,old,new,before,after,flags):
 a,ix=frontmesh(scene,old[0],old[2])
 b,jx=frontmesh(scene,new[0],new[2])
 live=R/'r13_run/live-23068'
 c=json.loads((live/'ruinB1-state.json').read_text('utf-8-sig'))['camera']
 eye=np.array(list(c['position'].values()))
 print('eye',eye)
 d=scan.front.fan(np.arange(-180,180,.5),np.arange(-65,89,.5))
 i,x=scan.front.rays(a,[eye],d)
 j,y=scan.front.rays(b,[eye],d)
 print('360 sweep',len(d),'lost',((x>=0)&(y<0)).sum(),'new',((x<0)&(y>=0)).sum(),'delta depth >.02m',np.count_nonzero(np.abs(i-j)>.02))
 assert not ((x>=0)&(y<0)).any()
 samples=[]
 for shot,yaw,pitch in [('ruinB1',170,-4),('ruinB2p0',172,38),('ruinB2p1',88,38),('ruinB2p2',-2,38),('ruinB2p3',-90,38)]:
  img=np.asarray(Image.open(live/(shot+'.png')))[:,:,:3]
  h,w,_=img.shape
  f=h/2/np.tan(c['fov']/2)
  n=direction(yaw,pitch);r=direction(yaw-90,0);up=np.cross(r,n)
  Y,X=np.mgrid[0:h:4,0:w:4]
  rays=n+(X.reshape(-1,1)-w*.5+.5)/f*r+(h*.5-Y.reshape(-1,1)-.5)/f*up
  dirs=rays/np.linalg.norm(rays,axis=1)[:,None]
  samples.append((shot,img,eye+.15*rays,dirs))
 starts=np.concatenate([q[2] for q in samples])
 directions=np.concatenate([q[3] for q in samples])
 results=[np.split(data,len(samples)) for t in (a,b) for data in scan.front.segments(t,starts,directions)]
 for (shot,img,_,dirs),di,tr,dj,te in zip(samples,*results):
  print(shot,'lost',np.count_nonzero((tr>=0)&(te<0)),'over .02 m diffs',np.count_nonzero(np.abs(di-dj)>.02))
  assert not ((tr>=0)&(te<0)).any()
  sel=np.where(tr>=0,ix[tr],-1)
  proj=np.where(te>=0,jx[te],-1)
  pts=img[::4,::4].reshape(-1,3)
  for label in ('roof','wall'):
   ids=[i for i in flags if flags[i]==label]
   vis=np.isin(sel,ids)
   if vis.sum()<250:continue
   norms=np.array([v.mean((0,1)) for v in old[1]])
   z=norms[sel[vis]]
   # Compare measured brightness across the two lighting orientations.
   dots=(-dirs[vis]*z).sum(1)
   rgb=pts[vis].mean(1)
   if np.any(dots>.1) and np.any(dots<-.1):
    print(' ',label,'lit/reverse',round(np.median(rgb[dots>.1]),2),round(np.median(rgb[dots<-.1]),2),'counts',(dots>0).sum(),(dots<0).sum())
   if label=='roof':
    assert (before[sel[vis],0]==16).all()
    assert (after[proj[vis & np.isin(proj,ids)],0]==19).all()
def sign(n):
 return np.where(n>0,1,-1)
def spans(src):
 q={}
 for hit in re.finditer(r'band\.(Source|Deck|Wall)\((.*?)\);',src,re.S):
  s=hit.group(2).split(',')
  if hit[1]=='Source':key=tuple(map(int,s[:2]));q[key]=[]
  else:
   x,y=map(int,s[-2:]);q[key].append((hit[1],x,y))
 return q
oldM=matrixfile('Before');newM=matrixfile('After')
for name in oldM:
 s=scan.Scene(name);nm=normals(name)
 o=oldM[name];n=newM[name]
 old=geom(s,o,nm);new=geom(s,n,nm)
 assert n.shape==o.shape and np.array_equal(n[:,15:21],o[:,15:21])
 mx=0;floors=0;tiles=0;inverted=0;flags={};sumwalls=0;sumroof=0
 for idx,(a,b) in enumerate(zip(old[0],new[0])):
  err=np.linalg.norm(a.reshape(-1,1,3)-b.reshape(1,-1,3),axis=-1).min(1).max()
  mx=max(mx,err)
  assert err<.002,(name,idx,err)
 for key,parts in spans(source(name)).items():
  indices=np.flatnonzero((o[:,0]==key[0])&(o[:,1]==key[1])&(o[:,2]==2))
  assert len(indices)==sum(x*y for kind,x,y in parts),(name,key,len(indices))
  for kind,nx,ny in parts:
   ids=indices[:nx*ny];indices=indices[nx*ny:]
   Y=old[0][ids[0]][:,:,1].mean()
   if kind=='Deck' and Y<8:
    assert np.array_equal(o[ids],n[ids])
    floors+=len(ids);continue
   if kind=='Deck':sumroof+=len(ids)
   else:sumwalls+=len(ids)
   for i in ids:flags[i]='roof' if kind=='Deck' else 'wall'
   a=np.array([old[1][i].mean((0,1))for i in ids])
   b=np.array([new[1][i].mean((0,1))for i in ids])
   a/=np.linalg.norm(a,axis=1)[:,None]
   b/=np.linalg.norm(b,axis=1)[:,None]
   if len(ids)>1:
    inverted+=int(np.sum((a@a[0])<0))
    assert np.min(b@b[0])>.8,(name,kind,key,b)
   if kind=='Deck':
    assert np.all(b[:,1]<-.90),(name,key,np.round(b,2))
   tiles+=len(ids)
 print(name,'walls',sumwalls,'roofs',sumroof,'floors preserved',floors,'alternating tiles before',inverted,'after 0','max corner delta mm',round(mx*1000,4))
 if name=='ru_s2':
  assert np.max(np.abs(s.u[19][12:14,:,:2]-s.u[19][12:14,:,2:4]))==0
  assert np.all(n[[i for i in flags if flags[i]=='roof'],0]==19)
  assert np.all(n[[i for i in flags if flags[i]=='roof'],-1]==3)
  ruinview(s,old,new,o,n,flags)
 if name=='ru_s1':assert np.array_equal(o,n)
assert 'ru_s5' not in oldM and 'ru_s5' not in newM
print('ru_s5 no tiled enclosure, cavern shader unchanged.')

