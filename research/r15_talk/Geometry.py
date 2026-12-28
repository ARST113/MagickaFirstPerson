from pathlib import Path
import numpy as np
import json
root = Path(__file__).resolve().parents[1]
obj = root/'r8_native_collision_all/collider_obj_y_up/5B2F81EA2BB44194_sw_s1.obj'
point = np.array([-59.9007,6.2761,-8.3878])
poi = np.array([-59.845306396484375,1.0208749771118164,-7.7013368606567383])
def contacts(p):
    verts,tri,kind = [],[],[]
    for line in p.open(encoding='utf-8-sig'):
        if line.startswith('v '): verts.append([float(x) for x in line.split()[1:4]])
        if line.startswith('o '): name=line.split()[1]
        if line.startswith('f '):
            tri.append([int(x.split('/')[0])-1 for x in line.split()[1:4]])
            kind.append(name)
    t = np.array(verts)[np.array(tri)]
    a,b,c = t[:,0],t[:,1],t[:,2]
    dx = (point-a)[:,[0,2]]
    u = (b-a)[:,[0,2]]
    v = (c-a)[:,[0,2]]
    def cross(d,e):return d[:,0]*e[:,1]-d[:,1]*e[:,0]
    with np.errstate(divide='ignore',invalid='ignore'):
        i = cross(dx,v)/cross(u,v)
        j = cross(u,dx)/cross(u,v)
        h = a[:,1]+(b[:,1]-a[:,1])*i+(c[:,1]-a[:,1])*j
        mask=(i>=0)&(j>=0)&(i+j<=1)&(h<point[1]+1)&(h>point[1]-9)
    for k in sorted(np.where(mask)[0],key=lambda q:-h[q]):
        print(p.name,kind[k],k,round(h[k],5),t[k].round(4).tolist())
    return float(h[mask].max())
base=contacts(obj)
vis=contacts(root.parent/'rebuild_all/output/geometry_obj/Swamp/sw_s1.obj')
print('base',base,'visual',vis)
assert abs(base-5.9507758)<.001 and abs(vis-base)<.01
for n in (4,5,6,7,8,9,10,11,12,14):
    sample=json.loads((root/f'r13_run/live-9012/marshJ{n}-state.json').read_text(encoding='utf-8-sig'))
    def xyz(a):return np.array([a[q] for q in 'xyz'])
    eye=xyz(sample['camera']['position']);v=xyz(sample['camera']['direction'])
    def distance(x):return np.linalg.norm(x-(eye+max(0,np.dot(x-eye,v))*v))
    if n==14:
        assert distance(poi)>1.25 and np.linalg.norm((eye-poi)[[0,2]])<1.25
        assert distance(np.array([point[0],base+1.6*.190823,point[2]]))<.01
    print('J%d'%n,'XZ %.4f, ray-poi %.4f, ray-skull %.4f'%(np.linalg.norm((eye-poi)[[0,2]]),distance(poi),distance(np.array([point[0],base+1.6*.190823,point[2]]))))
