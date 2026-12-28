from pathlib import Path
import csv,math
D=Path(__file__).resolve().parent
M=D.parent/'r13_map'
import numpy as np
from collections import defaultdict
F=defaultdict(list);T=defaultdict(list)
for r in (D/'frames.tsv').read_text().splitlines():
 n,*f=r.split();F[n].append(list(map(float,f)))
for r in (D/'triangles.tsv').read_text().splitlines()[:-1]:
 n,*f=r.split();T[n].append(list(map(float,f)))
F={k:np.array(v) for k,v in F.items()}
T={k:np.array(v).reshape(-1,3,3) for k,v in T.items()}
def mat(f):
 x,y,z,w=f[4:8]
 a=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
 return np.diag(f[8:11])@a.T
def world(n,f):return T[n]@mat(f)+f[1:4]
def normal(tris):
 a,b,c=tris.transpose(1,0,2);v=np.cross(b-a,c-a);return v[:,1]/np.maximum(.00001,np.linalg.norm(v,axis=1))
def info(t):
 if len(t)==0:return 'empty'
 v=t.reshape(-1,3)
 return [len(t),np.round(v.min(0),1),np.round(v.max(0),1)]
def at(name,t):
 a=F[name]
 idx=min(len(a)-1,max(1,np.searchsorted(a[:,0],t)))
 l,r=a[idx-1],a[idx].copy()
 if l[4:8]@r[4:8]<0:r[4:8]*=-1
 f=l+(r-l)*np.clip((t-l[0])/(r[0]-l[0]),0,1)
 f[4:8]/=np.linalg.norm(f[4:8])
 return f
def grid(tris,origin=(-65,-229),lim=(8,-154),step=.2,yrange=(13,25)):
 a=tris[normal(tris)>.7]
 h=np.full((int((lim[1]-origin[1])/step)+1,int((lim[0]-origin[0])/step)+1),np.nan)
 x=np.arange(h.shape[1])*step+origin[0];z=np.arange(h.shape[0])*step+origin[1]
 for p in a:
  i=np.searchsorted(x,p[:,0].min());j=np.searchsorted(x,p[:,0].max(),side='right')
  k=np.searchsorted(z,p[:,2].min());l=np.searchsorted(z,p[:,2].max(),side='right')
  if i>=j or k>=l:continue
  u,v=p[1:]-p[0];det=u[0]*v[2]-u[2]*v[0];x0=x[None,i:j]-p[0,0];z0=z[k:l,None]-p[0,2]
  f=(x0*v[2]-z0*v[0])/det;g=(u[0]*z0-u[2]*x0)/det;y=p[0,1]+f*u[1]+g*v[1]
  ok=(f>=-1e-6)&(g>=-1e-6)&(f+g<=1.00001)&(y>=yrange[0])&(y<=yrange[1])
  h[k:l,i:j][ok]=np.fmax(h[k:l,i:j][ok],y[ok])
 return x,z,h

def sample(t,points):
 tris=t[normal(t)>.7]
 low=points.min(axis=0);high=points.max(axis=0)
 tris=tris[((tris[:,:,[0,2]].max(axis=1)>=low)&(tris[:,:,[0,2]].min(axis=1)<=high)).all(1)]
 if not len(tris):return np.full(len(points),np.nan)
 p,b,c=tris.transpose(1,0,2);u=b-p;v=c-p;det=u[:,0]*v[:,2]-u[:,2]*v[:,0]
 dx=points[:,[0]]-p[:,0];dz=points[:,[1]]-p[:,2]
 f=(dx*v[:,2]-dz*v[:,0])/det;g=(u[:,0]*dz-u[:,2]*dx)/det;y=p[:,1]+f*u[:,1]+g*v[:,1]
 ok=(f>=-1e-6)&(g>=-1e-6)&(f+g<=1.00001)
 h=np.max(np.where(ok,y,-np.inf),axis=1)
 return np.where(np.isfinite(h),h,np.nan)
static=np.concatenate([t for n,t in T.items() if n.startswith('static')])
def approx(t,name):
 if name=='s':return static
 n='island'+str(name);return world(n,at(n,t))
def seam(n0,n1,p,q,t):
 p=np.array(p);q=np.array(q)
 vec=q-p;length=np.linalg.norm(vec);side=np.array([-vec[1],vec[0]])/length
 points=np.concatenate([np.linspace(p+side*d,q+side*d,101) for d in (-.6,0,.6)])
 a=sample(approx(t,n0),points).reshape(-1,101);b=sample(approx(t,n1),points).reshape(-1,101)
 # Positive gap between final supporting sample from first and first support from second
 vals=[]
 for i,j in zip(a,b):
  i0=np.flatnonzero(np.isfinite(i));j0=np.flatnonzero(np.isfinite(j))
  if not len(i0) or not len(j0):return np.array([100.,100.,100.])
  vals.append([(j0[0]-i0[-1])*length/100,j[j0[0]]-i[i0[-1]],len(i0)+len(j0)])
 return np.array(vals).max(0)
crossings=[('s',1,(-16,-178.4),(-10,-183)),(1,2,(-25,-196),(-32,-201)),(2,'s',(-46,-214),(-52,-221))]


def interior(p,name):
 r={r["name"]:r for r in csv.DictReader(open(M/"ew_s2.tsv"),delimiter='\t')}[name]
 def vec(k):return np.array([float(r[k+"_"+i]) for i in "xyz"])
 return np.linalg.solve(np.array([vec(k) for k in "uvw"]).T,np.array(p)-vec('base'))

assert len([n for n in T if n.startswith('island')])==6
for n,p in [(0,(-12,-98)),(3,(20,-299)),(4,(-55,-411))]:
 f=F['island'+str(n)][0];g=F['island'+str(n)][-1]
 y=sample(approx(0,n),np.array([p]))[0]
 point=np.array([p[0],y+1,p[1]])
 inside=interior(point,'trigger_isle'+str(n));outside=interior(point,'checkbox_isle'+str(n))
 assert np.all((inside>.05)&(inside<.95)) and np.any((outside<0)|(outside>1))
 end=(point-f[1:4])@np.linalg.inv(mat(f))@mat(g)+g[1:4]
 print(f'Island {n} start XYZ {point.round(2)} in trigger, outside checkbox. If stationary until {g[0]:.3f}s => {end.round(2)}')
for args,(start,stop),early in zip(crossings,[(10.5,14.5),(20.5,23.5),(40,41.66)],[8,19,37]):
 rows=np.array([seam(*args,t)[:2] for t in np.linspace(start,stop,25)])
 old=seam(*args,early)
 angle=math.degrees(math.atan2(args[3][0]-args[2][0],args[3][1]-args[2][1]))
 print(f'{args} yaw {angle:.1f} window {start}..{stop}: max sampled gap {rows[:,0].max():.2f}, max height step {rows[:,1].max():.2f}; early {early}s gap {old[0]:.2f}')
 assert old[0]>1 and rows[:,0].max()<=.001 and rows[:,1].max()<0
# At final berth, island 2 must pass through trigger_island2 while occupied.
f=at('island2',21);g=F['island2'][-1]
p=np.array([-34,16.68857,-203])
end=(p-f[1:4])@np.linalg.inv(mat(f))@mat(g)+g[1:4]
loc=interior(end,'trigger_island2')
assert np.all((loc>0)&(loc<1))
print('Island 2 end in stop trigger',end.round(2),loc.round(3))
# Confirm support on the three activation approaches.
for n in ('checkpoint_activate0','checkpoint_activate1','poi_moose'):
 r=next(r for r in csv.DictReader(open(M/'ew_s2.tsv'),delimiter='\t') if r['name']==n)
 radius=float(r['radius']);pt=np.array([float(r['x']),float(r['z'])])
 ring=np.linspace(0,2*np.pi,36,endpoint=False);ps=pt+np.stack([np.sin(ring),np.cos(ring)],1)*(radius-.5)
 h=sample(static,ps);valid=np.where(np.abs(h+1-float(r['y']))<1.6)[0]
 assert len(valid)>0
 print(n,'radius',radius,'supported approach count',len(valid),'of 36; example',ps[valid[0]].round(2))
print('PASS: offline support sampling, not physics simulation')
