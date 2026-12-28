"""Offline test of transforms recorded by LectureTest.cs, exported XNB triangles, navmesh and recorded views."""
from pathlib import Path
import math
import sys
import json
from collections import Counter, defaultdict
HERE=Path(__file__).parent
sys.path.insert(0,str(HERE.parent/'r11_controls'))
from survey import *
from math import cos,sin,radians,sqrt,tan
source=mesh("wc_s1")
import csv
import numpy as np
from PIL import Image
vis=HERE.parent/'r13_run/live-26764'
nav=[[uv(*(float(r[k+c]) for c in 'xyz')) for k in 'abc']for r in csv.DictReader(open(HERE/'lect-nav.tsv',encoding='utf-8-sig'),delimiter='\t')]
points=list(csv.DictReader(open(HERE/'lect.tsv',encoding='utf-8-sig'),delimiter='\t'))
metadata={r['id']:r for r in json.load(open(src/'wc_s1.export.json'))['roots']}
for r in (50,52,77,81):
 root=metadata[r]
 assert root['visible_in_game'] and root['effect']=='RenderDeferredEffect' and root['index_start']==0 and root['uv0_exported']
 assert any(t['role']=='diffuse0' and t['xnb_ref'] for t in root['texture_refs'])
 assert root['primitive_count']==len(source[r])
def transform(p,m):
 u,v,y=p
 xyz=[(u-v)/sqrt(2),y,(u+v)/sqrt(2),1]
 q=[sum(m[k+3*l]*xyz[l] for l in range(4)) for k in range(3)]
 assert all(m[12+k]<=q[k]<=m[15+k] for k in range(3)),(q,m[12:])
 return uv(*q)
added=defaultdict(list)
drawcalls=0
for line in (HERE/'matrix.txt').read_text(encoding="ascii").splitlines():
 if not line.strip():continue
 drawcalls+=1
 r,i,n,*m=map(float,line.split())
 r,i,n=int(r),int(i),int(n)
 for f in range(i,i+n):
  added[100+r].append([transform(p,m) for p in source[r][f]])
print('ranges',drawcalls,'triangles',sum(map(len,added.values())))
for r,ts in added.items():
 ps=[p for t in ts for p in t]
 print(r,len(ts),at([min(p[j] for p in ps) for j in range(3)]),at([max(p[j] for p in ps) for j in range(3)]))
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def sub(a,b):return (a[0]-b[0],a[1]-b[1],a[2]-b[2])
def dot(a,b):return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
def prep(source):
 tt=[]
 for r,tris in source.items():
  for i,t in enumerate(tris):
   a,b,c=t
   v=sub(origin,a); e=sub(b,a);g=sub(c,a); normal=cross(e,g)
   tt.append((r,i,normal,dot(normal,v),cross(v,g),cross(e,v)))
 return tt
def hits(tt,dx):
 seen=[]
 for r,i,n,d,b,c in tt:
  denom=dot(n,dx)
  if abs(denom)<1e-7: continue
  t=-d/denom
  if t<.01:continue
  u=dot(b,dx)/denom
  if not -.00001<=u<=1.00001:continue
  v=dot(c,dx)/denom
  if -.00001<=v and u+v<=1.00001:
   seen.append((round(t,3),r,i,*(round(origin[k]+dx[k]*t,2) for k in range(3))))
 return sorted(seen)


import re
def parse(s):
 return list(map(float,s.split(',')))
def det2(a,b,c):
 return (b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
def contains2(p,tri):
 vals=[det2(a,b,p) for a,b in zip(tri,tri[1:]+tri[:1])]
 return min(vals)>=-1e-6 or max(vals)<=1e-6
def crosses(a,b,c,d):
 return det2(a,b,c)*det2(a,b,d)<0 and det2(c,d,a)*det2(c,d,b)<0
def dist(p,a,b):
 dx=b[0]-a[0];dy=b[1]-a[1]
 t=max(0,min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dy)/(dx*dx+dy*dy)))
 return math.hypot(p[0]-a[0]-t*dx,p[1]-a[1]-t*dy)

walls2=[]
for r in [150,152,177]:
 for tri in added[r]:
  for a,b in zip(tri,tri[1:]+tri[:1]):
   if math.dist(a[:2],b[:2])>.01 and min(a[2],b[2])<1.6:
    walls2.append((a,b))
intrusions=[]
for i,t in enumerate(nav):
 for a,b in walls2:
  if contains2(a,t) or contains2(b,t) or any(crosses(a,b,c,d) for c,d in zip(t,t[1:]+t[:1])):
   intrusions.append((i,at(a),at(b)))
print('Walkable navmesh',len(nav),'intrusions',len(intrusions),intrusions[:4])
for p in points:
 if p['name'] not in ['exit','trigger_exitstairs','trigger_exittraining']:continue
 center=uv(*(float(p[k])for k in 'xyz'))
 clearance=min(dist(center,a,b) for a,b in walls2)
 print(p['name'],at(center),'nearest wall distance',round(clearance,2))
 assert clearance>1.0

assert not intrusions
def nearest(tt,D):
 ds=np.full(D.shape[1],math.inf)
 rid=np.zeros_like(ds,dtype=int)
 for r,i,n,d,b,c in tt:
  denom=n[0]*D[0]+n[1]*D[1]+n[2]*D[2]
  denom[abs(denom)<1e-8]=np.nan
  t=-d/denom
  u=(b[0]*D[0]+b[1]*D[1]+b[2]*D[2])/denom
  v=(c[0]*D[0]+c[1]*D[1]+c[2]*D[2])/denom
  ok=(abs(denom)>1e-8)&(t>.01)&(t<ds)&(u>=-1e-7)&(v>=-1e-7)&(u+v<=1.0000001)
  ds[ok]=t[ok]
  rid[ok]=r
 return ds,rid

step=1 if '--full' in sys.argv else 3
for name in ['redCarpet','lectureStairs3','courseExit1','courseExit2','courseExit3','redStairs']:
 cam=json.loads((vis/(name+'-state.json')).read_text(encoding="utf-8-sig"))["camera"]
 x,y,z=(cam["position"][k] for k in ("x","y","z"))
 origin=uv(x,y,z)
 p=cam["pitch"]; a=radians(45)-cam["yaw"]
 ct=cos(a);st=sin(a);cp=cos(p);sp=sin(p)
 f=225/tan(cam["fov"]*.5)
 frame=np.asarray(Image.open(vis/(name+'.png')).convert('RGB'))
 assert frame.shape==(450,800,3)
 # Exclude dialogue letterboxing, HUD, hands, thin black outlines.
 sy=slice(49 if name=='redStairs' else 5,326,step)
 sx=slice(5,795,step)
 y,x=np.nonzero(np.max(frame[sy,sx],axis=2)==0)
 y=y*sy.step+sy.start;x=x*sx.step+sx.start
 dx=(x+.5-400)/f;dy=(225-y-.5)/f
 D=np.array((ct*(cp-dy*sp)-st*dx,st*(cp-dy*sp)+ct*dx,sp+dy*cp))
 new,r=nearest(prep(added),D)
 blk,_=nearest(prep({59:source[59]}),D)
 miss=np.where(~np.isfinite(new)|(new>blk+.01))[0]
 print(name,at(origin),'black samples',len(x),'covered',len(x)-len(miss),'missed',len(miss),'cover %',round((1-len(miss)/max(1,len(x)))*100,2))
 assert len(x)>0,name
 if name.startswith('courseExit'):
  assert not len(miss),name
 else:
  x0,y0,x1,y1={'redCarpet':(235,95,490,179),'redStairs':(235,52,510,100),'lectureStairs3':(328,132,387,153)}[name]
  target=(x>=x0)&(x<=x1)&(y>=y0)&(y<=y1)
  assert np.any(target) and not np.any(target[miss]),name
 if len(miss):
  native=prep({i:source[i]for i in [18,49,50,51,52,54,56,57,77,81,84]})
  gaps=[i for i in miss if not hits(native,D[:,i]) or hits(native,D[:,i])[0][0]>blk[i]]
  print('no native or added geometry',len(gaps),[(int(x[i]),int(y[i]),int(r[i]),round(float(blk[i]),1)) for i in gaps[:9]])
  assert not gaps,name

# The classroom already has four wall copies, in place before this patch.
built=defaultdict(list)
for i,n,f in [(10,2,lambda u,v,y:(u,2*28.315-v,y)),(14,2,lambda u,v,y:(u,2*28.315-v,y)),(0,2,lambda u,v,y:(40.32-u,v,y+1.46)),(0,2,lambda u,v,y:(40.32-u,v-19.02,y+1.46)),(0,2,lambda u,v,y:(25.46+(v-18.85)*7.23/19.08,37.91-(u-7.8),-2.91+(y+4.23)*1.04))]:
 built[151]+=[[f(*p) for p in t] for t in source[51][i:i+n]]
native={i:[t for t in source[i] if min(p[2]for p in t)<0 and max(p[2]for p in t)>-2.2]for i in [*range(48,59),*range(60,91)]}
for origin in [(30.13,5.61,-.97),(29.20,-2.,-.97),(28.92,-7.,-.97),(30.,-26.,-.97),(36.,-4.,-.97),(40.64,-4.67,-.97),(46.8,-5.85,-.97),(49.25,-6.8,-.97),(53.1,-8.5,-1.7)]:
 D=np.array([(cos(radians(i)),sin(radians(i)),0)for i in range(360)]).T
 ds,_=nearest(prep({**native,**built,**added}),D)
 gaps=np.nonzero(~np.isfinite(ds))[0]
 print('360',at(origin),'gap',len(gaps),gaps[:20])
 assert not len(gaps),origin
print('PASS wc_s1 annex geometry')

