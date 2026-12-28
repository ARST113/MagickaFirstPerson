"""Replay the actual merged matrices, including MarketExitHouses, at the market."""
from pathlib import Path
import numpy as np
import io,sys
here=Path(__file__).parent.resolve()
sys.path.insert(0,str(here.parent/'r13_havsea'))
from StreetReport import scene, raster
tris,nav,c,m=scene(3)
cols=(here/'combined.txt').read_text().split('scene=havindr_s3\n')[1].split('scene=')[0]
rows=np.loadtxt(io.StringIO(cols))
parts=[np.concatenate([ts for i,ts in tris.items() if i<35])]
extra=[];ends=[]
for row in rows:
 r,s,n=row[:3].astype(int)
 tr=row[3:15].reshape(4,3)
 chunk=tris[r][s:s+n]@tr[:3]+tr[3]
 (ends if r in [14,17]else extra).append(chunk)
assert len(ends)==3
extra=np.concatenate(extra)
def overlap(left,right):
 lo=left.min((0,1));hi=left.max((0,1))
 mask=(right.min(1)<=hi).all(1)&(right.max(1)>=lo).all(1)
 return int(mask.sum())
for i,e in enumerate(ends):
 print('Exit',i,'possible overlaps with previous additions',overlap(e,extra))
 assert not overlap(e,extra)
 assert e[:,:,0].min()>nav[:,:,0].max()
base=parts[0];partial=np.concatenate([base,extra]);full=np.concatenate([partial]+ends)
print('Original',len(base),'triangles. Additions before MarketExitHouses',len(extra),'triangles. With MarketExitHouses',len(full)-len(base))
for k in ['havWayOutM3','havWayOutM4','havWarlockM13','havMarketSpeechM','havWarlockM','havMarketFightM6']:
 capture=c[k]
 r0,r1,r2=[raster(mesh,*capture,160,90) for mesh in [base,partial,full]]
 cut=np.s_[34:54,36:124]
 print(k,'sky or void in 1760 samples',*(int(np.sum(ri[cut]<0))for ri in (r0,r1,r2)),'last houses visible pixels',int(np.sum(r2[cut]>=len(partial))))
 assert np.all((r2>=0)|(r1<0)) and np.all((r1>=0)|(r0<0))
 if k=='havWayOutM4':assert (r2[39:43,71:91]>=0).all()
print('OK. Static geometry. Sky can still be visible above the roofs.')

