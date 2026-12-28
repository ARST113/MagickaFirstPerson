from pathlib import Path
import numpy as np
import json, hashlib
root=Path(__file__).resolve().parents[1]
obj=root.parent/'rebuild_all/output/geometry_obj/Swamp/sw_s2.obj'
co=root/'r8_native_collision_all/collider_obj_y_up/728C0EC3A3E9D0C6_sw_s2.obj'
meta=json.loads(obj.with_suffix('.export.json').read_text(encoding='utf-8-sig'))
assert hashlib.sha256((root.parent.parent/'Content/Levels/Swamp/sw_s2.xnb').read_bytes()).hexdigest().upper()==meta['source_sha256']
assert meta['original_hidden_roots']==0 and meta['exported_roots']==51 and meta['exported_triangles']==55667
print('SHA256',meta['source_sha256'],'visible roots 51, hidden 0')
pt=np.array([-10.4310,-.0908,28.5109])
def mesh(p):
    verts,tri,kind=[],[],[]
    for l in p.open(encoding='utf-8-sig'):
        if l.startswith('v '):verts.append([float(c)for c in l.split()[1:4]])
        if l.startswith('o '):name=l.split()[1]
        if l.startswith('f '):
            tri.append([int(q.split('/')[0])-1 for q in l.split()[1:4]])
            kind.append(name)
    return np.array(verts)[np.array(tri)],np.array(kind)
def nearby(t,r):
    a=t.min(axis=1)-pt;b=t.max(axis=1)-pt
    return (a[:,0]<r)&(b[:,0]>-r)&(a[:,2]<r)&(b[:,2]>-r)
def label(name):
    if 'root_' not in name:return name
    i=int(name.split('_')[1])
    return str(i)+' '+'+'.join(x['xnb_ref'].split('\\')[-1] for x in meta['roots'][i]['texture_refs'] if x['role'].startswith('diffuse'))
for p in (obj,co):
    t,k=mesh(p)
    print(p.name,len(t))
    for n in sorted(set(k)):
        m=(k==n)&nearby(t,11)
        if not m.any():continue
        vs=t[m].reshape(-1,3)
        print('%s tris %d/%d/%d min %s max %s'%(label(n),np.sum(m & nearby(t,4)),np.sum(m & nearby(t,7)),m.sum(),vs.min(axis=0).round(2),vs.max(axis=0).round(2)))

import sys
def point_hit(t,p):
    a,b,c=t[:,0],t[:,1],t[:,2]
    dx=(p-a)[:,[0,2]]
    u=(b-a)[:,[0,2]];v=(c-a)[:,[0,2]]
    def cross(d,e):return d[:,0]*e[:,1]-d[:,1]*e[:,0]
    with np.errstate(divide='ignore',invalid='ignore'):
        i=cross(dx,v)/cross(u,v);j=cross(u,dx)/cross(u,v)
        h=a[:,1]+(b[:,1]-a[:,1])*i+(c[:,1]-a[:,1])*j
        mask=(i>=0)&(j>=0)&(i+j<=1)
    return mask,h
if len(sys.argv)>1:
    data=Path(sys.argv[1])
    for f in data.glob('liquid-*.tsv'):
        t=np.loadtxt(f,delimiter='\t').reshape((-1,3,6))
        q=t[:,:,:3]
        print(f.name,'xyz bounds',np.round(np.min(q,axis=(0,1)),2),np.round(np.max(q,axis=(0,1)),2))
        m=nearby(q,10)
        if not m.any():continue
        L=t[m].reshape((-1,6))
        mask,h=point_hit(q,pt)
        print('at POI, y=',h[mask],', triangles=',np.where(mask)[0])
        print('water color range',L.min(axis=0).round(2),L.max(axis=0).round(2))
        print('water 4m',np.sum(nearby(q,4)),', Color0+uv at POI',t[mask,:,3:])
        print('water 10m',m.sum(),'colors',len(np.unique(L[:,3],axis=0)))
        if not mask.any():continue
        print('water Color0 range inside square +/- 4m',np.percentile(t[nearby(q,4),:,3],[0,20,50,80,100]))
        pts=np.unique(t[nearby(q,10)].reshape((-1,6)),axis=0)
        coef,res,rank,s=np.linalg.lstsq(np.c_[pts[:,0],pts[:,2],np.ones(len(pts))],pts[:,4:],rcond=None)
        print('UV residual',res.round(8),'linear transform X,Z,offset',coef.round(6))
        assert np.abs(t[nearby(q,4),:,3]).max()<4e-9
        assert abs(h[mask].max()+.6050076)<1e-5
        for p in (obj,co):
            v,k=mesh(p)
            hits,y=point_hit(v,pt)
            if p==obj:assert not hits.any()
            if p==co:assert hits.sum()==1 and abs(y[hits][0]+3.163)<.002
            print(p.name,'under poi',[(int(i),str(label(k[i])),round(float(y[i]),3))for i in np.where(hits)[0]])
        # Moller-Trumbore, accepting both windings to include possible reversed faces
        def rays(t,x,d):
            e1=t[:,1]-t[:,0];e2=t[:,2]-t[:,0]
            r=np.cross(d,e2)
            def dp(a,b):return np.sum(a*b,axis=1)
            det=dp(r,e1)
            with np.errstate(divide='ignore',invalid='ignore'):
                u=dp(x-t[:,0],r)/det
                w=np.cross(x-t[:,0],e1)
                v=dp(d,w)/det
                distance=dp(w,e2)/det
                good=(abs(det)>1e-8)&(u>=0)&(v>=0)&(u+v<=1)&(distance>0)
            return sorted([(float(distance[i]),i) for i in np.where(good)[0]])
        v,k=mesh(obj)
        def sight(eye,d):
            waterhits=rays(q,eye,d)
            visible=rays(v,eye,d)
            dist=waterhits[0][0]
            assert not any(dist<a<=dist+6 for a,j in visible)
            print('water %.3f m, visible polygons before water'%dist,[(round(a,2),label(k[j]))for a,j in visible if a<=dist][:3])
            print('next 6m behind water',[(round(a-dist,2),label(k[j]))for a,j in visible if dist<a<=dist+6][:6])
        surface=pt.copy();surface[1]=h[mask].max()
        print('Overhead sightline directed at the water above poi, -40deg pitch')
        offset=np.array([0,144,171])
        sight(surface+offset,-offset/np.linalg.norm(offset))
        print('Underwater faces entirely below water, by 4m bounding square')
        below=nearby(v,4)&(v[:,:,1].max(axis=1)<surface[1])
        assert below.sum()==10 and set(k[below])=={'root_0002_visible'}
        for a in sorted(set(k[below])):print(label(a),int(np.sum((k==a)&below)))
        print('Nearest bank geometry or plant, closest XZ vertex')
        for a in sorted(set(k[nearby(v,4)])):
            vv=v[k==a].reshape((-1,3))
            close=np.linalg.norm((vv-pt)[:,[0,2]],axis=1)<4.0
            print(label(a),'vertices',int(np.sum(close)),'y min/max',np.round([vv[close,1].min(),vv[close,1].max()],4) if close.any()else '-')
        for i in [3,4]:
            sample=json.loads((root/f'r13_run/live-24320/graveL{i}-state.json').read_text(encoding="utf-8-sig"))
            def xyz(a):return np.array([a[z]for z in 'xyz'])
            eye=xyz(sample['camera']['position']);d=xyz(sample['camera']['direction'])
            to=pt-eye
            print('L',i,'yaw/pitch to POI', np.rad2deg(np.arctan2(to[0],to[2])).round(3), np.rad2deg(np.arctan2(to[1],np.linalg.norm(to[[0,2]]))).round(3))
            if mask.any():
                water=eye+(h[mask].max()-eye[1])/d[1]*d
                print('eye ray to water',water.round(3), 'distance XZ',round(np.linalg.norm((water-pt)[[0,2]]),4))

                sight(eye,d)
                shift=surface-eye
                print('pitch to POI at water height', (np.rad2deg(np.arctan2(shift[1],np.linalg.norm(shift[[0,2]])))).round(4))
                print('Sight adjusted exactly to water above POI')
                sight(eye,shift/np.linalg.norm(shift))
