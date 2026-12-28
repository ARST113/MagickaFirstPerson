from candidate import *
def verify():
 e=samples(a.n)+[0,.87,0]
 e=np.concatenate([e,np.stack([a.p[n]for n in ('spawn_vlad','camera_graveyard','spawn_crypt')])+[0,1.3,0]])
 target=np.concatenate((a.t[9][changed].mean(1),allnew.mean(1)))
 d=(target-e[:,None,:])
 d/=np.linalg.norm(d,axis=2,keepdims=True)
 u0=np.repeat(e,len(target),axis=0);v0=d.reshape(-1,3)
 def castset(v):
  t,b,f=v
  h,j=front.segments(t,u0,v0)
  return h,np.where(j<0,-1,b[j]),np.where(j<0,-1,f[j])
 h,r,j=castset(before);h1,r1,j1=castset(after)
 m=(r==9)&np.isin(j,changed)
 print('Sightlines from',len(e),'eyes to',len(target),'triangle centres',len(h),'prior replacement',m.sum(),'uncovered',sum(m&(r1==-1)),'unrelated foreground changes',sum(~m&((r!=r1)|(h!=h1))))
 alter=~m&((r!=r1)|(h!=h1))
 print('Outside section',Counter(zip(r[alter].tolist(),r1[alter].tolist())).most_common())
 print('Outside hits',np.sum(alter&((u0@u)[:,2]<-70.5)),Counter(zip(r[m].tolist(),j[m].tolist())).most_common(10))
 for k in np.flatnonzero(alter)[:7]:print('extra',u0[k].round(2),r[k],j[k],h[k],r1[k],j1[k],h1[k])
 assert not np.any(m&(r1==-1))
 assert not alter.any()
if __name__=="__main__":verify()

