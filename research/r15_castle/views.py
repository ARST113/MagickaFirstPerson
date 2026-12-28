from native import *
from PIL import Image
def test():
 rows=list(poses());B=scene(); print('structural triangles',len(B))
 ds=np.array([screen(yaw,pitch) for _,_,yaw,pitch in rows])
 xp=np.array([o for _,o,*_ in rows])[:,None]
 origins=xp+.15*ds
 def run(mesh):
  h,j=front.segments(mesh,origins.reshape(-1,3),ds.reshape(-1,3))
  return h.reshape(ds.shape[:-1])+.15, j.reshape(ds.shape[:-1])
 stat,_=run(B)
 h,j=run(np.r_[extra,extra[:,::-1]])
 closed,_=run(np.r_[slide[0],slide[0,:,::-1]])
 opened,_=run(np.r_[slide[-1],slide[-1,:,::-1]])
 shift=np.minimum(stat,opened)
 wall=room(1.,1.)
 print('tag  yaw  pitch   through arch   sky before/after    closed door hidden   RGB sky hits')
 counts=[]
 for idx,(tag,o,yaw,pitch)in enumerate(rows):
  d=ds[idx]; den=d[:,2]
  u=(-91.439-o[2])/np.where(abs(den)<1e-8,1.e-8,den)
  probe=o+d*u[:,None]
  test=(u>.15)&(probe[:,1]>2.466)&(distances(wall,probe).min(1)>.0001)
  old=shift[idx]; new=np.minimum(h[idx],old)
  ap=test&(old>=u-.001)
  op=(h[idx]+.0001<old)
  before=ap&(old>=375)
  after=ap&(new>=375)
  door=ap&(closed[idx]<375)
  hidden=(h[idx]<np.minimum(stat[idx],closed[idx]))&(closed[idx]<375)
  assert not np.any(hidden)
  assert not np.any((h[idx]+.0001<opened[idx])&(opened[idx]<375))
  pic=np.asarray(Image.open(live/('villageO'+tag+'.png')).convert('RGB'))[2::5,2::5,:].reshape(-1,3).astype(float)
  r,g,b=pic.T
  sky=(b>r+16)&(b>g+5)&(b>63)&(r>24)&(g>44)&(r>b*.45)&test
  print('%4s %5.1f %5.1f %8d       %5d %5d         %6d / %6d       %5d/%5d'%(tag,yaw,pitch,ap.sum(),before.sum(),after.sum(),hidden.sum(),door.sum(),(sky&op).sum(),sky.sum()))
  counts.append((before.sum(),after.sum()))
  assert op.any()
 assert np.sum(counts,0)[0]>800 and not np.sum(counts,0)[1]
 print('PASS all camera samples, no loss of door coverage')
if __name__=="__main__":test()
