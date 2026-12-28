from verify import *
origin=np.array([51.5095,0,-275.1161]);axis=basis(8.36)
def local(v):return (v-origin)@axis
def world(v):return v@axis.T+origin
def near(t,minx=-11,maxx=11,miny=-2,maxy=10,minz=-18,maxz=4):return ((t.min(1)<[maxx,maxy,maxz])&(t.max(1)>[minx,miny,minz])).all(1)
def inspect():
 a=Room("mi_s1")
 for k,v in a.p.items():
  q=local(v)
  if np.linalg.norm(q)<15:print(k,q.round(2))
 print('cam',local(camera(names[-1])[0]))
 t=local(a.n)
 print('nav')
 for i in np.flatnonzero(near(t)):fp(i,t[i])
 print('static')
 for i,t in a.t.items():
  v=local(t);ids=np.flatnonzero(near(v))
  if len(ids):print(i,len(ids),tx(a.r[i]),box(v[ids]),sortedRanges(ids)[:12])
 ct,slots=collision(a.name)
 print('physics')
 for s in np.unique(slots):
  v=local(ct[slots==s]);ids=np.flatnonzero(near(v))
  if not len(ids):continue
  print(s,len(ids),box(v[ids]))
  for i in ids[:12]:fp(i,v[i])
if __name__=="__main__":inspect()

