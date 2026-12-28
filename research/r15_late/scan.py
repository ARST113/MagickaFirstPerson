from extract import *
import front
from collections import Counter
import math
def group(tr):return np.concatenate([t for t in tr.values()]),np.concatenate([np.repeat(k,len(v)) for k,v in tr.items()]),np.concatenate([np.arange(len(v)) for v in tr.values()])
def matrices(name,t):
 if name not in indoor:return []
 base=here.parent/"r14_final/Tunnel.cs";working=here/"Original.cs"
 assert base.read_text(encoding="utf-8-sig")==working.read_text(encoding="utf-8-sig")
 rows=np.loadtxt(io.StringIO(dict(b.split('\n',1) for b in (here/'matricesTunnel.txt').read_text().split('scene=')[1:])[name]))
 blocks=[]
 for k,row in enumerate(rows):
  root,start,n=map(int,row[:3])
  block=t[root][start:start+n]@row[3:12].reshape(3,3)+row[12:15]
  assert (block>=row[15:18]).all()and(block<=row[18:21]).all()
  blocks.append((root,start,n,block))
 return blocks
def samples(n):
 w=[[1/3]*3,[.9,.05,.05],[.05,.9,.05],[.05,.05,.9],[.05,.475,.475],[.475,.05,.475],[.475,.475,.05]]
 return (np.array(w)@n).reshape(-1,3)
def project(a,p):
 u,v= a[:,1]-a[:,0],a[:,2]-a[:,0]
 q=p-a[:,0]
 dot=lambda u,v:np.sum(u*v,1)
 aa,ab,bb,qa,qb=dot(u,u),dot(u,v),dot(v,v),dot(q,u),dot(q,v)
 den=aa*bb-ab*ab
 x=(qa*bb-qb*ab)/den;y=(qb*aa-qa*ab)/den
 return np.array([1-x-y,x,y]).T
def measure(a,eyes,ds,r,j,h):
 shade=np.ones(h.shape,dtype=np.float32)
 for root in set(r.flatten()):
  if root<0:continue
  info=a.m[root]
  color=info[-1][0,:3].max()
  if info[7]:color=max(color,info[-1][1,:3].max())
  if not info[4]or info[10]or color<.01:
   shade[r==root]=1 if info[10]else color;continue
  x,y=np.where(r==root)
  ids=j[x,y]
  jump=eyes[x]+ds[y]*h[x,y,None]
  bary=project(a.t[root][ids],jump)
  rgb=(a.u[root][ids,:,4:7]*bary[:,:,None]).sum(1)
  shade[x,y]=rgb.max(1)*color
 return shade
class Scene:
 def __init__(self,name):
  self.name=name
  self.t,self.n,self.p,self.r,self.x,self.hash=model(name)
  self.m,self.u,self.phys=read(name)
  self.blocks=matrices(name,self.t)
  for k,v in self.t.items():assert len(v)==len(self.u[k])
  self.dt={k:t for k,t in self.t.items() if self.r[k]['visible_in_game']and self.r[k]['effect']=='RenderDeferredEffect'}
 def mesh(self,ignore=()):
  orig={k:t for k,t in self.dt.items()if k not in ignore}
  t,r,j=group(orig)
  if self.blocks:
   addon={-2-i:block[3] for i,block in enumerate(self.blocks)}
   v,s,k=group(addon)
   t,r,j=np.concatenate((t,v,v[:,::-1])),np.r_[r,s,s],np.r_[j,k,k]
  return t,r,j
 def data(self):
  f=np.load(here/(self.name+'-scan.npz'))
  return [f[k]for k in ('eyes','ds','h','r','j','shade')]
def cast(t,r,j,eyes,d):
 h,y=front.rays(t,eyes,d)
 return h,np.where(y<0,-1,r[y]),np.where(y<0,-1,j[y])
def run(a):
 name=a.name
 t,r,j=a.mesh()
 if name in indoor:
  d=front.fan(np.arange(-180,180,4),[-85,-72,-59,-46,-35,-26,-18,-12,-6,-2,0,3,7,13,22,32,46,61,72,85])
  eyes=samples(a.n)+[0,.87,0]
 else:
  d=front.fan(np.arange(-180,180,6),[-80,-55,-35,-20,-12,-6,-2,0,3,7,13,22,32])
  eyes=a.n.mean(1)+[0,.87,0]
 h,r,j=cast(t,r,j,eyes,d)
 shade=measure(a,eyes,d,r,j,h)
 np.savez_compressed(here/(name+'-scan.npz'),eyes=eyes,ds=d,h=h,r=r,j=j,shade=shade)
def yaw(v):return round(np.degrees(np.arctan2(v[0],v[2])))
def pitch(v):return round(np.degrees(np.arcsin(v[1])))
def desc(a):
 eyes,d,h,r,j,shade=a.data()
 print(a.name, r.size,'miss',int(np.sum(r==-1)),'below',np.sum((r==-1)&(d[:,1]<0)),'mod',np.sum(r<-1),'RGB <.03',np.sum(shade<.03),'RGB <.20',np.sum(shade<.20))
 for key in sorted(set(r[shade<.20])):
  mask=(r==key)&(shade<.2)
  i,l=np.where(mask)
  ix=i[len(i)//2]
  top=int(np.argmax(mask.sum(1)))
  iy=np.flatnonzero(mask[top]);q=iy[len(iy)//2]
  print(' ',key,tx(a.r[key]),int(np.sum(mask&(shade<.03))),len(i),'low',int(len(iy)),'worst',eyes[top].round(2),'toward',yaw(d[q]),pitch(d[q]),'at',box(eyes[i]+d[l]*h[i,l,None]))
if __name__=="__main__":
 for name in swamps:
  a=Scene(name)
  if not (here/(name+'-scan.npz')).exists():run(a)
  desc(a); sys.stdout.flush()

