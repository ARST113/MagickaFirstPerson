from candidate import *
def navcheck():
 e,d,h,r,j,s=a.data()
 h1,r1,j1=cast(*after,e,d)
 m=(r==9)&np.isin(j,changed)
 print('nav samples',h.size,'old mask',m.sum(),'new uncovered',np.sum(m&(r1==-1)),'outside changes',np.sum((r1!=r)&~m))
 if np.any((r1!=r)&~m):
  p,q=np.where((r1!=r)&~m)
  print('other',Counter(zip(r[p,q].tolist(),j[p,q].tolist())).most_common(10),'now',Counter(r1[p,q].tolist()).most_common())
  for i,t in zip(p[:8],q[:8]):print(e[i].round(2),(e[i]@u).round(2),r[i,t],j[i,t],r1[i,t],j1[i,t],d[t].round(2))
 np.savez_compressed(here/'nav-legs.npz',h=h1,r=r1,j=j1)
def walk():
 x=np.array([-33.099,-34.27,-31.49])
 eye=np.linspace(-65.5,-75.5,50)
 ls=np.array([[p,2.13,q]for p in x for q in eye])
 ls=np.vstack((ls,np.linspace(grab(36)[0][0]@u,a.p['monastery']@u+[0,1.3,0],26)))
 D=front.fan(np.arange(-180,180,4),np.arange(-87,88,5))
 t,r,j=after
 short=cut(t@u,-38,-27,-.6,6,-79,-60)
 h1,r1,j1=cast(t[short],r[short],j[short],ls@u.T,D@u.T)
 test=(D[:,2]<-.00001)&(ls[:,2:3]<-66.8)
 print('tunnel',test.sum(),'gaps',np.sum(test&(r1==-1)),'into unrelated original content',Counter(r1[test].tolist()))
 ids=(test&(r1>=0))&~((r1==6)&(j1>=403)&(j1<=422))
 print('other',Counter(zip(r1[ids].tolist(),j1[ids].tolist())).most_common(10))
 p,q=np.where(ids|(test&(r1==-1)))
 for i,t in zip(p[:8],q[:8]):print(ls[i].round(3),r1[i,t],j1[i,t],D[t].round(3))
 np.savez_compressed(here/'in-legs.npz',h=h1,r=r1,j=j1,eyes=ls,d=D)
if __name__=="__main__":walk();navcheck()

