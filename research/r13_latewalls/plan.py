from data import *
from PIL import Image,ImageDraw,ImageFont
scl=4
rootsmap={'mi_s2':[18],'mi_s3':[4,5],'mi_s4':[17],'mi_s5BF':[31,30,62],'mi_s4H':[1]}
def sketch(name):
 tris,nav,pts,roots,tree,digest=model(name)
 t=np.concatenate([tris[i]for i in rootsmap[name]])
 low=np.floor(t[:,:,::2].min((0,1))/10)*10;hi=np.ceil(t[:,:,::2].max((0,1))/10)*10
 def uv(q):return tuple(((q[::2]-low)*scl+15).astype(int))
 im=Image.new('RGB',tuple(((hi-low)*scl+30).astype(int)),(24,30,39));d=ImageDraw.Draw(im)
 h=t[:,:,1].mean(1)
 for i in np.argsort(h):
  v=h[i];col=(37,44,55) if v<0 else (46,65,58) if v<3 else (79,88,60) if v<5 else (97,101,79)if v<7 else(169,135,81)if v<10 else(226,173,77)if v<13 else (251,228,175)
  d.polygon([uv(q)for q in t[i]],col)
 for a in nav:
  d.polygon([uv(q)for q in a],outline=(79,179,187))
 for u in range(int(low[0]),int(hi[0]),10):
  x=uv(np.array([u,0,0]))[0]
  for y in range(10,im.height-5,10):d.point((x,y),(157,154,158))
  d.text((x-8,0),str(u))
 for v in range(int(low[1]),int(hi[1]),10):
  y=uv(np.array([0,0,v]))[1]
  for x in range(5,im.width-10,10):d.point((x,y),(157,154,158))
  d.text((0,y-6),str(v))
 for k,p in pts.items():
  if not (k.startswith(('trigger_exit','trigger_secret','poi_','start0','starta0','move0','trigger_checkpoint','spawn_lock','spawn_warlock5','spectate_warlock','exit','wobbly'))):continue
  x,y=uv(p)
  d.ellipse((x-2,y-2,x+2,y+2),'red')
  d.text((x+3,y-6),k,fill='white',stroke_width=1,stroke_fill='black')
 im.save(here/(name+'-plan.png'))
if __name__=='__main__':
 for n in rootsmap:sketch(n)

