"""Offline test of transforms recorded by HallTest.cs, rendered XNB meshes and hall trigger volumes."""
from pathlib import Path
import math
import sys
import json
from collections import Counter, defaultdict
HERE=Path(__file__).parent
sys.path.insert(0,str(HERE.parent/'r11_controls'))
from survey import *
from math import cos,sin,radians,sqrt,tan
source=mesh("../output/geometry_obj/WizardCastle/wc_s2")
from math import cos,sin,radians
def ab(p):
 u,v,y=p
 c=cos(radians(35));s=sin(radians(35))
 return (u*c-v*s,u*s+v*c,y)
def inab(source):
 return {r:[[ab(p) for p in t] for t in ts] for r,ts in source.items()}
original=inab(source)

def transform(p,m):
 u,v,y=p
 xyz=[(u-v)/sqrt(2),y,(u+v)/sqrt(2),1]
 q=[sum(m[k+3*l]*xyz[l] for l in range(4)) for k in range(3)]
 assert all(m[12+k]<=q[k]<=m[15+k] for k in range(3)),(q,m[12:])
 return ab(uv(*q))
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

def coverage(rays,tt):
 return sum(bool(hits(tt,d)) for d in rays)
def fan(thetas,tilt):
 return [(cos(radians(theta)),sin(radians(theta)),tan(radians(phi))) for phi in tilt for theta in thetas]
walls={r:original[r] for r in (3,4,5,6,8,9,10,11,14,26,27,29,30,43)}
physical={r:v for r,v in added.items() if r in [143,109,111,114,127]}
for name in ['top']:
 cam=json.loads((HERE.parent/('r12_sword/live-7108/'+name+'-state.json')).read_text(encoding='utf-8-sig'))['camera']
 x,y,z=(cam['position'][k] for k in ('x','y','z'))
 origin=ab(uv(x,y,z))
 p=cam["pitch"]; a=radians(80)-cam["yaw"]
 ct=cos(a);st=sin(a);cp=cos(p);sp=sin(p)
 f=225/tan(cam["fov"]*.5)
 def direction(x,y):
  dx=(x-400)/f;dy=(225-y)/f
  return (ct*(cp-dy*sp)-st*dx,st*(cp-dy*sp)+ct*dx,sp+dy*cp)
 print('camera',at(origin))
 old=prep(walls)
 new=prep(added)
 for pt in [(410,116),(500,127),(540,90),(550,180),(600,90),(650,170),(700,205),(760,150),(790,60)]:
  direction3=direction(*pt)
  print(pt, 'native',hits(old,direction3)[:1],'added',hits(new,direction3)[:1])
 rays=[direction(x,y) for x in range(545,796,10) for y in range(50,227,10)]
 print('top right void rays',len(rays),'before',coverage(rays,old),'after',coverage(rays,new))
def misses(tt,rays):
 return [i for i,d in enumerate(rays) if not hits(tt,d)]
def arcs(seq):
 if not seq:return []
 a=b=seq[0]; out=[]
 for c in seq[1:]:
  if c==b+1:b=c
  else:out.append((a,b));a=b=c
 return out+[(a,b)]
for origin in [(7,6,1.76),(7.2,17.4,1.76),(7.2,24.3,1.76),(13.1,-.48,1.76),(.6,-5.7,1.76),(.6,-7.56,1.76),(1.2,-9.6,1.12),(14.6,-7.5,1.76)]:
 rays=fan(range(360),[0])
 mo=misses(prep(walls),rays)
 mn=misses(prep({**walls,**physical}),rays)
 print('360 at',origin,'before',len(mo),arcs(mo),'after',len(mn),arcs(mn))
for origin in [(6.6,15,1.7),(3.99,17.98,1.7),(9.30,17.95,1.7)]:
 h=hits(prep(added),(0,1,0))[0]
 assert h[-2]>=31.40999,h
 print('End of corridor',origin,h)
for a in [.05,.4,.7,1.,1.4,1.8,13.4,15.,17.1]:
 origin=(a,-5.0,1.65)
 h=hits(prep(added),(0,-1,0))
 assert not h or h[0][0]>5,h
print("Both stair mouths clear of wall copies")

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
dat=(HERE/'hall.txt').read_bytes()
ss=dat.decode('utf-16') if dat.startswith(b'\xff\xfe') else dat.decode('utf-8-sig')
nav=[[parse(m) for m in re.findall(r'\(([^)]*)\)',line)] for line in ss.splitlines() if line.startswith('nav ')]
loc={line.split()[1]:parse(re.search(r'\(([^)]*)\)',line)[1]) for line in ss.splitlines() if line.startswith('locator ')}
assert len(nav)==60 and len(loc)==52
walls2=[]
for r in [143,109,111,105,106]:
 for t in added[r]:
  for a,b in zip(t,t[1:]+t[:1]):
   if math.dist(a[:2],b[:2])>.01:
    walls2.append((a,b))
for index,t in enumerate(nav):
 for a,b in walls2:
  assert not contains2(a,t) and not contains2(b,t) and all(not crosses(a,b,c,d) for c,d in zip(t,t[1:]+t[:1])),(index,t,a,b)
print('Navmesh',len(nav),'triangles clear of added walls and base/shoulder trim')
spawn={k:v for k,v in loc.items() if k.startswith(('back','start','move','exit','poi_door'))}
print('Minimum horizontal clearance to spawn, move and exit locators')
for k,p in sorted(spawn.items()):
 print(k,round(min(dist(p,a,b) for a,b in walls2),3))
for k,p in sorted(loc.items()):
 if not k.startswith('back') or not k[4:].isdigit():continue
 origin=(p[0],p[1],p[2]+1.65)
 rays=fan(range(360),[0])
 mn=misses(prep({**walls,**physical}),rays)
 print('360 at spawn',k,origin,'after',len(mn),arcs(mn))

