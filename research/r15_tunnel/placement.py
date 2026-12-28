from portaldata import *
def selected(v):
 ok=(np.abs(v[:,:,0])<=4.5)&(v[:,:,1]<10)&(v[:,:,2]<-.48)&(v[:,:,2]>-6)
 return np.flatnonzero(ok.any(1))
def moved(p,k):
 out=p.copy()
 z=p[...,2]
 ratio=np.where(z<-3,1,np.where(z<-1.5,.51,np.where(z<-.48,.175,0)))
 out[...,0]+=ratio*(-.08 if k==89 else .19*p[...,0]-.14)
 out[...,1]-=.215*ratio
 out[...,2]-=4.14*ratio
 return out
def pieces(a):
 for k in (8,12,89):
  v=local(a.t[k]);ids=selected(v)
  yield k,ids,v[ids],moved(v[ids],k)
def layout(a):
 keep=[];movedset=[]
 for k in (8,12,89):
  t=local(a.t[k]);ids=selected(t)
  clip=np.ones(len(t),bool);clip[ids]=False
  keep.append(t[clip&near(t,-15,15,-3,14,-10,8)])
  movedset.append(moved(t[ids],k))
 return np.concatenate(keep),np.concatenate(movedset)
def run():
 a=Room("mi_s1")
 for k,i,v,t in pieces(a):
  print(k,box(t),box(world(t)),probe(a.n,world(t))[:18])
  p=probe(a.n,world(v))
  print('  ordinary',len(p),p[:8])
 b,r=layout(a)
 d=fan(np.arange(90,271,2),np.arange(-88,89,2))
 eyes=np.array([[x,y,z]for x in (-2.32,-1,0,1.58,2.95)for y in (1.42,1.9,2.1)for z in (-.6,-1.7,-3.6,-4.52,-6.34)])
 h,j=rays(np.vstack([b,r]),eyes,d)
 print('gaps',np.sum(j<0),len(eyes)*len(d),'nearest',h.min())
 if np.sum(j<0):
  a1,d1=np.where(j<0)
  for m in np.unique(a1)[:5]:print(eyes[m],(j[m]<0).sum(),d[j[m]<0][0])
 o,d=frame(names[-1],2);p=local(o)
 h,j=rays(np.vstack([b,r]),p[None,:],d.reshape(-1,3)@axis)
 print('shot',np.sum(j<0),h.min(),np.median(h),h.max(),p)
if __name__=="__main__":run()

