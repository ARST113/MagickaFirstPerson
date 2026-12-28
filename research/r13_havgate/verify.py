from pathlib import Path
import numpy as np, json, math, sys
root=Path(__file__).resolve().parent
live=root.parent/'r13_run/live-18296'
meshes={}
log=(root/'h1.log').read_text()
for j in range(73):
    p=root/f'h1.{j}'
    ind=np.fromfile(str(p)+'.ib',dtype='<u2').astype('i4').reshape(-1,3)
    raw=np.fromfile(str(p)+'.vb',dtype='<f4')
    stride=raw.size/(ind.max()+1)
    if not stride.is_integer() or stride>32: 
        stride={37:16,49:11}.get(j,20 if f'layout {j} 0 68 2 6 1' in log else 15)
        if raw.size%stride: print('bad',j,stride); continue
    verts=raw.reshape(-1,int(stride))
    meshes[j]=(verts,ind)
def cam(name):
    c=json.loads((live/(name+'-state.json')).read_text(encoding='utf-8-sig'))['camera']
    o=np.array(list(c['position'].values()))
    f=np.array(list(c['direction'].values()))
    r=np.cross(f,[0,1,0]);r/=np.linalg.norm(r)
    u=np.cross(r,f)
    b=np.stack([r,u,f])
    scale=225/math.tan(c['fov']/2)
    return o,b,scale
def project(name,v):
    o,b,s=cam(name)
    vv=(v-o)@b.T
    return vv[...,:2]/vv[...,2:3]*[s,-s]+[400,225]
def rays(name,x,y):
    o,b,s=cam(name)
    d=np.array([(x-400)/s,(225-y)/s,1])@b
    hits=[]
    for j,(verts,ind) in meshes.items():
        a,b,c=verts[ind,:3].transpose(1,0,2)
        e=b-a;g=c-a;q=o-a
        h=np.cross(d,g);det=np.sum(e*h,axis=1)
        safe=np.abs(det)>1e-6;det[~safe]=1
        U=np.sum(q*h,axis=1)/det;V=np.cross(q,e)@d/det;T=np.sum(g*np.cross(q,e),axis=1)/det
        for k in np.flatnonzero(safe&(T>0)&(U>=0)&(V>=0)&(U+V<=1)): hits.append((round(float(T[k]),3),j,int(k),np.round(o+T[k]*d,3).tolist()))
    return sorted(hits)
theta=math.radians(10);C=math.cos(theta);S=math.sin(theta);B=np.array([[C,0,S],[0,1,0],[-S,0,C]])
def edges(v):return np.round(np.stack((v.min(0),v.max(0))),3)
V,i=meshes[71];V=V[:,:3].astype('f8')@B.T
P=V[i];T=P.mean(1)
def spans(mask):
 a=np.flatnonzero(np.diff(np.r_[False,mask,False])).reshape(-1,2)
 return [(int(x),int(y-x)) for x,y in a]
def blocks(mask):
 for a,m in spans(mask):print(a,m,*edges(P[a:a+m].reshape(-1,3)))
import csv
mapf=root.parent/'r13_map'
points={r['name']:np.array([float(r[k]) for k in 'xyz']) for r in csv.DictReader(open(mapf/'havindr_s1.tsv'),delimiter='\t')}
nav=np.array([list(map(float,row[1:])) for row in list(csv.reader(open(mapf/'havindr_s1-nav.tsv'),delimiter='\t'))[1:]]).reshape(-1,3)
z=math.radians(39)
R=np.array([[math.cos(z),0,math.sin(z)],[0,1,0],[-math.sin(z),0,math.cos(z)]])
A=np.array([47.,0.,-115.])
def loc(w):return (w-A)@R
def glob(x):return x@R.T+A
def tri(j):return meshes[j][0][meshes[j][1],:3].astype('f8')

def rot(a):
 y=np.deg2rad(a); c=np.cos(y);s=np.sin(y)
 return np.array([[c,0,s],[0,1,0],[-s,0,c]])
from PIL import Image
def raster(n,tris,depth=False):
 o,b,s=cam(n); dst=np.full((450,800),np.inf)
 for v in ((tris-o)@b.T):
    if v[:,2].min()<=0:continue
    xy=v[:,:2]/v[:,2:]*[s,-s]+[400,225]
    lx,ly=np.maximum(np.floor(xy.min(0)).astype(int),[0,0]);rx,ry=np.minimum(np.ceil(xy.max(0)).astype(int),[800,450])
    if lx>=rx or ly>=ry:continue
    x0,y0=xy[0];(u,j),(w,k)=xy[1:]-xy[0]; det=u*k-j*w
    if abs(det)<1e-8:continue
    x,y=np.meshgrid(np.arange(lx,rx)+.5-x0,np.arange(ly,ry)+.5-y0)
    a=(x*k-y*w)/det;c=(y*u-x*j)/det
    src=np.where((a>=0)&(c>=0)&(a+c<=1),1/((1-a-c)/v[0,2]+a/v[1,2]+c/v[2,2]),np.inf)
    block=dst[ly:ry,lx:rx];np.minimum(src,block,out=block)
 return dst
sl=P[2331:2850].copy()
ext=sl+[15,0,0]
turn=sl[:,:,[2,1,0]]*[1,1,-1]+[82.6,0,-25.3]
native=meshes[35][0][meshes[35][1],:3]
def gateCheck():
 print("ext",*edges(ext.reshape(-1,3)@B),"return",*edges(turn.reshape(-1,3)@B))
 for n in ('havGateSideK','havGateRightK','havGuardK','havRightRearK'):
    rgb=np.asarray(Image.open(live/(n+'.png')))[:,:,:3]
    black=(rgb.max(2)<6)
    mask=raster(n,native)
    sky=np.isfinite(mask)
    new=raster(n,ext@B)
    old=raster(n,P[1684:2850]@B)
    ret=raster(n,turn@B)
    bad=(mask<np.minimum(old,new))
    print(n,'projected black',np.sum(sky&black),'remaining seen', np.sum(bad&black),'uncovered',bad.sum(),'return',np.sum(ret<np.minimum(old,new)), 'center',ret[225,400])
    if np.any(bad):print('bad X,Y',*edges(np.argwhere(bad)[:,::-1]))
houses=[(20,-49,10.5,-11.05,-.25),(21,-59,17.55,1.15,-.6),(23,-49,8.5,12.85,-.35),(25,16,-5.2,16.75,-.25)]
roads={28:[0,2,13,2,27,2,41,2,82,2],32:[0,2,56,2,90,2,123,2],33:[28,2,56,2,68,2,110,2]}
def placements():
 for j,ang,u,v,dy in houses:
    P=tri(j)@rot(ang)
    m=loc(P.reshape(-1,3))
    center=(m.min(0)+m.max(0))/2; center[1]=0
    delta=(np.array([u,dy,v])-center)@R.T
    yield j,ang,delta,P+delta
 for j,sp in roads.items():
    delta=np.array([9.85,-.06,0.])@R.T
    P=np.concatenate([tri(j)[k:k+l] for k,l in zip(sp[::2],sp[1::2])])
    yield j,0,delta,P+delta
def test():
 import hashlib
 xnb=root.parents[2]/'Content/Levels/Havindr/havindr_s1.xnb'
 assert hashlib.sha256(xnb.read_bytes()).hexdigest().upper()=='0CC1FE202B7CBB954F09DEEC0F92939C7AA9C1563B834BEBC40600430489C207'
 assert len(meshes)==73
 cfg=list(placements())
 gateFaces=[ext@B,turn@B]
 bounds=[([44,-2,-42],[61,14,-35]),([41,-2,-57],[48,14,-40])]
 for g,(lo,hi) in zip(gateFaces,bounds):
    assert (g>=lo).all() and (g<=hi).all() and len(g)==519
 assert (nav@B.T)[:,0].max()<min(ext[:,:,0].min(),turn[:,:,0].min())
 navEnd=loc(nav)[:,0].max()
 print('Nav limit on street axis',navEnd)
 street=(root/'street.cs').read_text()
 for j,angle,delta,p in cfg:
    b0,b1=([40,-3,-139],[71,13,-90]) if j<28 else ([23,-2,-142],[80,-1,-95])
    assert (p>=b0).all() and (p<=b1).all()
    assert loc(p.reshape(-1,3))[:,0].min()>navEnd+7
    span=roads.get(j,[0,len(p)])
    assert sum(span[1::2])==len(p)
    assert 'Trees['+str(j)+'],new int[]{'+','.join(map(str,span))+'}' in street
    print('root',j,'faces',len(p),'offset',np.round(delta,6),'XNA yaw',-angle,'native ground checked')
 allFaces=np.concatenate(gateFaces+[p for _,_,_,p in cfg])
 a,b,c=allFaces.transpose(1,0,2);e=b-a;g=c-a
 checks=0
 def clear(o,d):
    nonlocal checks
    q=o-a;h=np.cross(d,g);det=np.sum(e*h,axis=1)
    safe=np.abs(det)>1e-6;det[~safe]=1
    U=np.sum(q*h,axis=1)/det;V=np.cross(q,e)@d/det;T=np.sum(g*np.cross(q,e),axis=1)/det
    assert not np.any(safe&(T>0)&(T<=1)&(U>=0)&(V>=0)&(U+V<=1)),(o,o+d)
    checks+=1
 def ray(n,target):
    o=cam(n)[0];clear(o,target-o)
 for n in ('havStreetK','havGuardLineK','havGuardTalkK','havInnDoorK'):
    for actor in ['captain']+['soldier'+str(k) for k in range(10)]:
        for t in (0,.5,1):
            p=points['spawn_'+actor]*(1-t)+points['move_'+actor]*t
            for y in (-.48,0,1.2):
                ray(n,p+[0,y,0])
    for key in ('hv_door01','trigger_exit','camera_inn','trigger_inn'):ray(n,points[key])
 for n in ('havGateSideK','havGateRightK','havOpenK','havRightRearK','havBackK','havInsideK','havTornadoK'):
    for key in ('hv_gate01','trigger_gate','spawn_item1','spawn_guard_gate0','spawn_guard_gate1'):
        ray(n,points[key])
 print('Clear sightline samples to actors, gate, inn and Tornado (spawn_item1)',checks)
 for n,l,r,y0,y1 in (('havGuardLineK',378,475,176,208),('havStreetK',467,536,192,218),('havGuardTalkK',256,565,185,225)):
    z=np.minimum.reduce([raster(n,p) for j,ang,d,p in cfg if j<28])
    cover=np.isfinite(z[y0:y1,l:r]).mean()
    print(n,'building coverage behind rank',round(100*cover,2),'%')
    assert cover>.95
 print('PASS. Static mesh projections only. No game execution or GPU test.')
gateCheck()
test()

