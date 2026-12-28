from pathlib import Path
import sys, json, math
here=Path(__file__).resolve().parent
r=here.parent
sys.path.insert(0,str(r/'r15_ch9'))
from data import model,tx,box,static
from extract import read
import numpy as np
np.set_printoptions(precision=5,suppress=True,linewidth=150)
t,nav,pts,roots,tree,digest=model('sw_s4')
m,u,phys=read('sw_s4')
import csv
with (r/'r15_interact/on-interact.tsv').open(encoding='utf-8-sig') as f:
 doors={d['locator']:d for d in csv.DictReader(f,delimiter='\t')if d['scene']=='sw_s4'}
def exact(q):
 k='poi_locked'+str(q)
 a=doors[k]
 p=np.array([float(a[c])for c in 'xyz'])
 assert np.linalg.norm(pts[k]-p)<.0001 and a['kind']=='Examine' and float(a['radius'])==1 and a['initially_disabled']=='0'
 assert tree.find(".//OnInteract[@locator='%s']/startDialog"%k).get('dialog')=='locked'
 return p
poi=exact(1)
assert digest=='6419E844D6E58EB963E00953453D1E49CE381DB17465EE728FA4E78596B4B147'
def vec(v):return np.array([v[d]for d in 'xyz'])
def capture(n):
 s=json.loads((r/f'r13_run/live-27432/moorN{n}-state.json').read_text(encoding="utf-8-sig"))
 return vec(s['player']['position']),vec(s['camera']['position']),vec(s['camera']['direction'])
def near(ts,p,d):
 return np.flatnonzero((((ts.min(1)-p)<=d)&((ts.max(1)-p)>=-d)).all(1))
def normals(ts):
 a,b,c=ts.transpose(1,0,2);v=np.cross(b-a,c-a);return v/np.maximum(np.linalg.norm(v,axis=1)[:,None],1e-8)

print('sw_s4 XNB',digest)
np.set_printoptions(precision=9)
for i,index in enumerate((2414,2368,2484)):
    origin=exact(i)
    pair=phys[6][index:index+2]
    n=normals(pair)[0]
    assert np.allclose(n,normals(pair)[1]) and abs(n[1])<1e-8
    v=pair[0,0]
    depth=(v-origin)@n
    projection=origin+n*depth
    tangent=np.cross([0,1,0],n)
    edge=(pair-projection)@tangent
    assert edge.min()<0<edge.max() and pair[:,:,1].min()<projection[1]<pair[:,:,1].max()
    print('Door',i,'face',index,index+1,'normal',n,'depth',round(depth,7),'closest with 0.75 capsule',round(depth+.75,7))
    assert (depth+.75>1)==(i==1)
    if i==1:
        print('plane vertex',v,'locator',origin,'projection',projection,'distance to edges',round(-edge.min(),5),round(edge.max(),5))
        assert np.allclose(v,[55.92835,-.30388,4.13141],atol=.00001,rtol=0)
        assert np.allclose(n,[-.74125,0,.67123],atol=.00001,rtol=0)
        approx=poi+np.array([-.74125,0,.67123])*np.dot(np.array([55.92835,0,4.13141])-poi,[-.74125,0,.67123])
        assert np.linalg.norm(projection-approx)<.00002
        shoe=projection
        norm=n
        for tri in pair: print('   ',tri.ravel())
print('N  dXZ-original dXZ-projected dRay-original dRay-projected dPlane')
for i in range(13,24):
    foot,eye,dirn=capture(i)
    def distance(q):
        v=q-eye
        return np.linalg.norm(v-np.clip(v@dirn,0.,100.)*dirn)
    original,projected=(np.linalg.norm((q-foot)[::2])for q in (poi,shoe))
    d,e=distance(poi),distance(shoe)
    gap=(foot-shoe)@norm
    print(i,*[format(x,'.6f')for x in [original,projected,d,e,gap]])
    assert original>1
    assert (d<=1 and projected<=1)==(i in (17,21))
    assert (d<=1)==(i in (17,18,21))
    if i in (16,17,18,19,21,22):assert abs(gap-.75)<.0011
    if i in (13,16):assert e<1 and d>1
print('PASS no need to change ray selection, door remains unavailable from N18')
