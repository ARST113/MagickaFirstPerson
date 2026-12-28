from color import *
from check import *
from tint import facelift

def audit():
 m0=matrix_file('matricesCandidate.txt');m1=matrix_file('matricesTint.txt')
 total=seen=lit=0
 for f in [tiers,bridge,hall]:
  a=facelift(f)
  n=len(f().pieces)
  st=static(a.t,a.r)
  offsets={k:sum(len(st[i])for i in list(st)[:list(st).index(k)])for k in st}
  added=a.pieces[n:]
  rec=inspect(a,list(dict.fromkeys(k for k,r,m,t in added)))
  base=matrix_mesh(a.name,m0[a.name])@a.axis
  plus=matrix_mesh(a.name,m1[a.name])@a.axis
  assert np.allclose(base,plus[:len(base)])
  vis=np.load(here/(a.name+'-visibility.npz'))
  eyes,ds,h,j=map(vis.__getitem__,('eyes','ds','h','j'))
  v,k=rays(base,eyes,ds)
  u,l=rays(plus[len(base):],eyes,ds)
  idx=0
  for root,sp,m,t in added:
   ids=np.concatenate([np.arange(i,b)for i,b in sp])
   raw=st[root][ids]
   values,c=luminance(a,root,ids,256,rec)
   lumin=values.mean((1,2))
   tint=c.mean((0,1))
   assert tint[:3].max()<.13 and lumin.min()>39
   before=np.isin(j,offsets[root]+ids)&(h<v)
   front=(u<h)&(u<v)&(l>=idx)&(l<idx+len(ids))
   both=before&front
   print(a.name,root,'faces',len(ids),'RGB',tint[:3].round(3),'texture luma',lumin.round(1),'original masked rays',before.sum(),'covered',both.sum(),'max offset',round(float(np.linalg.norm(t-raw,axis=2).max()),4))
   idx+=len(ids);total+=len(ids)
   seen+=before.sum();lit+=both.sum()
 assert total==71
 assert lit>.95*seen,(seen,lit)
 print('PASS',total,'triangles,',lit,'of',seen,'visible masked rays recovered, static estimate only.')
if __name__=='__main__':audit()

