from pathlib import Path
import numpy as np,sys,json,xml.etree.ElementTree as ET,math,csv,hashlib
D=Path(__file__).resolve().parent
R=D.parent
G=D.parents[2]
src=R.parent/'rebuild_all/output/geometry_obj/Battlefield'
name='bf_s4BF'
live=R/'r13_run/live-30144'
def readobj(f):
 r=""
 v,t,a=[],[],[]
 for l in f.read_text().splitlines():
  if l.startswith('o '):r=l.split()[1]
  if l.startswith('v '):v.append(list(map(float,l.split()[1:])))
  if l.startswith('f '):
   t.append([int(z.split('/')[0])-1 for z in l.split()[1:]])
   a.append(int(r.split('_')[1]) if r.startswith('root') else 0)
 return np.array(v)[t],np.array(a)
phys=R/'r8_native_collision_all/collider_obj_y_up/6AED9CBDC1CA542F_bf_s4BF.obj'
vis=src/(name+'.obj')
level=G/'Content/Levels/BattleField'
def id32(s):
 def i32(x): return ((x+2**31)%2**32)-2**31
 def step(v,s): return i32(((v<<5)+v+(v>>27))^int.from_bytes(s.encode('utf-16le'),'little'))
 a=b=352654597
 for i in range(0,len(s),4):
  a=step(a,s[i:i+2])
  if i+2<len(s):b=step(b,s[i+2:i+4])
 return i32(a+1566083941*b)
script=ET.parse(level/(name+'.xml'))
dialog=ET.parse(level.parent/'Dialog_Battlefield.xml')
patch=(D/'Khan.diff').read_text(encoding='utf-8')
def trigger(label):
 t=next(x for x in script.iter('trigger') if x.get('id')==label)
 assert str(id32(label.lower())) in patch and t.get('repeat')=='false'
 return t
talk=trigger('Kahn is dead but feels the need to talk')
assert talk.find('./then/startDialog').get('dialog')=='warlorddeathtalk'
assert trigger('Unlock achievement for Khan').find('./if/dialogDone').get('dialog')=='warlorddeathtalk'
assert trigger('skip_outro').get('autorun')=='false'
msg=dialog.find(".//Dialog[@id='warlorddeathtalk']/interact/message")
assert msg.get('character')=='#boss_n06' and str(id32(msg.get('character'))) in patch
assert [x.text for x in msg.findall('text')]==['#BF_Text_khan_end1','#BF_Text_khan_end2']
assert len(script.findall(".//trigger/then/kill[@id='#boss_n06']"))==2
print("PASS scene XML, local dialogue lines, actor, skip and after-dialog trigger hashes")
if sys.argv[1]=='prepare':
 raw=phys.read_text().split('o camera_mesh')[0]
 assert hashlib.sha256((level/(name+'.xnb')).read_bytes()).hexdigest().upper() in raw
 (D/'physics.txt').write_text('\n'.join(l for l in raw.splitlines() if l.startswith(('v ','f '))))
 t,_=readobj(D/'physics.txt')
 # Filter nav samples too close for the 0.95 m radius of the actual boss.
 stations=[]
 for l in list(csv.DictReader((R/'r13_map/bf_s4bf-nav.tsv').open(encoding='utf-8-sig'),delimiter='\t')):
  p=np.mean([[float(l[a+k]) for k in 'xyz'] for a in 'abc'],axis=0)
  p[1]+=.46
  if p[2]>5 or p[2]<-50:continue
  rows=t[(t[:,:,1].min(1)<p[1])&(t[:,:,1].max(1)>p[1])]
  delta=rows[:,:,[0,2]]-p[[0,2]]
  side=np.roll(delta,1,1)-delta
  near=np.clip(-(delta*side).sum(2)/np.maximum((side**2).sum(2),1e-8),0,1)
  gap=np.linalg.norm(delta+side*near[:,:,None],axis=2).min()
  if gap>.965:stations.append(p)
 for i in ['bfWin14D','bfWin14D2']:
  s=json.loads((live/(i+'-state.json')).read_text(encoding='utf-8-sig'))
  assert s['state']['cutscene'] and s['scene']['scene_id']==-1761263593
  xyz=lambda d:np.array([d[k] for k in 'xyz'])
  eye=xyz(s['camera']['position']);axis=xyz(s['camera']['direction'])
  assert abs(math.degrees(s['camera']['fov'])-78)<.01
  for d in (1.12,1.3,1.48):
   p=eye+axis*d;p[1]=.96;stations.append(p)
 # Forced samples in front of each column and at the throne
 T,A=readobj(vis)
 for i in range(6,16):
  verts=T[A==i].reshape(-1,3)
  p=(verts.max(0)+verts.min(0))/2
  p[0]+=(-2.6 if p[0]>0 else 2.6)
  p[1]=.96 if i not in (10,11) else 2.06
  stations.append(p)
 stations.extend([(0,2.06,-37.5),(0,2.06,-37.95),(0,2.06,-42.25)])
 np.savetxt(D/'positions.txt',np.unique(np.round(stations,4),axis=0),fmt='%.5f')
 print('sample positions',len((D/'positions.txt').read_text().splitlines()),'physical triangles',len(t))
 sys.exit(0)
T,A=readobj(vis)
# Actual rendered wall, throne, banners, columns and arch. Ignore unrelated
# exterior shells and cut off the underside of the raised floor.
sel=(T[:,:,1].max(1)>.94)&(T[:,:,1].min(1)<3.8)&(A!=22)
T,A=T[sel],A[sel]
shots=np.loadtxt(D/'shots.txt')
def tracetest(origin,end):
 a,b,c=T.transpose(1,0,2)
 e1=b-a;e2=c-a
 normal=np.cross(e1,e2)
 delta=origin-a
 s=-np.einsum('ij,ij->i',normal,delta)
 dir=end-origin
 hit=lambda v:np.einsum('ij,kj->ik',dir,v)
 denom=hit(normal)
 u=hit(np.cross(delta,e2))
 v=hit(np.cross(e1,delta))
 m=(np.abs(denom)>1e-8)&(u*denom>=0)&(v*denom>=0)&((denom-u-v)*denom>=0)
 m&=(s*denom>0)&(s*denom<denom*denom)
 i,j=np.where(m)
 return i,j
centers=np.unique(shots[:,:3],axis=0)
for span in [0,.28,-.28]:
 bad=[];objects=[]
 for pos in centers:
  x=shots[np.all(shots[:,:3]==pos,axis=1)]
  eye=x[:,7:]
  focus=pos+[0,.32,0]
  front=eye-focus;front[:,1]=0;front/=np.linalg.norm(front,axis=1)[:,None]
  # Test centre path, then one ray each side to cover a 56 cm lens.
  i,j=tracetest(focus,eye+span*np.cross(front,[0,1,0]))
  if len(i):bad.extend(x[np.unique(i)]);objects.extend(A[j])
 print('offset',span,'blocked paths',len(bad),'roots',np.unique(objects,return_counts=True))
 assert not bad, np.round(bad[:2],3)
angles=np.degrees(np.arccos(np.clip(((shots[:,7:]-shots[:,:3])[:,[0,2]]*shots[:,[3,5]]).sum(1)/np.linalg.norm((shots[:,7:]-shots[:,:3])[:,[0,2]],axis=1),-1,1)))
print('angles',np.unique(angles.round(1),return_counts=True))

# Bound the top of the head, chin and top of the capsule out to the full
# body radius. These are geometric proxies, not access to animated bones.
for field in [55,78,110]:
 subj=shots[(shots[:,6]==field)&(angles<.1)]
 center=subj[:,:3];forward=subj[:,3:6];eye=subj[:,7:]
 look=center+np.array([0,.32,0])-eye
 look/=np.linalg.norm(look,axis=1)[:,None]
 right=np.cross(look,[0,1,0]);right/=np.linalg.norm(right,axis=1)[:,None]
 up=np.cross(right,look)
 ht=[]
 for depth in [.45,.65,.95]:
  for dy in [.12,.66,.955,1.22]:
   q=center+depth*forward+[0,dy,0]-eye
   ht.extend(.5-.5*(q*up).sum(1)/((q*look).sum(1)*np.tan(np.radians(field/2))))
 print('FOV',field,'distance',round(float(np.linalg.norm((eye-center)[0,[0,2]])),2),'vertical proxy range',np.round([min(ht),max(ht)],3))
 assert min(ht)>.10 and max(ht)<.61

