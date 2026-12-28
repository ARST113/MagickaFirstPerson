import math,numpy as np, json,csv
from pathlib import Path
import hashlib
import xml.etree.ElementTree as ET
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/Havindr'
maps=here.parent/'r13_map'
name='havindr_s6'
fields=json.loads((src/(name+'.export.json')).read_text(encoding="utf-8-sig"))
roots={r['id']:r for r in fields['roots']}
v=[None]
faces={}
for ln in open(src/(name+'.obj')):
 if ln.startswith('o root_'):r=int(ln.split('_')[1]);faces[r]=[]
 elif ln.startswith('v '):v.append(list(map(float,ln.split()[1:4])))
 elif ln.startswith('f '):faces[r].append([int(k.split('/')[0])for k in ln.split()[1:]])
v=np.asarray([[0,0,0]]+v[1:])
tris={r:v[f]for r,f in faces.items() if f}
def box(ts):return np.round([ts.reshape(-1,3).min(0),ts.reshape(-1,3).max(0)],2).tolist()
nav=np.loadtxt(maps/(name+'-nav.tsv'),skiprows=1,usecols=range(1,10)).reshape(-1,3,3)
pts={k[1]:np.array(k[2:5],float) for k in list(csv.reader(open(maps/(name+'.tsv'),encoding='utf-8-sig'),delimiter='\t'))[1:]}
def tx(k):return ','.join(Path(i['xnb_ref']).name for i in roots[k]['texture_refs']if i['role'].startswith('diffuse') and i['xnb_ref'])
def hits(tri,origin,dirs,far=128):
 # Batch Moller-Trumbore in camera space. Rays and vertices are in XNA order.
 a,b,c=tri.transpose(1,0,2)
 e1=b-a;e2=c-a
 normal=np.cross(e1,e2)
 delta=origin-a
 sided=np.sign(np.einsum('ij,ij->i',-normal,delta))[:,None]
 n1=np.cross(delta,e2)*sided
 n2=np.cross(e1,delta)*sided
 n3=normal*sided-n1-n2
 s=-np.einsum('ij,ij->i',normal,delta)*sided[:,0]
 out=[];idx=[]
 for p in range(0,len(dirs),512):
  rays=dirs[p:p+512]
  uv=np.einsum('ij,kj->ik',n1,rays)
  mask=uv>=-1.e-7
  mask&=np.einsum('ij,kj->ik',n2,rays)>=-1.e-7
  mask&=np.einsum('ij,kj->ik',n3,rays)>=-1.e-7
  mask&=s[:,None]>1.e-8
  j,k=np.where(mask)
  dep=s[j]/np.maximum(1.e-10,np.einsum('ij,ij->i',normal[j]*sided[j],rays[k]))
  dep[dep<=1.e-3]=far+1
  depth=np.full(len(rays),float(far))
  np.minimum.at(depth,k,dep)
  part=np.full(len(rays),-1)
  valid=(dep>1.e-3)&(dep==depth[k])&(s[j]>1.e-8)
  part[k[valid]]=j[valid]
  out.append(depth); idx.append(part)
 return np.concatenate(out),np.concatenate(idx)
def pieces(k):
 t=tris[k]
 e={}
 n=np.arange(len(t))
 def find(a):
  while a!=n[a]:n[a]=n[n[a]];a=n[a]
  return a
 for i in range(len(t)):
  for pt in t[i].round(3):
   q=tuple(pt)
   if q in e:n[find(i)]=find(e[q])
   else:e[q]=i
 g={}
 for i in range(len(t)):g.setdefault(int(find(i)),[]).append(i)
 return list(sorted(g.values(),key=lambda z:z[0]))
def basis(deg):
 a=np.radians(deg);return np.array([[np.cos(a),0,-np.sin(a)],[0,1,0],[np.sin(a),0,np.cos(a)]])
def homes():
 out=[]
 for k,t in tris.items():
  if 'houses_havindr' not in repr(roots[k]['texture_refs']) or len(t)<90:continue
  for idx in pieces(k):
   t=tris[k][idx]
   if len(idx)<12 or len(idx)>84:continue
   v=t.reshape(-1,3)
   r=np.ptp(v,0)
   if min(max(r[0],r[2]),10)<6.4 or r[1]<5.35 or r[1]>7.3 or v[:,1].min()>1.1:continue
   n=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])
   deg=np.rad2deg(np.arctan2(n[:,0],n[:,2]))
   center=np.median(deg)
   ang=round(float(np.angle(np.sum(np.exp(1j*np.radians(deg*4))))*180/np.pi/4),4)
   packed=np.round((deg-ang)/90).astype(int)%4
   count=np.bincount(packed,minlength=4)
   axis=basis(-ang);q=v@axis;v0=(q.max(0)+q.min(0))*.5
   out.append((k,idx[0],len(idx),ang,count,v0@axis.T,np.ptp(q,axis=0)))
 return out
rows=homes()
def model(k,start):
 _,__,num,ang,count,ctr,sz=next(row for row in rows if row[:2]==(k,start))
 ax=basis(-ang);c=ctr@ax
 return ax,c,tris[k]@ax-c
def row(k,i):return next(r for r in rows if r[:2]==(k,i))
def loc(k,i):
 r=row(k,i);ax=basis(-r[3]);ctr=r[5];sz=r[-1];scale=sz[1]/6
 return ax,ctr,sz,scale
live=here.parent/'r13_run/live-23764'
cams={p.stem.split('-')[0]:json.loads(p.read_text(encoding="utf-8-sig"))["camera"] for p in list(live.glob('havSiege*-state.json'))+list(live.glob('havGateFight*-state.json'))}
def camera(k):
 c=cams[k];o=np.array([c['position'][a]for a in 'xyz']); n=np.array([c['direction'][a] for a in 'xyz']);h=np.cross(n,[0,1,0]);h=h/np.linalg.norm(h)
 return o,n,h,np.cross(h,n),225/np.tan(c['fov']/2)
def camdirs(k,px):
 o,d,h,u,f=camera(k)
 return o,d+(px[:,0:1]-400)*h/f+(225-px[:,1:2])*u/f
def project(k,v):
 o,d,h,u,f=camera(k)
 view=(v-o)@np.column_stack([h,-u,d])
 return np.column_stack([view[:,:2]*(f/view[:,2:])+[400,225],view[:,2]])
def readmat():
 rows=np.loadtxt(here/'matrix.txt')
 results=[]
 for ir,row in enumerate(rows):
  k,i,n=map(int,row[:3])
  assert roots[k]['effect']=='RenderDeferredEffect' and roots[k]['visible_in_game']
  assert roots[k]['index_start']==0 and i+n<=len(tris[k])
  assert tx(k)=='houses_havindr00_0,snow00_0'
  m=row[3:12].reshape(3,3)
  t=tris[k][i:i+n]@m+row[12:15]
  assert (t>=row[15:18]).all() and (t<=row[18:]).all(),(ir,box(t),row[15:])
  results.append(t)
 return rows, np.concatenate(results)
cap,new=readmat()

folder=here.parents[2]/'Content/Levels/Havindr'
assert fields['source_sha256'].upper()==hashlib.sha256((folder/(name+'.xnb')).read_bytes()).hexdigest().upper()
xml=ET.parse(folder/(name+'.xml')).getroot()
assert xml.findtext('model')==name and xml.findtext('Indoor','false').lower()=='false'
assert len(new)==1846 and len(cap)==112
print(len(cap),'native spans,',len(new),'triangles. XNB, texture, visibility, index and transformed bounds checked.')
def overlaps(xz,other):
 for m in (xz,other):
  for e in m-m[[1,2,0]]:
   ax=np.array([e[1],-e[0]])
   if np.linalg.norm(ax)<1.e-9:continue
   p,q=xz@ax,other@ax
   if p.max()<q.min() or p.min()>q.max():return False
 return True

for i,t in enumerate(nav):
 lo=t.min(0);hi=t.max(0)+[0,2.1,0]
 for j in np.flatnonzero(((new.max(1)>=lo)&(new.min(1)<=hi)).all(axis=1)):
  assert not overlaps(t[:,::2],new[j,:,::2]),(i,j,t,new[j])

print(len(nav),'navigation triangles with 2.1 m headroom clear.')
dirs=np.array([[h,j,w]for h in (-1,0,1) for j in (-1,0,1)for w in (-1,0,1)if h or j or w],float)
dirs/=np.linalg.norm(dirs,axis=1,keepdims=True)
for k,o in pts.items():
 d,j=hits(new,o,dirs)
 assert d.min()>.45,(k,d.min(),j[d.argmin()],o)
print(len(pts),'locators clear in 26 directions.')

# Face and oblique rays are aimed only at the portions cut from each building.
# Two wings of the T plan share a gable, which can hide the intermediate seam.
groups=[(21,3428,'gable',0),(21,3981,'gable',0),(22,495,'gable',0),(22,5128,'gable',0),(24,3978,'gable',0),
 (21,402,'side',0),(22,2899,'side',0),(22,1216,'wings',0),(22,5610,'side',4),(22,495,'low',-8),(22,5128,'turn',-4)]
def faceTest(k,i,kind,shift):
 ax,c,sz,s=loc(k,i)
 turn=kind in ('low','turn')
 rot=ax@basis(90)if turn else ax
 z=sz[0 if turn else 2]*.5
 a=tris[k]@rot-c@rot
 b=new@rot-c@rot
 x=sz[0]*.5 if kind=='gable' else 2 if turn else 6
 def subset(t):
  return t[(t[:,:,2].mean(1)<-z+1.00)&(t[:,:,2].mean(1)>-z-1.6)&(np.abs(t[:,:,0].mean(1)-shift)<x+1.35)]
 ta,tb=subset(a),subset(b)

 x1=x+.38 if kind=='gable' else x
 ylim=6.5 if kind!='low' else 2.98
 u,v=np.meshgrid(np.linspace(-x1+.03,x1-.03,103),np.linspace(-2.82,ylim,68))
 mask=(np.abs(u)<x-.03)|(v>3.1)
 if k==22 and i==2899:mask&=v<5.94
 if kind=='wings':mask&=np.abs(u)>2.02
 targets=np.column_stack([u[mask]+shift,v[mask],np.full(mask.sum(),-z)])
 if kind=='gable':
  u,v=np.meshgrid(np.linspace(-3.55,3.8,87),np.linspace(6.54,10.94,36))
  m=v<10.99-1.18*np.abs(u-.10)
  targets=np.vstack([targets,np.column_stack([u[m]+shift,v[m],np.full(m.sum(),-z)])])
 o=np.array([shift,1.,-82.])
 d=targets-o;d=d/np.linalg.norm(d,axis=1,keepdims=True)
 h0=hits(ta,o,d)[1];h1=hits(tb,o,d)[1]
 mm=(h0==-1)&(h1==-1)
 print('node',k,'group',i,kind,'old holes',sum(h0<0),'new holes',sum(mm),'of',len(d))
 return len(d),sum(h0<0),sum(mm)
def oblique(k,i,kind,shift):
 ax,c,sz,s=loc(k,i)
 turn=kind in ('low','turn')
 rot=ax@basis(90)if turn else ax
 z=sz[0 if turn else 2]*.5
 a=tris[k]@rot-c@rot
 b=new@rot-c@rot
 x=sz[0]*.5 if kind=='gable' else 2 if turn else 6
 def subset(t):
  return t[(t[:,:,2].max(1)>-z-(5.0 if kind=='wings' else 2.0))&(t[:,:,2].min(1)<-z+1.50)&(np.abs(t[:,:,0].mean(1)-shift)<x+2.0)]
 ta,tb=subset(a),subset(b)
 x1=x-.45
 ylim=6.38 if kind!='low' else 2.64
 if (k,i)==(22,2899):ylim=5.62
 u,v=np.meshgrid(np.linspace(-x1,x1,49),np.linspace(-2.01,ylim,68))
 mask=(np.abs(u)<x-.21)
 if kind=='wings':mask&=np.abs(u)>2.58
 targets=np.column_stack([u[mask]+shift,v[mask],np.full(mask.sum(),-z+.53)])
 shell=np.concatenate([ta,tb]);miss=0
 for xval in [-x1,0,x1]:
  o=np.array([xval+shift,-1.34,-z-7.60])
  d=targets-o;dist=np.linalg.norm(d,axis=1)
  depth=hits(shell,o,d/dist[:,None])[0]
  mm=depth>dist
  miss+=mm.sum()
  if mm.sum():print(k,i,kind,xval,mm.sum(),box(targets[mm]))
 return 3*len(targets),miss

face=np.array([faceTest(*g)for g in groups]).sum(0)
angles=np.array([oblique(*g)for g in groups]).sum(0)
print('direct probes, original holes, holes after',face,'oblique probes, holes after',angles)
assert face.tolist()==[79023,68281,0] and angles.tolist()==[105264,0]
# Test substantial near-coplanar overlaps at a triangle's centre.
def detect_overlaps(orig):
 ov=set()
 for ki,(k,i,kind,shift) in enumerate(groups):
  ax,c,sz,s=loc(k,i)
  trans=(orig-c)@ax
  ext=sz/2+[1.7,9.3,1.7]
  old=orig[(np.abs(trans.mean(1))<=ext).all(axis=1)]
  u,v,w=old.transpose(1,0,2)
  n=np.cross(v-u,w-u)
  n/=np.maximum(1.e-10,np.linalg.norm(n,axis=1)[:,None])
  m1=old.min(1);m2=old.max(1)
  for ij,t in enumerate(new):
   if (np.abs((t.mean(0)-c)@ax)>ext).any():continue
   cross=np.cross(t[1]-t[0],t[2]-t[0]); area=.5*np.linalg.norm(cross)
   if area<.015:continue
   cross/=2*area
   candidates=((m1<=t.max(0)+.002)&(m2>=t.min(0)-.002)).all(1)&(np.abs(n@cross)>.99999)
   matches=old[candidates]
   if not len(matches):continue
   targets=matches[(np.abs((matches-t[0])@cross).max(1)<.0017)&(np.abs(matches-t).max((1,2))>.0001)]
   if len(targets):
    o=t.mean(0)
    d,j=hits(targets,o+cross*.10,(-cross)[None,:])
    if j[0]>=0:
     nid=int(np.searchsorted(np.cumsum(cap[:,2]),ij,side='right'))
     ov.add((ij,nid,int(cap[nid,1]+ij-cap[:nid,2].sum())))
 return sorted(ov)

assert not detect_overlaps(new)
assert not detect_overlaps(np.concatenate([tris[i]for i in [8,9,10,11,12,13,20,21,22,23,24]]))
print('No duplicate coplanar samples on faces over 0.015 square metres.')
# Projection only. Compare the nearest depth of static house faces to the
# candidate at the actual FPS camera positions. Player, particles and fog do
# not enter this test. Sampling stride in the target rectangles is 2 pixels.
def raster(camera_name,tri,pixel=4):
 xy=project(camera_name,tri.reshape(-1,3)).reshape(-1,3,3)
 z=xy[:,:,2]
 xy=(xy[:,:,:2]-pixel*.5)/pixel
 lo=xy.min(1);hi=xy.max(1)
 w=800//pixel;h=450//pixel
 depth=np.full((h,w),np.inf)
 masks=(lo[:,0]<w)&(lo[:,1]<h)&(hi[:,0]>0)&(hi[:,1]>0)&(z.min(1)>.05)
 a=np.ceil(np.maximum(lo[masks],0)).astype(int)
 b=np.floor(np.minimum(hi[masks],[w-1,h-1])).astype(int)+1
 size=(b-a).clip(0)
 ids=np.repeat(np.arange(len(a)),size.prod(1))
 pidx=np.arange(len(ids))-(size.prod(1).cumsum()-size.prod(1))[ids]
 x=a[ids,0]+pidx%size[ids,0];y=a[ids,1]+pidx//size[ids,0]
 v=xy[masks]
 q0=v[:,0]
 q1=v[:,1]-q0
 q2=v[:,2]-q0
 dx=x-q0[ids,0];dy=y-q0[ids,1]
 det=(q1[:,0]*q2[:,1]-q1[:,1]*q2[:,0])[ids]
 with np.errstate(divide='ignore',invalid='ignore'):
  m=(dx*q2[ids,1]-dy*q2[ids,0])/det
  n=(dy*q1[ids,0]-dx*q1[ids,1])/det
  valid=(m>=-1.e-6)&(n>=-1.e-6)&(m+n<=1.000001)
  iz=1/z[masks]
  d=1/(iz[ids,0]*(1-m-n)+iz[ids,1]*m+iz[ids,2]*n)
 np.minimum.at(depth,(y[valid],x[valid]),d[valid])
 return depth
def frames():
 native=np.concatenate([tris[i]for i in [8,9,10,11,12,13,20,21,22,23,24]])
 for k in cams:
  p0=raster(k,native)
  p1=raster(k,new)
  changed=p1<p0
  y,x=np.where(changed)
  if not len(x):print(k,'unchanged');continue
  print(k,len(x),'facade samples',int((changed&(p0==np.inf)).sum()),'previously clear', 'range',x.min()*4+2,x.max()*4+2,y.min()*4+2,y.max()*4+2)
def cellgrid():
 native=np.concatenate([tris[i]for i in [8,9,10,11,12,13,20,21,22,23,24]])
 for k,x0,x1,y0,y1 in [('havSiegeP',350,382,126,204),('havSiegeP',540,577,130,206),('havSiegeP3',742,798,100,216),('havGateFightP1',648,709,125,190),('havGateFightP2',600,645,147,198),('havGateFightP4',736,752,152,196)]:
  p0=raster(k,native,2);p1=raster(k,new,2)
  change=(p1<p0)[y0//2:y1//2,x0//2:x1//2]
  print(k,x0,x1,y0,y1,'front filled',int(change.sum()),'of',change.size)

  both=np.minimum(p0,p1)[y0//2:y1//2,x0//2:x1//2]
  assert np.all(np.isfinite(both)),k
  # The last view contains original roof posts in front of the restored gable.
  expected=127 if k=='havGateFightP4' else change.size
  assert change.sum()==expected,(k,change.sum(),expected)
frames()
cellgrid()
print('OK. Static geometry and registered cameras checked.')

