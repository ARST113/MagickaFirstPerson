from shape import *
from gate import nav_test,sample_test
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

origin=np.array([-22,0,9]);axis=basis(-33)
def local(v):return (v-origin)@axis
def world(v):return v@axis.T+origin
class Niche:
 def __init__(self):
  self.name='mi_s1'
  self.pieces=[]
  self.t=local(load(self.name)[0][5])
 def put(self,ranges,scale,pos,comment=''):
  t=np.concatenate([self.t[i:i+k]for i,k in ranges])*np.array(scale)+np.array(pos)
  self.pieces.append((t,ranges,scale,pos,comment))
 def mesh(self):return np.concatenate([t[0]for t in self.pieces])
def pocket():
 a=Niche()
 a.put([(966,42)],(3.35,2.46,4.61),(-1.30,.14,-8.97),'Extend the arched mouth into the physical alcove.')
 a.put([(966,12)],(4.10,.28,4.55),(-1.34,-.6,-8.90),'Keep the floor level with the item and ambush collision floor.')
 a.put([(890,6),(909,1)],(5.45,3.8,.85),(-.98,.74,-6.66),'Reuse the original rock end behind the ambush.')
 return a
def qtest(a,full=False):
 t,n,p,r,x,h=load(a.name)
 old=static(t,r)
 q0=np.array([p['spawn_item0'],p['spawn_ambush']])
 q=local(q0)
 exits=local(n[[341,342,343,349]].mean(1))
 floor=sample(a.mesh(),np.arange(len(a.mesh())),np.vstack((q,exits)))
 print('floor',[(int(i),round(float(g),3))for i,g in floor])
 print('hero',exits.round(2))
 print('mesh',box(a.mesh()))
 eyes=np.vstack([q+[0,1.25,0],exits,exits-[0,.62,0]])
 ds=fan(np.arange(0,359,3),np.arange(-88,89,4))
 if not full:old={5:old[5]}
 old=np.concatenate(list(old.values()))
 h,j=rays(local(old),eyes,ds)
 v,k=rays(a.mesh(),eyes,ds)
 for i in [0,1,2,3,4,5]:
  gaps=(k[i]<0)&(j[i]<0)
  print(i,'prior',int((j[i]<0).sum()),'after',int(gaps.sum()),'back',int((gaps&(ds[:,2]<0)).sum()),'closest',round(float(v[i].min()),2),'hits closer',int((v[i]<h[i]).sum()))
 if full:nav_test(a.name,world(a.mesh()),1.2)
 return eyes,ds,h,j,v,k
if __name__=='__main__':qtest(pocket(),True)

