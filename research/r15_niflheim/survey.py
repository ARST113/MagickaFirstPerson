"""Read existing local model exports, compare native and reverse windings.
Only runs the existing offline BVH tester, no game access.
"""
from pathlib import Path
import math,sys,os,csv,hashlib
sys.dont_write_bytecode=True
base=Path(__file__).parent.resolve()
os.chdir(base)
sys.path[:0]=['../r15_late','../r13_map']
from horizon import faces,rgb
from scan import *
from trail import Mesh,heading
np.set_printoptions(precision=2,suppress=True,linewidth=150)
assert (here/'Front.exe').exists()
night=(base.parents[1]/'src/SkyBackground.cs').read_text('utf-8-sig')
assert 'mode != GameType.Campaign || scene.Indoors' in night
assert all(x in night for x in ['float h = direction.y + clamp(CameraPosition.y,-1,6)/240;', 'float below = min(h,0);','float3(.012,.014,.026),float3(.076,.087,.123),1.0/(1+16*below*below)', 'texCUBE(SkySampler,direction).rgb*.48 + float3(.013,.015,.022);','smoothstep(.02,.33,h)'])
assert hashlib.sha256((levels/'Textures/Sky/SkyCubeNight_0.xnb').read_bytes()).hexdigest().upper() in night
camera=1.759
def path(a):
 m=Mesh(a.name)
 points,gap,stop=m.route(a.p['move0'],a.p['trigger_exit'])
 assert not gap
 pieces=[np.array(s.p) for s in points]+[a.p['exit']]
 e=[];y=[];tag=[]
 for j,(u,v) in enumerate(zip(pieces,pieces[1:])):
  size=math.ceil(np.linalg.norm(v-u)/1.25)
  for t in np.arange(size)/size:
   e.append(u+(v-u)*t)
   y.append(heading(u,v));tag.append('path' if j<len(points)-1 else 'fade')
 e.append(pieces[-1]);y.append(y[-1]);tag.append('fade')
 return np.array(e),np.array(y),tag
def supports(a,p):
 # Use physical ground and bridge surfaces (slots 3/5), not the horizontal
 # guide meshes of slot 10, to estimate the local ground and robe eye level.
 tr,roots,indices=group({k:v for k,v in a.phys.items() if k in [3,5]})
 start=p.copy();start[:,1]+=1.3
 h,v=front.rays(np.r_[tr,tr[:,::-1]],start,[[0,-1.,0]])
 root=roots[v[:,0]%len(roots)]
 e=start.copy();e[:,1]+=camera-h[:,0]
 return e,root,h[:,0]
def dark_faces(a):
 for k,b in a.dt.items():
  if not a.m[k][4]:continue
  mask=a.u[k][:,:,4:7].max((1,2))<.03
  if not mask.any():continue
  list0=b[mask]
  normals=np.cross(list0[:,1]-list0[:,0],list0[:,2]-list0[:,0]);nr=normals/np.maximum(np.linalg.norm(normals,axis=1)[:,None],1.e-6)
  print('dark faces',k,tx(a.r[k]),mask.sum(),'upright',sum(abs(nr[:,1])<.01),box(list0))
def points(a):
 if a.name=='nh_s1':
  return [('middle',-.15,2,126),('moose',61.83,30,0),('nearBridge',71.77,-45,180),('exit',71.77,-50.5,180),('bridgeRim',73.55,-51.,100),('farEnd',71.9,-63.9,180)]
 return [('arrival',3.74,46.35,180),('move',2.21,19.63,180),('blackDoor',15.0,-26.34,90),('atDoor',17.2,-26.34,90),('prebridge',7.85,-40.32,177),('nearBridge',8.52,-53.,173),('bridge',9.9,-64.6,173),('bridgeRim',10.7,-64.6,90),('farBridge',11.3,-74.7,175),('town',14.02,-81.36,137),('exit',25.5,-120,180),('farEnd',25.1,-136,180)]
def run(name):
 a=Scene(name);m=Mesh(name)
 assert a.hash in night
 print('SCENE',a.name,a.hash)
 print('fog',a.x.find("fog").attrib)
 e,d,h,k,j,s=a.data()
 print('existing nav centres',len(e),'angles',len(d),'dark RGB<.03',np.sum(s<.03),'fog depth >=200',np.sum((h>=200)&(k>=0)),'maximum projected hit',h[k>=0].max())
 dark_faces(a)
 p,y,tag=path(a)
 for key,x,z,yaw in points(a):
  loc=m.locate((x,None,z)).p
  pt=np.array([x,loc[1],z])
  if np.linalg.norm(pt-np.array(loc))>1:print('outside nav',key,'nearest',loc)
  p=np.r_[p,[pt]];y=np.r_[y,yaw];tag.append(key)
 e,cr,depth=supports(a,p)
 assert np.all(depth<5)
 print('poses',len(e),'max gap between terrain and path references',np.abs(p[:,1]-e[:,1]+camera).max())
 lights=list(csv.reader((here/'lights.tsv').open('r',encoding='utf-8-sig'),delimiter='\t'))
 pointsL=np.array([[float(r[j])for j in [4,5,6,16]]for r in lights if r[0]==name and r[3]=='Point'])
 print('lights',Counter(r[3]for r in lights if r[0]==name))
 inside=np.sum(np.linalg.norm(pointsL[None,:,:3]-e[:,None,:],axis=2)<pointsL[None,:,3],axis=1)
 print('outside all static point light ranges',sum(inside==0))
 d=front.fan(np.arange(-180,180,4),[-83,-68,-49,-36,-29,-22,-18,-14,-11,-8,-6,-4,-2,-1,0,2,5,11,17,26,38,51,70,83])
 t,r,l=a.mesh()
 h,k,j=cast(t,r,l,e,d)
 g,b,c=cast(t[:,::-1],r,l,e,d)
 shade=measure(a,e,d,k,j,h)
 print('max visible depth',h[k>=0].max(),'hits in fog',np.sum((h>=200)&(k>=0)))
 print('Vertical misses',np.sum((k<0)&(d[:,1]<-.985)),'reverse only',np.sum((k<0)&(b>=0)&(d[:,1]<-.985)),'near plane',np.sum(h<.15))
 yy=np.degrees(np.arctan2(d[:,0],d[:,2]));pp=np.degrees(np.arcsin(d[:,1]))
 stats=[]
 for i,eye in enumerate(e):
  angular=np.abs((yy-y[i]+180)%360-180)
  cone=(angular<=48)&(pp>=-40)&(pp<=25)
  road=(angular<=22)&(pp>=-70)&(pp<=-6)
  low=cone&(pp<=-8)
  sky=cone&(k[i]<0)
  fix=sky&(b[i]>=0)&(g[i]>.15)
  nearby=fix&(g[i]<25)
  dim=cone&(shade[i]<.03)
  hit=cone&(k[i]>=0)
  median=np.median(h[i,hit]) if hit.any()else 0.
  rec=[*eye,y[i],inside[i],sum(cone),sum(sky),sum(low&sky),sum(road&(k[i]<0)),sum(fix),sum(nearby),sum(dim),median]
  stats.append(rec)
  if tag[i] not in ['path','fade']:
   print('%10s X %6.2f Y %5.2f Z %7.2f yaw %5.1f lights %d sky/low/roadMiss %3d %3d %3d rev/near %3d %3d dark %3d median %.2f'%(tag[i],*eye,y[i],inside[i],*rec[6:]))
 stats=np.array(stats)
 with (base/(name+'-profile.tsv')).open('w',encoding='utf-8',newline='')as f:
  w=csv.writer(f,delimiter='\t');w.writerow('id x eyeY z yaw lights cone sky skyLow roadMiss reverse nearReverse dark medianDist'.split())
  for label,record in zip(tag,stats):w.writerow([label]+[float(v)for v in np.round(record,3)])
 for key in ['path','fade']:
  ok=np.array(tag)==key
  print(key,'poses',sum(ok),'outside lights',sum(inside[ok]==0),'cone sky, low, roadMiss, reverse, near, dark',np.sum(stats[ok,6:12],0),'of',np.sum(stats[ok,5]))
  for pos in [7,8,10,11]:
   i=np.argmax(np.where(ok,stats[:,pos],-1))
   if stats[i,pos]:print(' worst index',pos,stats[i])
 np.savez_compressed(base/(name+'-rays.npz'),eyes=e,yaw=y,tag=np.array(tag),ds=d,r=k,j=j,h=h,s=shade,b=b,c=c,g=g)
if __name__=="__main__":
 for name in ['nh_s1','nh_s2']:run(name);sys.stdout.flush()
