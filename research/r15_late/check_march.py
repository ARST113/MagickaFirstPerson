from locate import *
def rays(t,e,d):return front.rays(np.concatenate((t,t[:,::-1])),e,d)
def prism_contact(tri,nav):
 # SAT for the full triangular prism, excluding degenerate axes.
 d=np.array([[0,-.05,0],[0,2.1,0]])
 vertices=(nav[:,None]+d).reshape(-1,3)
 e=nav-nav[[1,2,0]]
 g=tri-tri[[1,2,0]]
 z=np.array([0,1.,0])
 axes=np.vstack([np.cross(e[0],e[1]),np.cross(g[0],g[1]),np.cross(e,z),np.cross(np.vstack([e,z])[:,None,:],g).reshape(-1,3)])
 p,q=axes@tri.T,axes@vertices.T
 return not (((p.max(1)+1.e-6)<q.min(1))|((q.max(1)+1.e-6)<p.min(1))).any()

def probe(n,t):
 lower=t.min(1);upper=t.max(1);bad=[]
 for i,p in enumerate(n):
  lo=p.min(0)-[0,.05,0]
  hi=p.max(0)+[0,2.1,0]
  for j in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
   if prism_contact(t[j],p):bad.append((i,int(j)))
 return bad
def matrix_file(file):
 return dict(block.split('\n',1) for block in (here/file).read_text().split('scene=')[1:])
def boxhit(t,lo,hi):
 if (t.max(0)<lo).any() or (t.min(0)>hi).any():return False
 edge=t-t[[1,2,0]]
 test=np.vstack([np.cross(edge[0],edge[1]),np.cross(edge[:,None,:],np.eye(3)).reshape(-1,3)])
 projection=test@(t-.5*(lo+hi)).T
 reach=np.abs(test)@(.5*(hi-lo))
 return not ((projection.min(1)>reach+1.e-6)|(projection.max(1)<-reach-1.e-6)).any()
def moving(name,t):
 count=0;bad=[];swept={}
 lower=t.min(1);upper=t.max(1)
 for row in csv.DictReader(open(here/'parts.tsv'),delimiter='\t'):
  if row['model']!=name or int(row['triangles'])==0:continue
  count+=1
  lo,hi=np.array([float(row[k]) for k in ('x0','y0','z0','x1','y1','z1')]).reshape(2,3)
  swept.setdefault(row['part'].split('@')[0],[]).append((lo,hi))
  for i in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
   if boxhit(t[i],lo,hi):bad.append((row['part'],int(i)))
 for name,boxes in swept.items():
  for k in range(len(boxes)-1):
   lo=np.array(boxes[k:k+2])[:,0].min(0);hi=np.array(boxes[k:k+2])[:,1].max(0)
   for i in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
    if boxhit(t[i],lo,hi):bad.append((name+' union '+str(k),int(i)))
 if swept:print(sum(len(a)-1 for a in swept.values()),'consecutive pairs of frame bounds checked.')
 print(count,'animation pose bounds, intersections',len(bad))
 assert not bad,bad[:10]
def paths(a,t):
 p=a.p;name=a.name
 checked=[]
 def pair(src,dst):
  if src not in p or dst not in p:return
  q=p[src];v=p[dst]
  checked.append((q,v,src+' -> '+dst))
 for i in range(4):
  s=str(i)
  for prefix,target in [('start','move'),('upper','uppermove'),('back','moveback'),('move','move2_')]:
   pair(prefix+s,target+s)
 for k in p:
  if name=='ru_s4' and k.startswith('spawn_warrior'):
   # Four straight spawn-to-destination segments cut through the unmodified
   # masonry. Model the walk through the native open gate at nav59 as well.
   goal='move_'+k[6:]
   gate=a.n[59].mean(0)
   checked.extend([(p[k],gate,k+' -> open gate'),(gate,p[goal],goal+' from open gate')])
   for elem in a.x.iter():
    if elem.attrib.get('area')==k:
     for step in elem:
      target=step.attrib.get('position')
      if target in ('move_up','move_down'):checked.append((p[k],p[target],k+' -> '+target))
  elif k.startswith('spawn_'): pair(k,'move_'+k[6:])
 for key in ['trigger_exit','trigger_exit2','trigger_smith','trigger_move','trigger_secret','fire0','fire1','fire2','poi_fire','poi_moose','spawn_smith','spawn_item0','spawn_outdoors1','spawn_outdoors0','cog','camera_gates','camera_backup','camera_focus','fafnir_spawn','spawn_vlad','spawn_captain0','move_catch','remove_point','exit','upper']:
  if key not in p:continue
  q=p[key];e=a.n.mean(1)+[0,.62,0]
  nearest=np.argsort(np.linalg.norm(e-q,axis=1))[:2]
  for i in nearest:checked.append((q,e[i],key+' to nav'+str(i)))
 for n in a.x.iter():
  target=n.attrib.get('target')
  if n.tag.lower()!='cameramove' or target not in p:continue
  q=p[target];off=np.array(n.attrib.get('offset','0,0,0').split(','),float)@a.axis
  if np.linalg.norm(off)>1e-4:checked.append((q,q+off,target+' offset'))
 h,j=rays(t,np.array([a for a,b,n in checked]),np.array([b-a for a,b,n in checked]))
 bad=np.flatnonzero(np.diag(h)<=1.)
 assert not len(bad),[(checked[i][2],int(j[i,i]))for i in bad]
 print(len(checked),'scripted paths, interactions and camera offsets clear.')
 if name=='ru_s4':
  q=np.array([p['spawn_warrior'+str(i)]for i in range(6)])
  d=np.array([p['move_warrior'+str(i)]for i in range(6)])-q
  h,j=rays(t,q,d)
  v,k=rays(a.t[0][692:714],q,d)
  hits=h.diagonal()<=1
  assert not (hits & (v.diagonal()>1)).any()
  delta=(v.diagonal()-h.diagonal())*np.linalg.norm(d,axis=1)
  assert np.max(np.abs(delta[hits]),initial=0)<.15
  print('Direct chords through existing corridor sides',np.flatnonzero(hits),'new obstructions 0')


def layout():
 def rows(k):
  return {n: np.loadtxt(io.StringIO(v)) for n,v in matrix_file(k).items()}
 base={k:w for k,w in rows("matricesTunnel.txt").items() if k.startswith("ru_")};before=rows("Before.txt");after=rows("After.txt")
 assert before.keys()==after.keys()==base.keys()
 for n in base:
  assert np.array_equal(before[n][:,:21],base[n])
  assert np.array_equal(before[n][:,:21],after[n][:,:21])
  if n!='ru_s4': assert np.array_equal(before[n],after[n])
 print('All',len(base),'Ruins scene matrices, source ranges and bounding boxes unchanged. Other rooms also retain material choices.')
 candidate=after["ru_s4"]
 changed=candidate[:,21]!=before["ru_s4"][:,21]
 assert changed.any() and np.all(candidate[changed,21]==0) and np.all(before["ru_s4"][changed,21]==1)
 return candidate,changed
def verify():
 matrix,changed=layout()
 a=Scene("ru_s4");z=a.axis=local(a.name)
 source=(here/'Proposed.cs').read_text(encoding="utf-8-sig")
 assert a.hash in source and 'new SceneLayout("ru_s4",true,RuinsArmy,RuinsArmyDigest)' in source
 assert a.r[6]['index_start']==0 and a.r[6]['primitive_count']==92 and not tx(a.r[6]) and np.all(a.m[6][-1][:,:3]==0)
 for k,f,t in matrix[changed,:3].astype(int):
  assert k==0 and t==2 and f in (266,310)
  q=a.u[k][f:f+2]
  assert np.all(q[:,:,4:7]==1) and np.all(q[:,:,7]==(f==266)) and np.allclose(q[:,:,0:2],q[:,:,2:4])
 print(np.sum(changed),'wall and slab ranges retain native RGB and layer weights 0/1',tx(a.r[0]))
 def idx(p):return np.fromfile(here/p,dtype='<u2').reshape(-1,3)
 i0,i1=idx("maskIndex.bin"),idx("replacement.bin")
 keep=np.all(i0==i1,axis=1)
 mask=np.flatnonzero(~keep)
 assert np.array_equal(mask,np.r_[48:56,84:86,88:92])
 assert (i1[~keep]==i0[~keep,:1]).all()
 xyz=np.fromfile(here/'maskVertices.bin',dtype='<f4').reshape(-1,22)[:,:3]
 assert np.allclose(xyz[i0],a.t[6],atol=.000001)
 assert (a.t[6][mask]@z)[:,:,0].min()>19.7
 print('XNB',len(xyz),'vertices,',len(i0),'original triangles,',len(mask),'suppressed',mask,'remaining',sum(keep))
 tiles=np.concatenate([b[3]for b in a.blocks])
 assert not probe(a.n,tiles)
 print(len(a.n),'navigation triangles and',len(tiles),'lining triangles verified.')
 moving(a.name,tiles);paths(a,tiles)
 e,d,h,r,j,s=a.data()
 t,b,f=a.mesh(); visible=~((b==6)&np.isin(f,mask))
 assert visible.sum()==len(b)-14
 def ray(E,D):
  return cast(t[visible],b[visible],f[visible],E,D)
 h1,r1,j1=ray(e,d)
 black=(r==6)&np.isin(j,mask)
 print('Samples',r1.size,'gaps',np.sum(r1==-1),'original mask',np.sum(black),'remaining mask',np.sum(black&(r1==6)))
 assert np.all(r1!=-1)
 assert np.array_equal(r1[~black],r[~black]) and np.allclose(h1[~black],h[~black])
 for k,n in Counter(r1[black]).most_common():
  material=tx(a.r[k if k>=0 else a.blocks[-k-2][0]])
  assert material and k!=-1
  print(int(k),n,material)
 target=np.argwhere(black)
 assert target.size>0
 corners=[a.p[name] for name in ('start0','start1','start2','start3','move0','move1','move2','move3','move_up','move_down','move_middle')]
 corners.extend([e[np.argmax(black.sum(1))]-[0,.87,0]])
 corners=np.asarray(corners)+[0,.87,0]
 directions=front.fan(np.arange(-180,180,2),np.arange(-88,89,4))
 h2,r2,j2=ray(corners,directions)
 assert (r2!=-1).all()
 print('Full sphere including gates, starts and army path',r2.size,'additional rays clear.')
 for u in [a.p['start0']+[0,.87,0],a.p['move0']+[0,.87,0],e[np.argmax(black.sum(1))]]:
  D=front.fan(np.arange(-5,96,1),np.arange(-58,12,1))
  hb,rb,jb=cast(t,b,f,np.array([u]),D)
  ha,ra,ja=ray(np.array([u]),D)
  print('FOV sample',u.round(2),'yaw 45 pitch -23 near mask before',round(100*np.mean((rb==6)&np.isin(jb,mask)),2),'% after',round(100*np.mean((ra==6)&np.isin(ja,mask)),2),'%')
if __name__=="__main__":verify()
