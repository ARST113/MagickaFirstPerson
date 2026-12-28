"""Offline test of transforms recorded by FurnaceTest.cs, exported XNB triangles, navmesh and recorded views."""
from pathlib import Path
import math
import sys
import json
from collections import Counter, defaultdict
HERE=Path(__file__).parent
sys.path.insert(0,str(HERE.parent/'r11_controls'))
from survey import *
from math import cos,sin,radians,sqrt,tan
source=mesh("../output/geometry_obj/WizardCastle/wc_s3")
import csv
import numpy as np
from PIL import Image
vis=HERE.parent/'r13_run/live-26764'
nav=[[uv(*(float(r[k+c]) for c in 'xyz')) for k in 'abc']for r in csv.DictReader(open(HERE/'furn-nav.tsv',encoding='utf-8-sig'),delimiter='\t')]
points=list(csv.DictReader(open(HERE/'furn.tsv',encoding='utf-8-sig'),delimiter='\t'))
metadata={r['id']:r for r in json.load(open(src/'../output/geometry_obj/WizardCastle/wc_s3.export.json'))['roots']}
for r in (43,):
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
for r in [143]:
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
 if not p['name'].startswith(('furnace_','trigger_room7')):continue
 center=uv(*(float(p[k])for k in 'xyz'))
 clearance=min(dist(center,a,b) for a,b in walls2)
 print(p['name'],at(center),'nearest wall distance',round(clearance,2))
 assert clearance>.70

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

black={20:[source[20][i]for i in [*range(132,140),294,295,*range(326,330)]]}
step=1
for name in ['cellarCooler','ovenLeft']:
 cam=json.loads((vis/(name+'-state.json')).read_text(encoding="utf-8-sig"))["camera"]
 x,y,z=(cam["position"][k] for k in ("x","y","z"))
 origin=uv(x,y,z)
 p=cam["pitch"]; a=radians(45)-cam["yaw"]
 ct=cos(a);st=sin(a);cp=cos(p);sp=sin(p)
 f=225/tan(cam["fov"]*.5)
 frame=np.asarray(Image.open(vis/(name+'.png')).convert('RGB'))
 assert frame.shape==(450,800,3)
 # Exclude dialogue letterboxing, HUD, hands, thin black outlines.
 sy=slice(0,365,step)
 sx=slice(45,253,step) if name=='cellarCooler' else slice(440,580,step)
 y,x=np.nonzero(np.max(frame[sy,sx],axis=2)==0)
 y=y*sy.step+sy.start;x=x*sx.step+sx.start
 dx=(x+.5-400)/f;dy=(225-y-.5)/f
 D=np.array((ct*(cp-dy*sp)-st*dx,st*(cp-dy*sp)+ct*dx,sp+dy*cp))
 new,r=nearest(prep(added),D)
 blk,_=nearest(prep(black),D)
 miss=np.where(np.isfinite(blk)&(~np.isfinite(new)|(new>blk+.001)))[0]
 matched=int(np.count_nonzero(np.isfinite(blk)))
 assert matched>30000
 print(name,at(origin),'black backing samples',matched,'covered',matched-len(miss),'missed',len(miss))
 assert len(x)>0,name
 if len(miss):
  print('miss xy',[(int(x[i]),int(y[i]),int(r[i]),round(float(blk[i]),1)) for i in miss[:7]])
 assert not len(miss)
for v0,v1 in [(-34.505,-30.88),(-27.67,-23.97),(-20.728,-17.110)]:
 for v in np.arange(v0+.05,v1-.05,.01):
  origin=(-74.99,v,1.76)
  assert not hits(prep(added),(1,0,0)),origin
 print('Open mouth',v0,v1)
# The new triangles must be disjoint from the generator pit, including in projection.
for tri in added[143]:
 assert min(p[1] for p in tri)>-36. and max(p[0]for p in tri)<-70.7,tri
native={43:[t for t in source[43] if min(p[1]for p in t)<-13 and max(p[1]for p in t)>-38 and min(p[0]for p in t)<-70 and max(p[0]for p in t)>-79]}
D=np.array([(cos(radians(i*.05)),sin(radians(i*.05)),0) for i in range(7200)]).T
for origin in [(-73.94,-19.08,1.76),(-73.94,-32.8,1.76),(-74.4,-32.8,1.76),(-71.,-31.2,1.76),(-71.,-33.8,1.76),(-72.7,-35.,1.76),(-73.,-16.5,1.76)]:
 blk,_=nearest(prep(black),D)
 pre,_=nearest(prep(native),D)
 post,_=nearest(prep({**native,**added}),D)
 exposed=np.where(np.isfinite(blk)&(blk<post))[0]
 print('At',at(origin),'black jambs visible',np.count_nonzero(blk<pre),'->',len(exposed))
 assert not len(exposed),origin
print('PASS wc_s3 furnace jambs')

