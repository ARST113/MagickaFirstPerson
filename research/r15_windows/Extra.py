from pathlib import Path
import numpy as np
import json, hashlib
root=Path(__file__).resolve().parents[1]
obj=root.parent/'rebuild_all/output/geometry_obj/Swamp/sw_s3.obj'
meta=json.loads(obj.with_suffix('.export.json').read_text(encoding='utf-8-sig'))
assert hashlib.sha256((root.parent.parent/'Content/Levels/Swamp/sw_s3.xnb').read_bytes()).hexdigest().upper()==meta['source_sha256']
def mesh(p):
    verts,tri,kind=[],[],[]
    for l in p.open(encoding='utf-8-sig'):
        if l.startswith('v '):verts.append([float(c)for c in l.split()[1:4]])
        if l.startswith('o '):name=l.split()[1]
        if l.startswith('f '):
            tri.append([int(q.split('/')[0])-1 for q in l.split()[1:4]])
            kind.append(name)
    return np.array(verts)[np.array(tri)],np.array(kind)

import csv,math
v,k=mesh(obj)
k=np.array([int(n.split('_')[1])for n in k])
ids=np.arange(len(k))-np.searchsorted(k,k)
c,s=np.cos(np.deg2rad(20)),np.sin(np.deg2rad(20))
rot=np.array([[c,0,-s],[0,1,0],[s,0,c]])
t=v@rot
pts={p[1]:np.array(p[2:5],float) for p in list(csv.reader(open(root/'r13_map/sw_s3.tsv',encoding='utf-8-sig'),delimiter='\t'))[1:]}
def bounds(q):
    d=np.asarray(q).reshape((-1,3))
    return np.round([d.min(0),d.max(0)],3).tolist()
def rays(t,x,d):
    e1=t[:,1]-t[:,0];e2=t[:,2]-t[:,0]
    r=np.cross(d,e2)
    def dp(a,b):return np.sum(a*b,axis=1)
    det=dp(r,e1)
    with np.errstate(divide='ignore',invalid='ignore'):
        u=dp(x-t[:,0],r)/det
        w=np.cross(x-t[:,0],e1)
        z=dp(d,w)/det
        distance=dp(w,e2)/det
        good=(abs(det)>1e-8)&(u>=0)&(z>=0)&(u+z<=1)&(distance>0)
    return sorted([(round(float(distance[i]),4),i,det[i]>0) for i in np.where(good)[0]])

def calib(i):
    q=v[k==i].reshape(-1,3)
    xz=q[:,[0,2]]
    w,U=np.linalg.eigh(np.cov(xz.T))
    n=U[:,0]
    if n[0]>0:n=-n
    tan=np.array([-n[1],n[0]])
    b=np.c_[xz@n,q[:,1],xz@tan]
    lo=b.min(0);hi=b.max(0);mid=(lo+hi)*.5
    center=np.array([(n*mid[0]+tan*mid[2])[0],mid[1],(n*mid[0]+tan*mid[2])[1]])
    print('window',i,'center',center.round(6),'normal',n.round(8),'tangent',tan.round(8),'span',(.5*(hi-lo)).round(5),'Y range',lo[1],hi[1])
    print('depth samples',np.unique(b[:,0].round(3))[:12])
    return center,n,tan

q=t[k==7]
for a,p in enumerate(q):
    if a not in list(range(29,43))+list(range(60,73))+list(range(135,158)):continue
    print(a,' '.join('(%4.1f %4.1f %4.1f)'%tuple(z)for z in p))
