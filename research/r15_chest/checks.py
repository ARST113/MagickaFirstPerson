from measure import *
import color
def compare():
 before=matrix_file('matrices.txt');after=matrix_file('matricesCandidate.txt')
 assert set(after)-set(before)=={'wc_s4','wc2_s1'} and len(before)==26
 for name in before:assert before[name]==after[name],name
 assert after['wc_s4']==after['wc2_s1']
 print('Previous',len(before),'captured scene layouts unchanged. Same geometry on both castle visits.')
 for name in ('wc2_s1','wc_s4'):
  a=yard(name)
  assert a.x.findtext('model')=='wc_s4'
  t=matrix_mesh(name,after[name])
  err=np.abs(a.mesh()-t).max()
  assert err<.00002
  assert not probe(a.n,t)
  print('  matrix max error %.8f; %d navigation triangles, no contacts.'%(err,len(a.n)))
 print(a.hash)
 return a,t
def contact(a,t):
 moving('wc_s4',t)
 native=np.concatenate([a.t[64][55:59],a.t[64][81:83],a.t[64][95:99],a.t[65][:2],a.t[64][169:181]])
 phys,slot=collision(a.name)
 for k in (1,2):
  floor=phys[slot==k]
  ids=np.flatnonzero((abs(floor[:,:,1]-9.41).max(1)<.25)&(floor[:,:,0].min(1)<-18)&(floor[:,:,2].max(1)>0))
  def mask(w):return {int(ids[i])for i,j in probe(floor[ids],w)}
  seen=mask(native);new=mask(t[:42])
  print('  physical floor slot',k,'count',len(ids),'native boundary overlaps',sorted(seen),'added',sorted(new-seen))
  assert new<=seen and not mask(t[42:-2])
 # Test the corridor from the well through the portal to the chest and secret trigger.
 route=np.array([camera('alderStaff15a')[0],a.p['yard_door'],camera('alderChest15a')[0],a.p['poi_box'],a.p['trigger_secretarea0']])
 route[:,1]=9.41
 for u,v in zip(route,route[1:]):
  along=v-u;n=np.cross(along,[0.,1.,0.]);n*=.64/np.linalg.norm(n)
  area=np.array([[u+n,v+n,u-n],[v+n,v-n,u-n]])
  assert not probe(area,t)
 for k in ['trigger_secretarea0','yard_door','poi_box','poi_sturdy','spawn_item0']:
  q=a.p[k].copy();q[1]=9.41
  assert not any(boxhit(z,q-[.70,.1,.70],q+[.70,2.1,.70])for z in t),k
 print('  Clear 1.28m corridor through gateway, all 5 locator bounds free.')
def colorcheck(a):
 if not (here/'Color.exe').is_file():color.compile()
 keys=[0,64,65,67]
 rec=color.inspect(a,keys)
 for k in keys:
  ids=np.unique(np.concatenate([np.arange(i,j)for r,sp,_,_ in a.pieces if r==k for i,j in sp]))
  ar=rec[k][0][ids]
  assert np.isfinite(ar['u']).all()
  values,c=color.luminance(a,k,ids,64,rec)
  if k in (0,64):
   assert c[:,:,:3].mean()>.35
   values=values[0]*(1-c[:,:,3])+values[1]*c[:,:,3]
  assert np.median(values)>20
  print('  native',k,tx(a.r[k]),'UV and texture samples present; median luminance %.1f'%np.median(values))
def coverage(a,t):
 # A screenshot's out-of-bounds horizon has a known flat color. Test its exact
 # pixel centers against the candidate triangles independently of the scene mask.
 origin=camera(names[0])[0]
 tests=[];areas=[];counts=[];controls=[]
 for name in names[:-1]:
  o,d=frame(name,1)
  assert np.max(abs(origin-o))<.0001
  rgb=np.asarray(Image.open(shots/(name+'.png'))).astype(int)[:,:,:3]
  void=np.all(np.abs(rgb-[36,56,63])<2,axis=2)
  tests.append(d[void])
  x,y=np.meshgrid(np.arange(0,800,2),np.arange(0,450,2))
  if not (here/(name+'-stone-2.npz')).is_file():grid(a,name,t)
  data=np.load(here/(name+'-stone-2.npz'))
  down=(data['d']>100)&(d[::2,::2,1]<0)
  if name=='chestGap15d':down&=x>198
  areas.append(d[::2,::2][down])
  counts.append(len(tests[-1]))
  counts.append(len(areas[-1]))
 mixed=np.concatenate([v for pair in zip(tests,areas) for v in pair])
 h,j=rays(t,origin[None,:],mixed)
 prev=0
 for n,name in enumerate(names[:-1]):
  count,native=counts[n*2:n*2+2]
  sl=slice(prev,prev+count)
  line=slice(prev+count,prev+count+native)
  miss=np.sum(j[0,sl]==-1);bypass=np.sum(j[0,line]==-1)
  print(' ',name,'screenshot void pixels',count,'remaining',miss,'geometric misses',native,'remaining',bypass)
  if miss:
   print('  sample',mixed[sl][j[0,sl]<0][:5])
  prev+=count+native
 print('  Total screenshot void',sum(counts[::2]),'2px grid baseline gaps',sum(counts[1::2]),'remaining',np.sum(j<0))
 assert np.min(h)>1.5
 assert (j>=0).all()
 o,d,h,k,f,j,rgb=grid(a,names[-1],t)
 print(' ',names[-1],'control frame changed samples',np.sum(j>=0))
 assert not (j>=0).any()
def closeup(a,t):
 # Downward fans from six additional eye positions, excluding the door.
 dirs=fan(np.arange(-106,53,.25),np.arange(-28,0,.5))
 mins=np.array([[-26.18,7.0],[-27.45,9.02],[-30.5,9.0],[-27.8,14.4],[-31,14],[-24,11.4]])
 for x,z in mins:
  o=np.array([x,11.17,z])
  source,_=relevant(a,o)
  d=dirs
  h,j=rays(source,o[None,:],d)
  gaps=d[j[0]==-1]
  qq,kk=rays(t,o[None,:],gaps)
  print('  x%.2f z%.2f %d / %d uncovered then %d missing'%(x,z,len(gaps),len(d),np.sum(kk<0)))
  assert not (kk<0).any()
if __name__=='__main__':
 a,t=compare()
 allview(a)
 contact(a,t)
 coverage(a,t)
 closeup(a,t)
 colorcheck(a)

