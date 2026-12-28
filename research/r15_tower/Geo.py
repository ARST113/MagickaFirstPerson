from pathlib import Path
import numpy as np,json,hashlib,math,re
D=Path(__file__).parent
R=D.parent
G=D.parents[2]
live=R/'r13_run/live-34864'
def mesh(p):
    verts,tri,kind=[],[],[]
    for l in p.open(encoding='utf-8-sig'):
        if l.startswith('v '):verts.append([float(c)for c in l.split()[1:4]])
        if l.startswith('o '):name=l.split()[1]
        if l.startswith('f '):
            tri.append([int(q.split('/')[0])-1 for q in l.split()[1:4]])
            kind.append(name)
    return np.array(verts)[np.array(tri)],np.array(kind)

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


c=2**-.5
rot=np.array([[c,0,-c],[0,1,0],[c,0,c]])
def load(s):
 p=G/'FirstPersonMod/rebuild_all/output/geometry_obj/Swamp'/(s+'.obj')
 m=json.loads(p.with_suffix('.export.json').read_text('utf-8-sig'))
 assert m['source_sha256']==hashlib.sha256((G/'Content/Levels/Swamp'/(s+'.xnb')).read_bytes()).hexdigest().upper()
 v,k=mesh(p)
 k=np.array([int(n.split('_')[1])for n in k])
 ids=np.arange(len(k))-np.searchsorted(k,k)
 return m,v@rot,k,ids
def cam(n):
 f=live/('castleO'+str(n)+'-state.json')
 x=json.loads(f.read_text('utf-8-sig'))
 a=x['camera']
 xyz=lambda d:np.array([a[d][c] for c in 'xyz'])@rot
 e=xyz('position');view=xyz('direction');right=np.cross(view,xyz('up'));right/=np.linalg.norm(right);up=np.cross(right,view)
 y,z=np.indices((450,800))
 d=view+((z[...,None]+.5-400)*right+(224.5-y[...,None])*up)*math.tan(.5*a['fov'])/225
 return x["scene"]["scene_name"],e,d

here=D
from PIL import Image
def faces():
 return np.array([np.asarray(Image.frombytes("RGBA",(512,512),(here/('face'+str(i)+'.bin')).read_bytes(),"bcn",(1,"DXT1")))[:,:,:3] for i in range(6)])
def cube(img,d):
 x,y,z=d.T;ax=np.argmax(abs(d),axis=1);m=np.max(abs(d),axis=1)
 face=ax*2+(d[np.arange(len(ax)),ax]<0)
 u=np.choose(face,[-z,z,x,x,x,-x]);v=np.choose(face,[-y,-y,z,-z,-y,-y])
 px=np.clip(((np.array([v,u])/m+1)*256).astype(int),0,511)
 return img[face,px[0],px[1]]
