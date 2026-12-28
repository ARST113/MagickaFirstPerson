from shape import *
angles={'sw_s2S':46.9,'sw_s3':20,'sw_s6':45,'sw_s7BF':45}
class Room:
 def __init__(self,name):
  self.name=name
  t,n,p,self.r,self.x,self.hash=load(name)
  self.angle=angles[name]
  self.axis=basis(self.angle)
  self.t={i:a@self.axis for i,a in t.items()}
  self.n=n@self.axis
  self.p={k:v@self.axis for k,v in p.items()}
 def world(self,t):return t@self.axis.T
 def static(self):return np.concatenate(list(static(self.t,self.r).values()))
 def bounds(self):
  print(self.name,box(self.n))
  for i,t in self.t.items():
   if i>9:break
   print(i,' '.join(tx(self.r[i]).split(',')[:1]),box(t))
  print('loc',[(k,v.round(2).tolist())for k,v in self.p.items() if k.startswith(('poi_','start0','move0','trigger_exit','trigger_enter','trigger_intro','exit','camera','vlad','trigger_left','trigger_right'))])

