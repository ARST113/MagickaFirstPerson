"""Offline test of the outward and inward windings of sw_s4.
Reads existing r15_ch9 geometry exports. No use of game processes.
"""
import json, sys, re, hashlib, os
from pathlib import Path
sys.dont_write_bytecode=True
base=Path(__file__).parent.resolve()
os.chdir(base)
from make import digest, model
sys.path.insert(0,str(base.parent/'r15_ch9'))
from scan import Scene, front, np
a=Scene("sw_s4")
assert digest==a.hash and (base.parent/'r15_ch9/Front.exe').exists()
assert 'if(det>=-1e-12)' in (base.parent/'r15_ch9/Front.cs').read_text()
t,n,p=a.t,a.n,a.p
pts=[p[f"poi_locked{k}"] for k in range(3)]
trees=[10,11,9]
def check_patch():
    src=(base/'Proposed.cs').read_text()
    assert f'private const string SwampHuts = "{model}";' in src
    assert f'private const string SwampHutsDigest = "{digest}";' in src
    assert src.count('new SceneLayout("sw_s4",false,SwampHuts,SwampHutsDigest)')==1
    assert src.count('if (model == SwampHuts)')==1
    part=src.split('if (model == SwampHuts)')[1].split('return;')[0]
    assert 'scene.Indoors' in src and 'layout.Sha256' in src
    assert 'backOnly ? CullMode.CullClockwiseFace : CullMode.None' in src
    assert 'device.RenderState.CullMode = cull;' in src
    found=re.findall(r'Trees\[(\d+)\],new int\[\]\{0,(\d+)\},\s*Matrix.Identity,new BoundingBox\(new Vector3\(([-0-9,]+)\),new Vector3\(([-0-9,]+)\)\),true\).BackFaces\(\)',part)
    assert [int(r[0]) for r in found]==trees
    for root,num,lo,hi in found:
        root,num=int(root),int(num)
        assert np.all(t[root]>=np.fromstring(lo,sep=',')) and np.all(t[root]<=np.fromstring(hi,sep=','))
        assert a.r[root]['visible_in_game'] and len(t[root])==num==a.r[root]['primitive_count']
        assert a.r[root]['effect']=='RenderDeferredEffect'
        assert 'houses_swamp00_0' in str(a.r[root]['texture_refs'])
        assert a.m[root][3]==1 and not any(a.m[root][4:8]) and not a.m[root][10]
        assert a.r[root]['index_start']==0 and np.isfinite(a.u[root]).all()
    overlay=(base.parents[1]/'src/LevelGeometryOverlay.cs').read_text()
    assert 'active && mirrorEnabled && CastleDungeon.Matches' in overlay and 'RuntimeHooks.RenderActive' in overlay
    print('Original sw_s4 SHA256',a.hash)
    print('Three backface-only draws, identity transforms, native light, UV and index buffers, full bounds, FPS gate OK')
def screen(yaw,pitch,w=160,h=90):
    y,x=np.meshgrid(1-(np.arange(h)+.5)*2/h,(np.arange(w)+.5)*2/w-1,indexing='ij')
    d=front.fan([yaw],[pitch])[0];s=np.cross(d,[0,1,0]);s/=np.linalg.norm(s);up=np.cross(s,d)
    return (d+(s*x[...,None]*(w/h)+up*y[...,None])*np.tan(np.radians(39))).reshape(-1,3)
def recorded():
    live=base.parent/'r13_run/live-27432'
    rows=[]
    for f in sorted(live.glob('moorN*-state.json')):
        name=f.name[:-11]
        st=json.loads(f.read_text(encoding="utf-8-sig"))
        if st['scene']['scene_name']!='sw_s4':continue
        cam=st['camera']
        o=np.array([cam['position'][k] for k in 'xyz'])
        dist=np.linalg.norm(np.array(pts)[:,::2]-o[::2],axis=1)
        if min(dist)>4 or not cam['render_active']:continue
        assert abs(np.degrees(cam['fov'])-78)<.01
        yaw,pitch=np.degrees([cam["yaw"],cam["pitch"]])
        if name=="moorN9":
            rows.append(('moorN9p0',o,177,7,0)) # yaw and pitch confirmed by capture operator
            rows.append(('moorN9p2',o,yaw,pitch,0)) # last camera in this set
        else:rows.append((name,o,yaw,pitch,int(np.argmin(dist))))
    return rows
def view_tests():
    rows=recorded()
    rows+= [('door0up',np.array([7.218133,1.759001,-9.624335]),180,62,0),
            ('door1',np.array([54.816,1.759,4.02]),132,7,1),
            ('door2',np.array([77.516,1.759,-32.741]),-160,7,2),
            ('door2edge',np.array([79.3433,1.759,-33.3828]),-160,7,2)]
    print('Views 160x90 per pose. Miss means a ray past the corresponding hut, not an all-scene or black pixel count.')
    print('camera       tree yaw pitch    originalMiss  patchedMiss  closed   nearerDepth')
    result={}
    for i,k in enumerate(trees):
        poses=[row for row in rows if row[-1]==i]
        mesh=t[k]
        d=np.array([screen(yaw,pitch) for _,_,yaw,pitch,_ in poses])
        eye=np.array([o for _,o,*_ in poses])[:,None]
        org=eye+.15*d
        def cast(t):
            h,j=front.segments(t,org.reshape(-1,3),d.reshape(-1,3))
            return h.reshape(d.shape[:-1]),j.reshape(d.shape[:-1])
        hf,jf=cast(mesh)
        hb,jb=cast(mesh[:,::-1])
        for j,(tag,o,yaw,pitch,_) in enumerate(poses):
            before=np.sum(jf[j]<0)
            after=np.sum((jf[j]<0)&(jb[j]<0))
            closer=np.sum(hf[j]>hb[j]+.0001)
            assert after<=before
            result[tag]=(before,after,closer)
            print('%-12s %2d %4d %5d %13d %12d %7d %13d'%(tag,k,round(yaw),round(pitch),before,after,before-after,closer))
        if i==0:
            j=next(j for j,r in enumerate(poses)if r[0]=='moorN9p0')
            hit=front.segments(mesh,(eye[j]+.001*d[j]),d[j])[1]
            print('N9p0 original near .001 miss',np.sum(hit<0))
            assert np.sum(hit<0)>5500
    assert result['moorN9p0'][0]>5800 and result['moorN9p0'][1]==0
    assert result['moorN7']==result['moorN8']
    assert result['moorN7'][0]-result['moorN7'][1]>2600
    assert result['moorN9p2'][0]-result['moorN9p2'][1]>7000
    assert result['moorN10'][0]==result['moorN10'][1]
    assert result['door0up'][1]==0
    assert result['moorN17'][0]==result['moorN17'][1]
    print('PASS projected doorway checks, exterior N10 silhouette unchanged.')
if __name__=="__main__":
    check_patch()
    view_tests()
