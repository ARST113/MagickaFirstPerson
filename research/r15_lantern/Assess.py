"""Cross-check archived live camera views with the read-only local XNB export.
No screenshot editing or game interaction. Texture stats precede lighting and fog.
"""
from pathlib import Path
import math,sys,os,csv,hashlib
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/"r15_late"))
assert (root/'r15_late/Front.exe').is_file()
from scan import *
a=Scene("nh_s2")
np.set_printoptions(precision=5,suppress=True,linewidth=150)
u=a.u[9];t=a.t[9]
obj=(root.parent/'rebuild_all/output/geometry_obj/Niflheim/nh_s2.obj')
start=offset=0
raw=[]
faces0=[]
for ln in open(obj):
 if ln.startswith('o root_'):
  if offset==9:break
  offset=int(ln.split('_')[1])
 elif ln.startswith('v '):
  if offset==9:raw.append(tuple(map(float,ln.split()[1:4])))
  else:start+=1
 elif offset==9 and ln.startswith('f '):
  faces0.append([int(k.split('/')[0])-start-1 for k in ln.split()[1:]])
v=np.array(raw); ids=np.array(faces0)
assert len(v)==3194 and np.allclose(v[ids],t)
attr=np.zeros((len(v),8));attr[ids]=u
black=(attr[:,4:7]==0.).all(1); back=black[ids].all(1); panels=np.unique(ids[back])
def stone(index):
    path=levels/'Textures'/'Surface'/'Nature'/'Rock'/('stone0%d_0.xnb'%index)
    blob=subprocess.check_output([root/'r14_final/Color.exe',str(path)])
    k,w,h,size=struct.unpack_from('<4i',blob)
    assert size==len(blob)-16
    if size==w*h//2: mode=1,'DXT1'
    elif size==w*h: mode=3,'DXT5'
    else: raise ValueError(f'Native format {k}')
    return np.asarray(Image.frombytes("RGBA",(w,h),blob[16:],"bcn",mode),dtype=float)
textures=[stone(i)for i in [0,1]]
def sample(uv,idx):
    tex=textures[idx]
    x,y=((uv[...,2*idx:2*idx+2]%1)*tex.shape[1::-1]).astype(int).reshape(-1,2).T
    return tex[y,x].reshape(*uv.shape[:-1],4)

assert a.hash=='B97614D4C957FC30B1B0F6257DBFA636A46D1F22E169D8EBA93F79DACE0E87A6'
assert a.m[9][:5]==(24,48,32,1.,True)
assert len(panels)==128 and sum(back)==64 and sum(black)==362
assert len(np.unique(v[black],axis=0))==128
assert np.array_equal(np.unique(v[black],axis=0),np.unique(v[panels],axis=0))
assert not np.isin(ids[~back],panels).any() and not attr[black,7].any()
connected=np.unique(ids[black[ids].any(1)&~back])
edge_min=attr[connected[~black[connected]],4:7].min()
assert edge_min>.32
print('Darkest existing adjoining rim RGB',round(float(edge_min),5))
assert np.count_nonzero(black[ids].any(1))==298
faces2=np.flatnonzero(back).reshape(-1,2)
height=np.array([np.ptp(t[q,:,1]) for q in faces2])
assert sum(height>2)==11 and sum(height<2)==21
print('nh_s2 node 9 / 4081 triangles, 3194 vertices, stride 80, 2 UVs, native RGBA')
print('11 doors, 21 windows, 128 unique points, 362 zero-RGB vertices including seams')
print('64 rear + 234 inner rim triangles. Remaining 3783 triangles untouched.')
for tri in np.flatnonzero(back):
    for sl in [0,2]:
        triuv=u[tri,:,sl:sl+2]
        assert abs(np.linalg.det(triuv[:2]-triuv[2]))>.009
def tone(y):
    return .24-.038*y
shade=tone(v[:,1])
print('Expected gain from black, door/window rear min and max',np.round([shade[black].min(),shade[black].max()],5))
weights=np.random.default_rng(42).dirichlet(np.ones(3),size=2000)
for i in [0,1]:
    tex=sample(weights@u[back],i)
    y=weights@t[back,:,1].T
    lum=tex[:,:,:3]@[.2126,.7152,.0722]
    adjusted=lum*tone(y.T)
    print('stone0%d_0 preview only, layer in isolation, weighted 8-bit values before lighting'%i)
    for name,p in [('door',np.repeat(height>2,2)),('window',np.repeat(height<2,2))]:
        print(' ',name,'source range',np.percentile(lum[p],[5,50,95]).round(1),
              'after tint',np.percentile(adjusted[p],[5,50,95]).round(1))
        assert np.min(np.std(lum[p],axis=1))>3
        print('  minimum per-triangle source luma std',round(float(np.min(np.std(lum[p],axis=1))),2))
asset=root/'r13_run'/'live-28028'
mesh,roots,indices=a.mesh()
def view(k):
    state=json.loads((asset/f'cityQ{k}-state.json').read_text('utf-8-sig'))
    c=state['camera']
    assert c['render_active']
    vec=lambda d:np.array([d[x] for x in 'xyz'])
    eye=vec(c['position'])
    forward=vec(c['direction'])
    right=np.cross(forward,vec(c['up']));right/=np.linalg.norm(right)
    up=np.cross(right,forward)
    with Image.open(asset/f'cityQ{k}.png') as srcimg:
        rgb=np.asarray(srcimg.convert('RGB'))
    h,w=rgb.shape[:2]
    step=4
    x,y=np.meshgrid(np.arange(1,w,step),np.arange(1,h,step))
    x=x.flatten();y=y.flatten()
    rays=forward+(math.tan(c['fov']/2)*2/h)*((x+.5-w/2)[:,None]*right+(h/2-y-.5)[:,None]*up)
    org=eye+.15*rays
    dirs=rays/np.linalg.norm(rays,axis=1)[:,None]
    dist,hits=front.segments(mesh,org,dirs)
    keep=(hits>=0)&(roots[hits]==9)
    j=indices[hits[keep]]
    loc=org[keep]+dist[keep,None]*dirs[keep]
    bary=project(t[j],loc)
    y0=rgb[y[keep],x[keep]]@[.2126,.7152,.0722]
    rgb0=rgb[y[keep],x[keep]]
    direct=back[j]
    partial=black[ids[j]].any(1) & ~direct
    print('cityQ%-2d'%k,'rear samples',sum(direct),'inner rim',sum(partial),'visible rear IDs',sorted(set(j[direct].tolist())))
    if not direct.any():return
    print('  actual raw RGB=0',round(float((rgb0[direct].max(1)==0).mean()*100),1),
          '%, luma 25/50/75',np.percentile(y0[direct],[25,50,75]).round(1))
    # Front wall shading is for context only. Effects, weapons and HUD are left in the samples.
    if partial.any():
        tint=(u[j,:,4]*bary).sum(1)
        band=partial&(tint>.14)&(tint<.30)
        if band.any():print('  existing sides between .14 and .30 tint, actual Y25/50/75',np.percentile(y0[band],[25,50,75]).round(1))
    if k==5:
        assert set(j[direct].tolist())=={4079,4080}
        assert np.median(y0[direct])<1.0
    if k==11:
        assert set(j[direct].tolist())=={1853,1854}
        assert np.median(y0[direct])<1.0
for k in [3,4,5,11]:
    view(k)
print('PASS native geometry, UV areas, reference views and sample texture values')
