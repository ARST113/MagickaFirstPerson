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

import subprocess,os,tempfile,re,xml.etree.ElementTree as ET
from PIL import Image
folder=Path(__file__).parent.resolve()
def frame(p,a,b):
    n=np.cross(a,b)
    return np.array([a,b,n/np.linalg.norm(n)])
def panels():
    text=(root.parent/'src/CastleMarsh.cs').read_text(encoding="utf-8-sig").split('private static Surface[] MonasteryRoom(')[1].split('return band.Pieces.ToArray();')[0]
    assert 'new MarshBand(scene,20,' in text
    parts=[]
    def numbers(r):return np.array([float(i.strip().strip('f'))for i in r.split(',')])
    for m in re.finditer(r'band\.(Source|Wall|Deck)\((.*?)\);',text,re.S):
        kind=m[1]
        if kind=='Source':
            node,start=map(int,m[2].split(',')[:2])
            p,a,b=(numbers(i)for i in re.findall(r'new Vector3\((.*?)\)',m[2]))
            donor=(t[k==node][start:start+2]-p)@np.linalg.inv(frame(p,a,b))
            continue
        if kind=='Deck':
            x,z,x2,z2,y,nx,ny=numbers(m[2])
            a=np.array([x2-x,0,0]);b=np.array([0,0,z2-z])
        else:
            x,z,x2,z2,y,y2,nx,ny=numbers(m[2])
            a=np.array([x2-x,0,z2-z]);b=np.array([0,y2-y,0])
        u,w=a/nx,b/ny
        for i in range(int(nx)):
            for j in range(int(ny)):
                p=np.array([x,y,z])+(i+i%2)*u+(j+j%2)*w
                parts.append((donor@frame(p,u*(-1)**i,w*(-1)**j)+p)@rot.T)
    assert len(parts)==91
    return np.vstack(parts)
extra=panels()
# The moving meshes stay in the native renderer. Check all 12 pose records and
# the associated scripts rather than baking either pane into the sky pass.
level=ET.parse(root.parent.parent/'Content/Levels/Swamp/sw_s3.xml')
assert level.findtext('Indoor')=='true' and level.find('SkyMap')is None
assert level.find('Clouds').get('Texture').endswith('Church_roof')
frames=list(csv.DictReader((root/'r15_ch9/parts.tsv').open(encoding='utf-8-sig'),delimiter='\t'))
for n in (1,2):
    key='window'+str(n)
    rows=[r for r in frames if r['model']=='sw_s3' and r['part'].split('@')[0]==key]
    assert len(rows)==6
    assert level.find(".//playAnimation[@name='%s']"%key)is not None
    assert level.find(".//startEffect[@name='effect_window_crash_%d']"%n)is not None
    assert level.find(".//factionPresent[@area='trigger_window%d']"%n)is not None
    print(key,'unchanged animation and effect, keys',len(rows))
assert meta['source_sha256']=='A4BA6360F3B843DD71B8441CD17304B793B5D4502BE188A5A497E6473743C044'
def load_window(key):
    pat=(folder/'Abbey.diff').read_text()
    row=next(x for x in pat.splitlines() if 'float '+key+' = AbbeyGap(' in x)
    return tuple(np.fromstring(s,sep=',')for s in re.findall(r'float[23]\((.*?)\)',row))
windows={18:load_window('west'),19:load_window('north')}
for i,win in windows.items():
    center,n,tan=calib(i)
    p,n,w=win
    def support(x):
        pts=x-p; tz=np.array([-n[1],n[0]])
        return np.c_[pts[:,[0,2]]@tz,pts[:,1]]
    rim=support(v[k==i].reshape(-1,3))
    assert np.all(np.abs(rim)<w)
    print('Mask centre',p,'half-width/height',w,'margin',np.round(w-np.abs(rim).max(0),3))
    names=['trigger_window1','spawn_window_left0','spawn_window_left1','spawn_window_left2']if i==18 else ['trigger_window2','spawn_window_right0']
    for name in names:
        ahead=(pts[name]-p)[[0,2]]@n
        assert ahead>0
        print(name,'m beyond opening',round(ahead,3))
def hitmask(eye,d,win):
    p,n,w=win
    q=p-eye;span=q[[0,2]]@n
    sl=d[:,[0,2]]@n
    dh=d*span-q*sl[:,None]
    offset=np.c_[dh[:,[0,2]]@np.array([-n[1],n[0]]),dh[:,1]]
    return (span>=0)&(sl>=.00001)&np.all(np.abs(offset)<=w*sl[:,None],axis=1)
def cast(mesh,e,d):
    e=np.asarray([e],float)
    send=np.array([len(mesh),len(e),len(d)],'i4').tobytes()+mesh.astype(float).tobytes()+e.tobytes()+d.astype(float).tobytes()
    data=subprocess.run([exe],input=send,stdout=subprocess.PIPE,check=True)
    return np.frombuffer(data.stdout,dtype=[('d','f4'),('f','i4')])['f']

def wallgap(eye,dirs):
    local=eye@rot
    ray=dirs@rot
    inv=np.where(ray>=0,1,-1)/np.maximum(abs(ray),.000001)
    a0=([-16.96,6.65,-18.25]-local)*inv
    a1=([-12.02,13.43,-10.36]-local)*inv
    enter=np.maximum(np.minimum(a0,a1).max(1),0)
    leave=np.maximum(a0,a1).min(1)
    return (dirs[:,1]>=0)&(leave>=enter)
row=next(x for x in (folder/'Abbey.diff').read_text().splitlines() if 'new int[]{' in x)
pairs=np.fromstring(row.split('{')[1].split('}')[0],sep=',',dtype=int).reshape((-1,2))
removed=np.concatenate([np.arange(i,i+n) for i,n in pairs])
skip=(k==7)&np.isin(ids,removed)
assert skip.sum()==len(removed) and np.all(t[skip,:,1].max(1)>7)
assert np.all(k[skip]==7) and not np.any((k==18)&skip) and not np.any((k==19)&skip)
print('Masked',len(removed),'of',len(v[k==7]),'untextured faces. No threshold faces.')
def targets(eye,dirs,over):
    base=v[~skip]if over else v
    tris=np.concatenate([base,base[:,::-1],extra,extra[:,::-1]])
    table=np.r_[np.where(~skip)[0] if over else np.arange(len(k))]
    table=np.r_[table,table,np.repeat(-2,len(extra)*2),-1]
    return table[cast(tris,eye,dirs)]
def captured(num):
    fn=root/f'r13_run/live-24320/churchL{num}'
    cam=json.loads(Path(str(fn).split('churchL')[0]+'churchL'+str(num).split('p')[0]+'-state.json').read_text(encoding="utf-8-sig"))['camera']
    def xyz(a):return np.array([a[z]for z in 'xyz'])
    eye=xyz(cam['position']);view=xyz(cam['direction'])
    if 'p' in str(num):
        yaw={'32p0':-93,'32p1':-140,'32p2':179,'30p3':-105}[num]
        a=math.radians(yaw);b=cam['pitch']
        view=np.array([math.sin(a)*math.cos(b),math.sin(b),math.cos(a)*math.cos(b)])
    right=np.cross(view,xyz(cam['up']));right/=np.linalg.norm(right)
    up=np.cross(right,view);up/=np.linalg.norm(up)
    pixels=np.array(Image.open(fn.with_suffix('.png')).convert('RGB'))
    h,w,_=pixels.shape;y,x=np.indices((h,w))
    tx=(x.ravel()+.5-.5*w)*2/h;ty=(.5*h-y.ravel()-.5)*2/h
    dirs=view+(tx[:,None]*right+ty[:,None]*up)*math.tan(.5*cam['fov'])
    dirs/=np.linalg.norm(dirs,axis=1,keepdims=True)
    black=pixels.reshape(-1,3).max(axis=1)<=8
    return eye,dirs[black]
def capture(num):
    eye,dirs=captured(num)
    windowMasks=np.asarray([hitmask(eye,dirs,windows[i]) for i in [18,19]])
    gap=wallgap(eye,dirs)
    active=windowMasks.any(0)|gap
    before=targets(eye,dirs,False)
    after=targets(eye,dirs,True)
    removedHere=(before>=0)&skip[before]
    assert np.all((before==after)|removedHere)
    outside=removedHere&~active
    still=(after>=0)&(k[after]==7)&active
    assert not outside.any() and not still.any() and np.sum(active&(after==-1))>750
    fmt=lambda m:dict(zip(*[q.tolist()for q in np.unique(m,return_counts=True)]))
    print('L',num,'affected',int(active.sum()),'open',int(((after==-1)&active).sum()),'added by mask',int(((after==-1)&active&(before!=-1)).sum()),'outliers',int(outside.sum()), 'remaining matte',fmt(ids[after[still]]))
    print('  west/north/gap mask and open',[(int(m.sum()),int((m&(after==-1)).sum()))for m in [*windowMasks,gap]],'outside',fmt(ids[before[outside]]))
    for key in [16,17]:
        center=v[k==key].reshape(-1,3).mean(0)
        d=(center-eye)[None,:]
        assert all(not hitmask(eye,d,w).any() for w in windows.values())
def combined(eyes,dirs,over):
    base=v[~skip]if over else v
    tris=np.concatenate([base,base[:,::-1],extra,extra[:,::-1]])
    table=np.r_[np.where(~skip)[0] if over else np.arange(len(k))]
    table=np.r_[table,table,np.repeat(-2,len(extra)*2),-1]
    send=np.array([len(tris),len(eyes),len(dirs)],'i4').tobytes()+tris.astype(float).tobytes()+eyes.astype(float).tobytes()+dirs.astype(float).tobytes()
    data=subprocess.run([exe],input=send,stdout=subprocess.PIPE,check=True)
    out=np.frombuffer(data.stdout,dtype=[('d','f4'),('f','i4')])['f']
    return table[out.reshape((len(eyes),len(dirs)))]
def global_check():
    a=np.load(root/'r15_ch9/sw_s3-scan.npz')
    eyes=a['eyes'];dirs=a['ds']
    before=combined(eyes,dirs,False)
    after=combined(eyes,dirs,True)
    removedHere=(before>=0)&skip[before]
    assert np.all((before==after)|removedHere)
    masks=np.array([[hitmask(eye,dirs,windows[j]) for j in [18,19]]+[wallgap(eye,dirs)] for eye in eyes])
    active=masks.any(1)
    outside=removedHere&~active
    still=(after>=0)&(k[after]==7)&active
    fmt=lambda m:dict(zip(*[q.tolist()for q in np.unique(m,return_counts=True)]))
    assert not outside.any() and not still.any()
    assert np.all((after!=-1)|active)
    assert np.min((masks&(after==-1)[:,None,:]).sum(axis=(0,2)))>200
    print('QA total',before.size,'camera positions',len(eyes),'directions',len(dirs))
    print('Outside masked sky',int(outside.sum()),fmt(ids[before[outside]]),'other geometry exposed',int((outside&(after!=-1)).sum()),'after',fmt(k[after[outside&(after>=0)]]))
    print('Remaining matte',int(still.sum()),fmt(ids[after[still]]))
    print('Removed inside',int((removedHere&active).sum()),'after',fmt(k[after[(removedHere&active)&(after>=0)]]))
    print('Empty before',int((before==-1).sum()),'after',int((after==-1).sum()),'with mask',int(((after==-1)&active).sum()))
    print('Open rays per window and gap',(masks&(after==-1)[:,None,:]).sum(axis=(0,2)))
    print('Outside samples', [(a,b,eyes[a].round(1).tolist(),dirs[b].round(2).tolist(),int(ids[before[a,b]]))for a,b in np.argwhere(outside).tolist()[:4]])
with tempfile.TemporaryDirectory(dir=folder,prefix='ray-') as td:
    exe=Path(td)/'Ray.exe'
    cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
    subprocess.run([cc,'/nologo','/optimize','/out:'+str(exe),root/'r15_ch9/Front.cs'],env=dict(os.environ,TMP=td,TEMP=td),check=True)
    global_check()
    for num in (11,12,'30p3',31,'32p0','32p1','32p2',37):capture(num)
