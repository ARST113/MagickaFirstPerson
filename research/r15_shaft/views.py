from place import *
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
def fp(i,t):
 print(i,' '.join(','.join('%.2f'%v for v in x)for x in t))

shots=here.parent/"r13_run/live-3652"
manual={'shaftForward15E1':(179,-5),'shaftRear15E7':(60,26),'shaftRear15E8':(0,59),'shaftRear15E9':(32,-15)}
def xyz(d):return np.array([d[k]for k in 'xyz'])
def camera(name):
 if name in manual:
  data=camera('shaftRear15E6')
  return data[0],*manual[name],data[3]
 c=json.loads((shots/(name+"-state.json")).read_text(encoding="utf-8-sig"))["camera"]
 return xyz(c['position']),*np.degrees([c['yaw'],c['pitch']]),c["fov"]
def frame(name,step=2):
 p,yaw,pitch,fov=camera(name)
 xx,yy=np.meshgrid(np.arange(0,800,step)+.5,np.arange(0,450,step)+.5)
 d=fan([yaw],[pitch])[0];r=np.cross(d,[0,1,0]);r/=np.linalg.norm(r)
 up=np.cross(r,d)
 f=225/np.tan(fov/2)
 directions=d+(xx[:,:,None]-400)/f*r+(225-yy[:,:,None])/f*up
 return p,directions
def static_view(a):
 st=static(a.t,a.r)
 return np.concatenate(list(st.values())),np.concatenate([np.full(len(t),i)for i,t in st.items()]),np.concatenate([np.arange(len(t))for t in st.values()])
names=['shaftRear15E'+str(s) for s in range(2,10)]+['shaftForward15E1']
def allview(a,step=2,refresh=False):
 t,roots,ids=static_view(a)
 groups=[[n] for n in names]
 for group in groups:
  if all((here/(name+'-'+str(step)+'.npz')).exists()for name in group) and not refresh:continue
  pp=[];dd=[]
  for name in group:
   p,d=frame(name,step);pp.append(p);dd.append(d)
  assert np.max(np.ptp(pp,axis=0))<.0001
  h,j=rays(t,np.array(pp[:1]),np.array(dd).reshape(-1,3))
  h=h.reshape(np.array(dd).shape[:-1]);j=j.reshape(h.shape)
  for n,name in enumerate(group):
   z=np.where(j[n]<0,-1,roots[j[n]])
   face=np.where(j[n]<0,-1,ids[j[n]])
   np.savez_compressed(here/(name+'-'+str(step)+'.npz'),d=h[n],root=z,face=face)
def view(name,step=2):
 p,dirs=frame(name,step)
 data=np.load(here/(name+'-'+str(step)+'.npz'))
 return p,dirs,data['d'],data['root'],data['face']
def investigate(name,y0,y1,x0=0,x1=800):
 p,dirs,h,k,j=view(name)
 mask=k[y0//2:y1//2,x0//2:x1//2]
 print(name, 'mask misses',np.sum(mask==-1))
 for y in range(y0,y1,12):
  line=k[y//2,::5]
  print(y,''.join({0:'.',64:'#',3:'^',-1:' '}.get(i,'*')for i in line))
if __name__=="__main__":
 a=Room("mi_s3")
 allview(a)
 for name in names:print(name,camera(name))

