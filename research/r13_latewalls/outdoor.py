from shape import *
def collision(name):
 path=next((here.parent/'r8_native_collision_all/collider_obj_y_up').glob('*_'+name+'.obj'))
 v1=[[0,0,0]];ids=[];slot=[]
 for l in path.read_text().splitlines():
  if l.startswith('o '):r=int(l.split('_')[-1]) if 'collision_slot_' in l else 99
  elif l.startswith('v '):v1.append([float(c)for c in l.split()[1:]])
  elif l.startswith('f '):
   ids.append([int(c.split('/')[0])for c in l.split()[1:]])
   slot.append(r)
 return np.array(v1)[np.array(ids)],np.array(slot)
def nearest_edges(t,points):
 a=t[:,:,[0,2]]
 v=a[:,[1,2,0]]-a
 norm=np.maximum(np.sum(v*v,axis=2),1.e-9)
 for p in points:
  r=p[::2]-a
  f=(r*v).sum(2)/norm
  d=np.linalg.norm(r-v*np.clip(f,0,1)[:,:,None],axis=2)
  yield float(np.min(d))

def tower(name):
 t,n,p,r,x,h=load(name)
 v=static(t,r)
 m=np.concatenate(list(v.values()))
 keys=np.concatenate([np.full(len(q),k)for k,q in v.items()])
 locs=['loop0','loop1','loop2','loop3']
 q=np.array([p[k]for k in locs])
 floor=sample(m,keys,q)
 assert all(i==17 and 0<gap<.20 for i,gap in floor)
 print('Tower entry. All four loop spawns are supported by native woodboards tree 17.')
 sa=np.array([-15,0,15,30,45,65,88])
 rd=fan(np.arange(0,359,5),sa)
 origin=q+[0,.62,0]
 d,j=rays(m,origin,rd)
 stat=d.reshape(len(locs),len(sa),-1)
 frames={k:np.full_like(stat,375)for k in ['first','last']}
 for key,label,pitch,yaw,gap in csv.reader(open(here/'tower.tsv'),delimiter='\t'):
  idx=(locs.index(key),list(sa).index(int(pitch)),int(yaw)//5)
  state=frames[label.split('@')[1]]
  state[idx]=min(state[idx],float(gap))
 print('Open directions by pitch',sa.tolist(),'of',len(q)*72,'per row')
 for key in ['first','last']:
  view=np.minimum(stat,frames[key])
  print('Tower static plus',key,'animation sample',(view>=375).sum((0,2)))
 assert (frames['first']<stat).any()
 assert np.max(np.minimum(stat,frames['first']))<375
 assert np.min(np.minimum(stat,frames['last'])[:,5:])>=375
 loc=p['poi_alchemist'];target=p['camera_hole']
 d=target-loc
 print('Alchemist to camera_hole',np.round(d,2),'pitch deg',round(np.degrees(np.arctan2(d[1],np.linalg.norm(d[::2]))),1))
def outdoors():
 for name in ['wc2_s1','wc2_s2','mi_s1']:
  t,n,p,r,x,h=load(name)
  assert x.findtext('Indoor','false').lower()=='false'
  v=static(t,r);m=np.concatenate(list(v.values()))
  samples=sample(m,np.arange(len(m)),n.mean(1)+[0,.62,0])
  missing=[i for i,(k,d)in enumerate(samples)if d>3]
  print(name,x.findtext('model'),len(n),'nav surfaces, static gaps >3m',missing)
  if name.startswith('wc2'):
   assert not missing and x.findtext('model') in ('wc_s4','wc_s5')
  else:
   assert missing==[5,343,349]
   assert next(nearest_edges(t[69],[n[5].mean(0)]))<.075
   print('Nav point 5 is 7.42 cm from an existing plank on the drawbridge, intentionally left as-is.')
  if name=='wc2_s1':tower(name)
  if name=='wc2_s2':
   assert x.find('.//OnInteract[@locator="poi_smallgate"]') is not None
   print('Native smallgate, barricade, tents and large gate animation present.')
 transition=[]
 for name in scenes[2:]:
  tree=load(name)[4]
  transition.extend((name,s.attrib['scene'])for s in tree.iter() if s.tag.lower()=='changescene')
 print('Active chapter-eight transitions',transition)
 assert not any(b.lower()=='mi_s4h' for a,b in transition)
 assert ('mi_s4H','mi_s5HBF') in transition and not (levels/'Mines/mi_s5HBF.xml').exists()
if __name__=='__main__':outdoors()

