from pathlib import Path
import sys
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'r13_havsea'))
from StreetReport import scene, rotate, bounds, raster
t,nav,c,m=scene(3)
ts=[g for i,g in t.items() if i<35]
base=np.concatenate(ts)
copies=[]
for node,yaw,x,dy,z in [(17,185,223,-.34,-183.8),(17,8,229.9,-.34,-163.15),(14,71,242.8,-4.58,-174.45)]:
    assert t[node].shape[0]=={14:2355,17:2004}[node]
    ox,oz={17:(126.597,-141.475),14:(128.045,-198.067)}[node]
    tr=(t[node]-[ox,0,oz])@rotate(yaw)+[x,dy,z]
    assert tr[:,:,0].min()>nav[:,:,0].max()
    copies.append(tr)
    print(node, yaw, bounds(tr))
# Existing houses only extend beyond X=215 toward the north side.
assert t[32][t[32][:,:,2].min(axis=1)<-175,:,0].max()<copies[0][:,:,0].min()
assert t[32][:,:,0].max()<copies[1][:,:,0].min()
assert max(p[:,:,0].max() for p in copies[:2])<copies[-1][:,:,0].min()
full=np.concatenate([base]+copies)
for k in ['havWayOutM3','havWayOutM4','havWarlockM','havMarketFightM6']:
    r0=raster(base,*c[k],160,90)
    r1=raster(full,*c[k],160,90)
    cut=np.s_[34:54,36:124]
    print(k,'sky + void',np.sum(r0[cut]<0),'->',np.sum(r1[cut]<0),'new triangles',np.sum(r1[cut]>=len(base)))
    assert np.all((r1>=0)|(r0<0))
    if k=='havWayOutM4':

        assert (r1[39:43,71:91]>=0).all()
        print('\n'.join(''.join('.' if i<0 else '#' if i>=len(base) else '+' for i in row) for row in r1[31:52,30:130:2]))

