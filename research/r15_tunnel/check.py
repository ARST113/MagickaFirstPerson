from placement import *
import front
def check():
 a=Room("mi_s1")
 assert a.hash in (here/'Tunnel.cs').read_text(encoding="utf-8-sig")
 assert a.x.find('.//changescene[@scene="mi_s2"][@transition="fade"][@transitionTime="1"]') is not None
 assert len(a.x.findall('.//Move[@position="exit"]'))==4
 print(a.name,'source SHA-256',a.hash)
 print('Local door center',local(a.p['mine_doors']).round(4),'trigger',local(a.p['trigger_exit']).round(4),'exit',local(a.p['exit']).round(4))
 groups=[];natives=[]
 for k,ids,stock,planned in pieces(a):
  stride=a.r[k]['vertex_stride']//4
  vi=np.fromfile(here/('vertex%d.bin'%k),dtype='<f4').reshape(-1,stride)
  vo=np.fromfile(here/('extended%d.bin'%k),dtype='<f4').reshape(-1,stride)
  ii=np.fromfile(here/('index%d.bin'%k),dtype='<u2').reshape(-1,3)
  io=np.fromfile(here/('masked%d.bin'%k),dtype='<u2').reshape(-1,3)
  ranges=np.loadtxt(here/('ranges%d.txt'%k),dtype=int).reshape(-1,2)
  faces=np.concatenate([np.arange(i,i+j)for i,j in ranges])
  assert np.array_equal(faces,ids)
  assert np.array_equal(np.flatnonzero((ii!=io).any(1)),ids)
  assert (io[ids]==ii[ids,:1]).all()
  assert np.array_equal(vi[:,3:],vo[:,3:])
  # Bounds and untouched front seam, including shared vertices with the rest of the model.
  sel=np.ones(len(ii),bool);sel[ids]=False
  assert np.array_equal(vi[ii[sel]],vo[ii[sel]])
  moveworld=vo[ii[ids],:3].astype(float)
  changed=(vi[ii[ids],:3]!=vo[ii[ids],:3]).any(2)
  assert (local(moveworld[~changed])[:,2]>-.4).all()
  assert np.abs(moveworld-world(planned)).max()<.0001
  assert np.all(moveworld>[47,-1,-284])and np.all(moveworld<[57.2,10,-273])
  assert not probe(a.n,moveworld)
  moved=local(moveworld)
  groups.append(moved)
  natives.append(stock)
  colors=vo[ii[ids],8:11]
  frontside=moved[:,:,2]>-.48
  far=moved[:,:,2]<-7
  print('  tree',k,len(ids),'/',len(ii),'faces, unchanged attributes; native RGB, entry median %.2f -> end %.2f'%(np.median(colors[frontside]),np.median(colors[far])),tx(a.r[k]),'bounds',box(moveworld))
 print('No prism contacts among',len(a.n),'navigation triangles. Number of contacts before extension',len(probe(a.n,world(np.concatenate(natives)))))
 new=np.concatenate(groups);original=np.concatenate(natives)
 # Recreate the actual camera at the transfer. No dynamic actors or HUD.
 o,d=frame(names[-1],1);p=local(o)
 dirs=d.reshape(-1,3)@axis
 h,j=rays(original,p[None,:],dirs);f,k=rays(new,p[None,:],dirs)
 print(names[-1],len(dirs),'rays. Stock tunnel misses',int(np.sum(j<0)),'new misses',int(np.sum(k<0)),'axial depths',np.round(np.percentile(f,[0,50,100]),3))
 assert (k>=0).all() and np.min(f)>1.4
 def inside(p):return p[2]<-.55 and p[2]>-9 and abs(p[0])<4.5 and p[1]>-.4 and p[1]<10
 for name in names[:-1]:
  o=local(camera(name)[0])
  print(name,'pre-gate camera',np.round(o,2),'replacement active',inside(o))
  assert not inside(o)
 for key in ['mine_doors']+['spawn_explosive%d'%i for i in range(7)]:assert not inside(local(a.p[key]))
 assert all(not inside(q)for q in local(a.n.mean(1))[np.arange(len(a.n))!=66] if q[2]>=-.55)
 print('Outside gate and at all seven explosives: no replacement.')
 # All animated sets near the exit. Static props before the gate are protected by activation.
 t=world(new); count=0
 for row in csv.DictReader(open(here.parent/'r13_latewalls/parts.tsv'),delimiter='\t'):
  if row['model']!='mi_s1' or int(row['triangles'])==0:continue
  count+=1
  lo,hi=np.array([float(row[k]) for k in ('x0','y0','z0','x1','y1','z1')]).reshape(2,3)
  assert not any(boxhit(q,lo,hi) for q in t)
 print('No intersections with',count,'animated shape bounds.')
 # Include a yaw sweep to both walls, the trigger, the photographed fade and the end locator.
 b,_=layout(a)
 tt=np.vstack([b,new])
 d=fan(np.arange(90,271,2),np.arange(-88,89,2))
 eyes=np.array([[x,y,z]for x in (-2.32,-1,0,1.58,2.95)for y in (1.42,1.9,2.1)for z in (-.6,-1.7,-3.6,-4.52,-6.34)])
 h,j=rays(tt,eyes,d)
 assert (j>=0).all()
 print('75 views behind the gate',j.size,'forward and lateral rays, all contained. Minimum sampled clearance %.2f m.'%h.min())
 # Floor contact compared to the unmodified physical floor. Rail and sleeper are separate.
 ct,cs=collision(a.name)
 phys=local(ct[cs==2]);phys=phys[near(phys,-7,7,-2,7,-9,4)]
 ct=local(ct);ct=ct[near(ct,-7,7,-2,7,-9,4)]
 es=np.array([[x,1.64,z] for x in (-1.6,-.6,0,.7,1.8) for z in np.linspace(-.8,-6.4,29)])
 g0,idx=rays(ct,es,[[0,-1,0]]);g1,ix=rays(groups[1],es,[[0,-1,0]])
 assert (ix>=0).all() and (idx>=0).all()
 err=g0-g1
 print('145 floor rays at track level. Rendered vs physical surface Y (min,median,max)',np.round(np.percentile(err,[0,50,100]),3))
 assert np.max(abs(err))<.32
 # Eye positions from the actual sightline through the end locator.
 zz=np.linspace(-.56,-6.55,120)
 oo=np.array([[0,1.56-.052*z,z] for z in zz])
 hc,j=rays(phys,oo,[[1,0,0],[-1,0,0]])
 hr,j=rays(tt,oo,[[1,0,0],[-1,0,0]])
 print('Visible walls vs collision side faces, closest difference %.2f m on each side.'%np.min(hr-hc))
 assert np.min(hr-hc)>-.40
 print('PASS')
if __name__=='__main__':check()

