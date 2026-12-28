from pathlib import Path
import math,sys,numpy as np, json,csv,hashlib
folder=Path(__file__).resolve().parent
r=folder.parent
models=r.parent/'rebuild_all/output/geometry_obj/Havindr'
run=r/'r13_run/live-11468'
def scene(n):
    name=f'havindr_s{n}'
    metadata=json.loads((models/(name+'.export.json')).read_text(encoding="utf-8-sig"))
    assert metadata['source_sha256'].lower()==hashlib.sha256(((r.parents[1]/'Content/Levels/Havindr')/(name+'.xnb')).read_bytes()).hexdigest()
    vertices=[[0,0,0]];faces={}
    for line in open(models/(name+'.obj')):
        if line.startswith('o root_'):
            root=int(line.split('_')[1]);faces[root]=[]
        elif line.startswith('v '):vertices.append(list(map(float,line.split()[1:4])))
        elif line.startswith('f '):faces[root].append([int(k.split('/')[0])for k in line.split()[1:]])
    vv=np.array(vertices)
    triangles={k:vv[t] for k,t in faces.items() if t}
    nav=np.loadtxt(r/'r13_map'/(name+'-nav.tsv'),skiprows=1,usecols=range(1,10)).reshape(-1,3,3)
    cameras={}
    for file in run.glob('hav*-state.json'):
        state=json.loads(file.read_text(encoding='utf-8-sig'))
        if state.get('scene',{}).get('scene_name')!=name: continue
        cam=state['camera']
        cameras[file.name.split('-')[0]]=(np.array([cam['position'][axis] for axis in 'xyz']),np.array([cam['direction'][axis] for axis in 'xyz']),cam['fov'])
    return triangles,nav,cameras,metadata['roots']
def rotate(deg):
    a=math.radians(deg);c,s=math.cos(a),math.sin(a)
    return np.array([[c,0,-s],[0,1,0],[s,0,c]])
def bounds(ts):return np.round([ts.reshape(-1,3).min(0),ts.reshape(-1,3).max(0)],2).tolist()
def raster(ts,eye,d,fov,w=96,h=54):
    # Project onto a coarse perspective grid, clipping the triangles at the near plane.
    d=np.array(d,float)
    d=d/np.linalg.norm(d)
    rt=np.cross(d,[0,1,0]);rt/=np.linalg.norm(rt);up=np.cross(rt,d)
    camera=(ts-eye)@np.column_stack([rt,-up,d])
    front=camera[:,:,2]>.006
    ids=np.flatnonzero(front.all(axis=1))
    cam=camera[ids]
    extras=[];ei=[]
    for n in np.flatnonzero(front.any(axis=1)&~front.all(axis=1)):
        tri=camera[n]
        clip=[]
        for i in range(3):
            a=tri[i-1];b=tri[i]
            if front[n,i-1]!=front[n,i]:
                clip.append(a+(b-a)*((.006-a[2])/(b[2]-a[2])))
            if front[n,i]:clip.append(b)
        for i in range(2,len(clip)):
            extras.append([clip[0],clip[i-1],clip[i]])
            ei.append(n)
    if extras:cam=np.concatenate([cam,np.array(extras)]);ids=np.concatenate([ids,np.array(ei)])
    p=cam[:,:,:2]/cam[:,:,2:3]*(h/2)/np.tan(fov/2)+np.array([w/2-.5,h/2-.5])
    x0,z0=np.maximum(np.ceil(p.min(1)),0).T.astype(int)
    x1,z1=np.minimum(np.floor(p.max(1)),[w-1,h-1]).T.astype(int)
    valid=np.flatnonzero((x1>=x0)&(z1>=z0))
    wid=(x1-x0+1)[valid]
    spans=wid*(z1-z0+1)[valid]
    cell=np.repeat(np.arange(len(valid)),spans)
    offset=np.arange(len(cell))-np.repeat(np.cumsum(spans)-spans,spans)
    ti=valid[cell];xx=offset%wid[cell]+x0[ti];zz=offset//wid[cell]+z0[ti]
    signed=lambda a,b:a[:,0]*b[:,1]-a[:,1]*b[:,0]
    u,v=p[:,1]-p[:,0],p[:,2]-p[:,0]
    det=signed(u,v)[ti]
    delta=np.column_stack([xx,zz])-p[ti,0]
    with np.errstate(divide='ignore',invalid='ignore'):
        b=signed(delta,v[ti])/det;c=signed(u[ti],delta)/det
        a=1.-b-c
        iz=a/cam[ti,0,2]+b/cam[ti,1,2]+c/cam[ti,2,2]
    ok=(b>=-1e-6)&(c>=-1e-6)&(a>=-1e-6)&(iz>0)
    idx=zz[ok]*w+xx[ok];depth=np.zeros(w*h)
    np.maximum.at(depth,idx,iz[ok])
    best=depth[idx]==iz[ok]
    result=np.full(w*h,-1,dtype=int)
    result[idx[best]]=ids[ti[ok][best]]
    return result.reshape(h,w)
def build(ts,meta,folder=folder,n=3):
    rows=np.loadtxt(folder/('street-matrix.tsv' if n==3 else 'block-matrix.tsv'))
    earlier=np.loadtxt(folder.parent/'r13_havwalls'/('matrix3market.txt' if n==3 else 'matrix4.txt'))
    assert np.array_equal(rows[:len(earlier)],earlier)
    extra=[]
    base=[]
    ids=[]
    for i,mat in enumerate(rows):
        node,j,count=mat[:3].astype(int)
        root=meta[node]
        assert root['index_start']==0 and root['visible_in_game'] and root['effect']=='RenderDeferredEffect'
        assert j+count<=len(ts[node])
        m=mat[3:15].reshape(4,3)
        new=ts[node][j:j+count]@m[:3]+m[3]
        assert (new>=mat[15:18]).all() and (new<=mat[18:]).all(), (node,bounds(new),mat[15:])
        if i<len(earlier):base.append(new)
        else:
            extra.append(new)
            ids.extend([node]*len(new))
    return np.concatenate([*ts.values(),*base]),np.concatenate(extra),np.array(ids)
def render(base,extras,ids,cam,w=160,h=90):
    view=raster(np.concatenate([base,extras]),*cam,w,h)
    v0=raster(base,*cam,w,h)
    add=np.where(view>=len(base),ids[np.clip(view-len(base),0,len(ids)-1)],-1)
    d=cam[1]
    rb=np.cross(d,[0,1,0]);rb/=np.linalg.norm(rb)
    ub=np.cross(rb,d)
    vertical=d[1]+(1-2*(np.arange(h)+.5)/h)*np.tan(cam[2]/2)*ub[1]
    below=(vertical[:,None]<0)
    return v0,view,add,below
def facing(ts,e):
    p=(ts.min((0,1))+ts.max((0,1)))/2
    d=p-e;d/=np.linalg.norm(d)
    hits=raster(ts,e,d,2*math.atan(10/np.linalg.norm(e-p)),50,40)[19:31,15:35]
    ok=hits>=0
    z=(ts[hits[ok]].mean(1)-p)@d
    return (len(z),int(np.sum(z<0)))
def survey(ts,eye):
    tris=np.concatenate(list(ts.values()))
    hit=[]
    for dx,dz in [(1,0),(0,1),(-1,0),(0,-1)]:
        view=raster(tris,eye,np.array([dx,0,dz]),2*math.atan(.5),64,32)[16:24]
        hit.append((view<0).sum(axis=1))
    return np.array(hit)
def verify(t,v,m,n):
    base,extra,ids=build(t,m,n=n)
    a=rotate(-16 if n==3 else -9.5)
    assert len(extra)==(4428 if n==3 else 5818)
    for i in np.unique(ids):
        ts=extra[ids==i]@a
        nav=v@a
        lo=ts.min(1);hi=ts.max(1);nl=nav.min(1);nh=nav.max(1)
        mask=((lo[:,None]<=nh)&(hi[:,None]>=nl)).all(2)
        assert not mask.any(),(n,i,'intersects a navigation box')
    print(f'PASS s{n} all new triangle bounds, native materials, {len(extra)} triangles and no intersections with {len(v)} navigation triangle bounds on the room axes')
    return base,extra,ids

def exposure(log,name,eye,old,new):
    a=survey({0:old},np.array(eye))
    b=survey({0:new},np.array(eye)) if new is not None else a
    assert (b<=a).all()
    for i,d in enumerate(('+X','+Z','-X','-Z')):
        log.writerow([name,*eye,d,*a[i],*b[i]])
    return a,b

def main():
    t,v,cam,m=scene(3)
    base,extra,ids=verify(t,v,m,3)
    near=visible=0
    for j in range(4):
        ts=extra[ids==16][j*981:(j+1)*981]
        for k in (12,14,15,16,17,27,28,29,30):
            A=t[k]@rotate(-16)
            B=ts@rotate(-16)
            assert not ((A.min(1)<=B.max((0,1)))&(A.max(1)>=B.min((0,1)))).all(1).any()
        count,front=facing(ts,cam['havSquareRearM' if j<2 else 'havBridgeEdgeM5'][0])
        assert count>=220 and front==count
        near+=front;visible+=count
    print(f'PASS s3 four distant elevations, {near}/{visible} central hits on the near side')
    with open(folder/'street-frames.tsv','w',encoding='utf-8',newline='') as f:
        out=csv.writer(f,delimiter='\t')
        out.writerow(['pose','width','height','empty_lower_base','empty_lower_proposed','paving','stone','rails','houses'])
        for k in ('havSquareM','havSquareRearM','havDocksM2','havBridgeEdgeM2','havBridgeEdgeM4','havBridgeEdgeM5','havBridgeStartM','havApproachM','havNightStreetM','havArchersM2','havOpenFrontM'):
            v0,v1,add,below=render(base,extra,ids,cam[k])
            a=int(np.sum((v0<0)&below));b=int(np.sum((v1<0)&below))
            out.writerow([k,160,90,a,b,*[int(np.sum(add==i)) for i in (1,7,8,16)]])
            assert b<=a
            if k in ('havSquareM','havSquareRearM','havBridgeEdgeM2','havBridgeEdgeM4','havBridgeEdgeM5'):
                assert b<=.21*a
                print(f'PASS {k} lower empty samples {a} -> {b}')
    with open(folder/'street-limits.tsv','w',encoding='utf-8',newline='') as f:
        out=csv.writer(f,delimiter='\t')
        out.writerow(['scene','local_x','y','local_z','direction']+[f'{kind}_{j}' for kind in ('old','new') for j in range(8)])
        if (folder/'block-matrix.tsv').exists():
            t,v,cam,m=scene(4)
            base,extra,ids=verify(t,v,m,4)
            for n,sz in [(12,1083),(13,1802)]:
                for j in [0,1]:
                    ts=extra[ids==n][j*sz:(j+1)*sz]
                    eye=np.array([(101 if j==0 else -37),1.76,(7 if j==0 else -5)])@rotate(10)
                    count,front=facing(ts,eye)
                    assert front>=.9*count and count>=200,(n,j,count,front)
            print('PASS s4 both ends of the street face intact building elevations')
            for eye in [(-37,1.76,-5),(-15,1.76,-1),(3,1.76,-3),(57,1.76,3),(90,1.76,7),(100,1.76,7)]:
                a,b=exposure(out,'havindr_s4',eye,base@rotate(-10),np.concatenate([base,extra])@rotate(-10))
                if eye[0] in (-37,100):
                    d=2 if eye[0]<0 else 0
                    assert a[d,-1]==64 and b[d,2:].sum()==0
                    print(f'PASS s4 at local X={eye[0]}, lower six rows below the street horizon {a[d,2:].sum()} -> {b[d,2:].sum()}')
        t,v,cam,m=scene(6)
        for eye in [(47,.4,-7),(99,.4,-20),(130,.4,-26),(170,.4,-34),(169,.5,-50),(184,.5,-24)]:
            a,b=exposure(out,'havindr_s6',eye,np.concatenate(list(t.values()))@rotate(-34),None)
            assert a[:,2:].sum()==0
        print('PASS s6 six positions, zero open samples below the second row, no patch for this street')
if __name__=='__main__':main()
