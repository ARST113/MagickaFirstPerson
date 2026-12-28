from room import *
def material(r,i):
 return tx(r.r[i]) if r.r[i]['visible_in_game'] else '[hidden]'
def analyze(room):
 with open(here/(room.name+'-faces.txt'),'w')as fw:
  for i,t in room.t.items():
   if len(t)>3000:continue
   print('tree',i,material(room,i),file=fw)
   for j,q in enumerate(t):
    x,y,z=q.T;v=np.cross(q[1]-q[0],q[2]-q[0])
    area=np.linalg.norm(v)/2
    if area<.15:continue
    print(i,j,round(area,1),*np.round(v/max(area*2,1.e-7),2),' '.join(' '.join(map(str,p))for p in np.round(q,2)),file=fw)
def majorFaces(room,ids,limit=20):
 for i in ids:
  t=room.t[i]
  v=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]);area=np.linalg.norm(v,axis=1)/2.
  keys=np.flatnonzero(area>=limit)
  print(i,len(keys),material(room,i))
  for j in keys[:25]:
   print(j,round(float(area[j]),1),np.round(v[j]/(2*area[j]),2).tolist(),box(t[j]))
def walls(room,ids=None):
 from PIL import Image,ImageDraw
 t=np.concatenate([room.t[i]for i in ids]) if ids else room.static()
 nav=room.n;pts=room.p
 low=np.floor(nav[:,:,::2].min((0,1))/5)*5-5;high=np.ceil(nav[:,:,::2].max((0,1))/5)*5+5
 scale=min(23,int(825/max(high-low)))
 im=Image.new('RGB',tuple(np.round((high-low)*scale+30).astype(int)),(24,30,39));d=ImageDraw.Draw(im)
 def uv(p):return tuple(np.round((np.asarray(p)[::2]-low)*scale+15).astype(int))
 base=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])
 select=t[(np.linalg.norm(base[:,::2],axis=1)>.55)&(np.ptp(t[:,:,1],axis=1)>.65)&(t[:,:,1].max(1)>1.1)]
 for u in nav:
  d.polygon([uv(q)for q in u],fill=(32,55,67),outline=(55,124,145))
 for q in sorted(select,key=lambda x:x[:,1].max()):
  col=(74,113,80) if q[:,1].max()<2 else (97,115,91) if q[:,1].max()<5 else (189,143,78) if q[:,1].max()<8 else (222,186,100) if q[:,1].max()<11 else (254,221,167)
  pp=[uv(n)for n in q];d.line(pp+[pp[0]],col,2)
 for u in range(int(low[0]),int(high[0])+1,5):
  x=uv([u,0,0])[0]
  for y in range(10,im.height-5,10):d.point((x,y),(157,154,158))
  d.text((x-8,0),str(u))
 for v in range(int(low[1]),int(high[1])+1,5):
  y=uv([0,0,v])[1]
  for x in range(5,im.width-10,10):d.point((x,y),(157,154,158))
  d.text((0,y-6),str(v))
 for k,p in pts.items():
  if not (k.startswith(('trigger_exit','trigger_enter','trigger_vlad','poi_','start0','move0','exit','trigger_smith','camera','upper0','trigger_secret','back0'))):continue
  x,y=uv(p)
  d.ellipse((x-2,y-2,x+2,y+2),'red')
  d.text((x+3,y-6),k,fill='white',stroke_width=1,stroke_fill='black')
 im.save(here/(room.name+'-plan.png'))
if __name__=='__main__':
 for name,ids in {'ru_s2':[13,14,16,19,20,21,22,23,27,29,31], 'ru_s3':[3,5,7,10,15,18,20], 'ru_s3s':[0,1,2,5,15], 'ru_s4':[0,5,9,10,14,17], 'ru_s4s':[5,6,7,8,9]}.items():
  a=Room(name);analyze(a);walls(a,ids)

