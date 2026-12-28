from room import *
def section(a,y,roi=None):
 import collections
 lines=collections.defaultdict(list)
 for k,t in static(a.t,a.r).items():
  if roi and k not in roi:continue
  sub=t[(t[:,:,1].min(1)<=y)&(t[:,:,1].max(1)>y)]
  for f in sub:
   p=[]
   for b,c in zip(f,f[[1,2,0]]):
    if (b[1]<=y)==(c[1]<=y):continue
    u=(y-b[1])/(c[1]-b[1]);p.append((b+(c-b)*u)[::2])
   if len(p)==2 and np.linalg.norm(p[0]-p[1])>.001:lines[k].append(p)
 return lines
def mainsect(a,y,scale=7,roi=None):
 from PIL import Image,ImageDraw
 t=np.concatenate([a.n.reshape(-1,3),np.array(list(a.p.values()))])
 low=np.floor(t[:,::2].min(0)/5)*5-10;high=np.ceil(t[:,::2].max(0)/5)*5+10
 w,h=np.round((high-low)*scale+30).astype(int)
 im=Image.new('RGB',(w,h),(24,30,39));d=ImageDraw.Draw(im)
 def uv(p):return tuple(np.round((np.asarray(p)-low)*scale+15).astype(int))
 for q in a.n:d.polygon([uv(u[::2])for u in q],fill=(32,55,67),outline=(55,124,145))
 for k,lines in section(a,y,roi).items():
  for p,q in lines:d.line([uv(p),uv(q)],fill=(248,212,129),width=2)
 for u in range(int(low[0]),int(high[0])+1,5):
  x=uv([u,0])[0]
  for v in range(int(low[1]),int(high[1])+1,5):
   z=uv([0,v])[1]
   d.point((x,z),(216,216,216))
   if u==low[0]:d.text((0,z-6),str(v))
  d.text((x-8,0),str(u))
 for k,p in a.p.items():
  if k.startswith(('ru_','sp_','dwarf','trigger','player')):continue
  x,y1=uv(p[::2]);d.ellipse((x-1,y1-1,x+1,y1+1),'red')
 im.save(here/(a.name+'-section-'+str(y)+'.png'))
if __name__=='__main__':
 for name,ys in [('ru_s2',[-1,5,12,22,35]),('ru_s3',[1.5,4,8,14,18]),('ru_s4',[3,13])]:
  a=Room(name)
  for y in ys:mainsect(a,y)

