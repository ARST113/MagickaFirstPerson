from pathlib import Path
import sys,csv,math,numpy as np,json,hashlib,xml.etree.ElementTree as ET
D=Path(__file__).resolve().parent
R=D.parent;G=D.parents[2];P=G/'Content/Levels/BattleField';M=R/'r13_map';src=R.parent/'rebuild_all/output/geometry_obj/Battlefield';name='bf_s3';live=R/'r13_run/live-30144'
fields=json.loads((src/(name+'.export.json')).read_text(encoding="utf-8-sig"))
roots={r['id']:r for r in fields['roots']}
v=[None]
faces={}
for ln in open(src/(name+'.obj')):
 if ln.startswith('o root_'):r=int(ln.split('_')[1]);faces[r]=[]
 elif ln.startswith('v '):v.append(list(map(float,ln.split()[1:4])))
 elif ln.startswith('f '):faces[r].append([int(k.split('/')[0])for k in ln.split()[1:]])
v=np.asarray([[0,0,0]]+v[1:])
tris={r:v[f]for r,f in faces.items() if f}
def box(ts):return np.round([ts.reshape(-1,3).min(0),ts.reshape(-1,3).max(0)],2).tolist()
nav=np.loadtxt(M/(name+'-nav.tsv'),skiprows=1,usecols=range(1,10)).reshape(-1,3,3)
pts={k[1]:np.array(k[2:5],float) for k in list(csv.reader(open(M/(name+'.tsv'),encoding='utf-8-sig'),delimiter='\t'))[1:]}
def area(t,l=(18,-10,-210),h=(30,25,-148)):
 return ((t.min(axis=1)<=h)&(t.max(axis=1)>=l)).all(axis=1)
def tx(k):return ','.join(r['xnb_ref'].split('\\')[-1] for r in roots[k]['texture_refs'] if r['role'].startswith('diffuse') and r['xnb_ref'])
def printarea(l=(18,-10,-210),h=(30,25,-148)):
 for k,t in tris.items():
  if area(t,l,h).any():print(k,tx(k),roots[k]['visible_in_game'],len(t),area(t,l,h).sum(),box(t[area(t,l,h)]))
def verts(k):
 vtx=np.fromfile(D/f"root{k}.bin",dtype='<f4').reshape(-1,roots[k]['vertex_stride']//4)
 ref=np.array(faces[k])-np.array(faces[k]).min()
 idx=np.array(faces[k])-sum(roots[j]['vertex_count'] for j in range(k) if j in tris)-1
 print('idx',k,idx.min(),idx.max(),len(vtx),roots[k]['uv0_offset'])
 if idx.min()<0 or idx.max()>=len(vtx):idx=ref
 assert np.max(np.abs(vtx[idx,:3]-tris[k]))<1e-4
 return vtx[idx]
w=verts(17)
tex=np.fromfile(D/'texsamples.bin',dtype='<u2').reshape(256,256,8)
s=tex[:,:,4:6];c=(np.stack([((s>>11)&31)/31.,((s>>5)&63)/63.,(s&31)/31.],axis=-1)*255).mean(axis=2)
def rgb(i):
 u,v=np.floor(w[i,:,6:8].min(0)*256).astype(int);U,V=np.floor(w[i,:,6:8].max(0)*256).astype(int)
 return c[v:max(v+1,V),u:max(U,u+1)]
def pieces():
 for row in np.loadtxt(D/'matrix.txt'):
  k,i,n=map(int,row[:3])
  assert roots[k]['effect']=='RenderDeferredEffect' and roots[k]['visible_in_game']
  assert roots[k]['index_start']==0 and i+n<=len(tris[k])
  assert tx(k)==('orc_fort00_0,snow00_0' if k==17 else 'dirt00_0,forestfloor00_0')
  m=row[3:12].reshape(3,3)
  t=tris[k][i:i+n]@m+row[12:15]
  yield row,t
pieces0=list(pieces())
new=np.concatenate([t for row,t in pieces0])

def hits(tri,origin,dirs,far=128):
 # Batch Moller-Trumbore in camera space. Rays and vertices are in XNA order.
 a,b,c=tri.transpose(1,0,2)
 e1=b-a;e2=c-a
 normal=np.cross(e1,e2)
 delta=origin-a
 sided=np.sign(np.einsum('ij,ij->i',-normal,delta))[:,None]
 n1=np.cross(delta,e2)*sided
 n2=np.cross(e1,delta)*sided
 n3=normal*sided-n1-n2
 s=-np.einsum('ij,ij->i',normal,delta)*sided[:,0]
 out=[];idx=[]
 for p in range(0,len(dirs),512):
  rays=dirs[p:p+512]
  uv=np.einsum('ij,kj->ik',n1,rays)
  mask=uv>=-1.e-7
  mask&=np.einsum('ij,kj->ik',n2,rays)>=-1.e-7
  mask&=np.einsum('ij,kj->ik',n3,rays)>=-1.e-7
  mask&=s[:,None]>1.e-8
  j,k=np.where(mask)
  dep=s[j]/np.maximum(1.e-10,np.einsum('ij,ij->i',normal[j]*sided[j],rays[k]))
  dep[dep<=1.e-3]=far+1
  depth=np.full(len(rays),float(far))
  np.minimum.at(depth,k,dep)
  part=np.full(len(rays),-1)
  valid=(dep>1.e-3)&(dep==depth[k])&(s[j]>1.e-8)
  part[k[valid]]=j[valid]
  out.append(depth); idx.append(part)
 return np.concatenate(out),np.concatenate(idx)
frames=np.loadtxt(D/'frames.tsv',usecols=range(1,12))
leaves=np.loadtxt(D/'leaves.tsv',usecols=range(2,5)).reshape(-1,3,3)
gate=leaves+frames[-1,1:4]
assert len(frames)==24 and np.allclose(frames[:,4:],[0,0,0,1,1,1,1])
assert np.ptp(frames[:,[1,3]],axis=0).max()<.0001
assert len(gate)==726 and abs(frames[-1,0]-3)<1e-4
assert np.all(np.diff(frames[:,2])>0)
assert fields['source_sha256'].upper()==hashlib.sha256((P/'bf_s3.xnb').read_bytes()).hexdigest().upper()
assert fields['source_sha256'].upper() in (D/'Gate.diff').read_text()
assert 'new SceneLayout("bf_s3",false,Stronghold,StrongholdDigest)' in (D/'Gate.diff').read_text()
for row,t in pieces0:assert (t>=row[15:18]).all() and (t<=row[18:]).all()
assert new[:,:,2].max()<gate[:,:,2].min()-.25
assert nav[:,:,2].min()>new[:,:,2].max()
print('gate bounds',box(gate),'new',len(new),box(new),'native nav Z min',nav[:,:,2].min())
for i in [3060,5751,6870,6872]:
 q=rgb(i).mean(-1)
 print('fort atlas',i, 'DXT color endpoint means',np.quantile(q,[.05,.5,.95]).round(1))
 if i in [6870,6872]:
  assert np.median(q)>38 and np.min(w[i,:,8:11])>.98
 else:assert np.median(q)==0
rear=[3060,3061,4986,4987]
ids={k:np.flatnonzero(area(t,(18,-5,-190),(30,28,-149))) for k,t in tris.items()}
stat=np.concatenate([tris[k][idx] for k,idx in ids.items() if len(idx)])
labels=[(k,i) for k,idx in ids.items() for i in idx]
def cam(i):
 j=json.loads((live/('bfGate14D%d-state.json'%i)).read_text(encoding='utf-8-sig'))['camera']
 return np.array([j['position'][axis] for axis in 'xyz']),np.array([j['direction'][axis] for axis in 'xyz']),j['fov']
def raydir(i,x,y):
 o,f,fov=cam(i)
 right=np.cross(f,[0,1,0]);right/=np.linalg.norm(right);up=np.cross(right,f)
 d=f+((x[:,None]-399.5)*right+(224.5-y[:,None])*up)*math.tan(fov/2)/225
 return d/np.linalg.norm(d,axis=1,keepdims=True)
def view(i):
 o,f,fov=cam(i)
 x,y=np.meshgrid(np.arange(300,481),np.arange(100,311))
 d=raydir(i,x.ravel(),y.ravel())
 target=o+d*((-167.45-o[2])/d[:,[2]])
 focus=(target[:,0]>19.92)&(target[:,0]<27.24)&(target[:,1]>.715)&(target[:,1]<14.10)
 d=d[focus];x=x.ravel()[focus];y=y.ravel()[focus]
 before,ix=hits(stat,o,d);after,j=hits(new,o,d)
 black=np.isin(ix,[labels.index((17,n))for n in rear])
 old=ix<0
 remaining=black&(after>=before)
 print('view',i,'rays',len(d),'original black',black.sum(),'remaining black',remaining.sum(),'old holes',old.sum(),'remaining holes',np.sum(old&(j<0)))
 assert black.sum()>2000 and remaining.sum()==0 and not (old&(j<0)).any()
def lower():
 for i,o in enumerate([cam(16)[0],cam(17)[0],np.array([22.8,2.4,-151]),np.array([27.8,2.4,-151]),np.array([24.9778,2.4,-157.72]),np.array([24.25,2.5,-161]),np.array([22.39,2.6,-164.35]),np.array([25.72,2.6,-164.64])]):
  dest=np.array([[x,y,z]for z in np.linspace(-159.6,-167,52) for y in np.linspace(.735,1.35,20) for x in [20,27.8]])
  d=dest-o;d/=np.linalg.norm(d,axis=1,keepdims=True)
  bs,bi=hits(stat,o,d);ns,ni=hits(new,o,d)
  missing=(bi<0)&(ni<0)
  print('lower jamb',i,'initial misses',np.sum(bi<0),'remaining',missing.sum())
  if missing.any():print(dest[missing][:3])
  assert not missing.any()
for i in [16,17]:view(i)
lower()
def check_motion():
 xml=ET.parse(P/'bf_s3.xml').getroot()
 timeline=xml.find("OnInteract[@locator='poi_gatecontrol']")
 start=float(timeline.find("playAnimation[@name='gate']").get('delay'))
 assert start==1.5
 when=float(timeline.find("executeTrigger[@trigger='Gate spawns']").get('delay'))
 mobs=xml.find("trigger[@id='Gate spawns']/then").findall("spawn")
 assert len(mobs)==11
 # Test the 24 keys and every interval midpoint from the two actual
 # playable camera positions. Only compare pixels previously on the grille.
 keys=frames[:,0]
 loc=np.vstack([cam(i)[0] for i in [16,17]])
 saved=0
 for i in [16,17]:
  o=cam(i)[0];x,y=np.meshgrid(np.arange(250,560,12),np.arange(0,356,12))
  d=raydir(i,x.ravel(),y.ravel())
  newer,ni=hits(new,o,d);older,oi=hits(stat,o,d)
  for t in np.sort(np.r_[keys,(keys[:-1]+keys[1:])*.5]):
   m=leaves+np.array([frames[0,1],np.interp(t,keys,frames[:,2]),frames[0,3]])
   dd,ii=hits(m,o,d)
   visible=(ii>=0)&(dd<older)
   assert not (visible&(newer<=dd)).any()
   saved+=visible.sum()
 assert saved>500
 print('47 gate poses x 2 camera views. Grid rays still reaching moving gate:',saved)
 # Compare the first surface along the actual NPC exit trajectories.
 # Do not count walking over the new road as a body collision.
 for actor in mobs:
  p=pts[actor.get("area")];q=pts[actor.find("Move").get("position")]
  assert p[2]>-165 and q[2]>-151
  u=np.array([[a,b,0] for a in [-.45,0,.45] for b in [.15,1,1.8]])
  d=q-p;n=np.linalg.norm(d)
  for off in u:
   s,_=hits(new[:-8],p+off,np.array([d/n]))
   assert s[0]>=n, (actor.get('area'),actor.find("Move").get("position"),off,s,n)
 print('11 gate NPC routes x 9 probes clear. Spawn delays', [round(when+float(a.get("delay")),1) for a in mobs])
 # Walkers beyond the fade target are already occluded by an original
 # opaque wall at Z ~ -167.45. No new wall in front of this plane.
 approaches=['move_king','move_guard']+['move_guard'+str(i) for i in range(1,9)]
 persons=[pts[k] for k in approaches]+[cam(i)[0] for i in [15,16,17]]
 results=[]
 for p in persons:
  for a in [-.45,0,.45]:
   for b in [.15,1,1.8]:
    off=np.array([a,b,0])
    q=pts['end_point'];d=q-p;n=np.linalg.norm(d)
    m=np.array([d/n])
    db,ib=hits(stat,p+off,m);dn,ix=hits(new[:-8],p+off,m)
    assert dn[0]>=db[0]-.065,(p,off,db,dn,labels[ib[0]])
    results.append(db[0]-dn[0])
 print(len(results),'end_point probes. Maximum change in first blocking distance',round(max(results),4),'m')
def closed_box():
 # For each inner coordinate cast in every direction except back through the
 # arch. The eight corner fans include points immediately above the road.
 points=[]
 for z in [-151.8,-154,-159,-163,-166.8]:
  left=21.735+(z+151.24)*.11265;right=28.418+(z+151.24)*.0726
  for x in [left+.45,(left+right)*.5,right-.45]:
   for y in [1.56,2.50,5.75]:
    points.append(np.array([x,y,z]))
 a,b=np.meshgrid(np.deg2rad(np.arange(90,271,3)),np.deg2rad(np.arange(-89,90,3)))
 d=np.c_[np.sin(a.ravel())*np.cos(b.ravel()),np.sin(b.ravel()),np.cos(a.ravel())*np.cos(b.ravel())]
 miss=0;remain=0;black=0;tests=0;remainingBack=0
 for p in points:
  old,oi=hits(stat,p,d);nov,ni=hits(new,p,d)
  miss+=int((oi<0).sum());remain+=int(((oi<0)&(ni<0)).sum());tests+=len(d)
  origBlack=np.isin(oi,[labels.index((17,n))for n in rear+[5751,5752]])
  black+=int(origBlack.sum());remainingBack+=int((origBlack&(nov>old)).sum())
 print('forward half-spheres',len(points),'rays',tests,'original gaps',miss,'remaining gaps',remain,'original black',black,'remaining black',remainingBack)
 assert remain==0 and remainingBack==0
check_motion()
closed_box()

