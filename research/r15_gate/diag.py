from scan import *
a=Scene('sw_s2')
u=basis(15)
v=basis(25)
def local(k):
 return a.t[k]@u
def inspect(t):
 return t[:,:,0].min(axis=1), t[:,:,0].max(axis=1),t[:,:,1].min(axis=1),t[:,:,1].max(axis=1),t[:,:,2].min(axis=1),t[:,:,2].max(axis=1)
def cut(t,x1,x2,y1,y2,z1,z2):
 x,X,y,Y,z,Z=inspect(t)
 return (x<=x2)&(X>=x1)&(y<=y2)&(Y>=y1)&(z<=z2)&(Z>=z1)
def ranges(ids):
 from itertools import groupby
 for p,q in groupby(enumerate(ids),lambda z:z[0]-z[1]):
  a=[n for _,n in q];yield int(a[0]),len(a)
def review(axis=u,x=-32.7,w=2.7,z=-69.3,d=4.8):
 for prefix,sets in [('nav',{'nav':a.n}),('phy',a.phys),('mesh',a.t)]:
  for k,tr in sets.items():
   t=tr@axis; ids=np.where(cut(t,x-w,x+w,-2.5,6,z-d,z+d))[0]
   if not len(ids):continue
   print(prefix,k,len(ids),box(t[ids]),str(list(ranges(ids)))[:140])
def show(k,ids,axis=u,full=False):
 for i in ids:
  t=a.t[k][i]@axis
  c=a.u[k][i]
  print(i,box(t),c[:,4].round(2),c[:,7].round(2))
  if full:print(t.round(5),c[:,:2].round(3))
if __name__=="__main__":
 print([(k,(a.p[k]@u).round(3).tolist()) for k in ('trigger_monastery','monastery','doors_phys')])
 print([(k,(a.p[k]@v).round(3).tolist()) for k in ('trigger_crypt','crypt','spawn_crypt')])
 print('current',np.array([-14.98182,2.18334,-70.61348])@u)
 print('gate',box(a.t[9][0]@u))
 for k in (6,9,12):
  print(k,len(a.t[k]),a.r[k]['vertex_count'],a.r[k]['vertex_stride'],a.m[k])

