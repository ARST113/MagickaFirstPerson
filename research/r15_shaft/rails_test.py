from pixels import *
def railtest():
 a=Room("mi_s3")
 before=matrix_file('matricesBase.txt');after=matrix_file('matricesCandidate.txt')
 assert before.keys()==after.keys() and [k for k in after if before[k]!=after[k]]==['mi_s3']
 assert before['mi_s3']==matrix_file('matrices.txt')['mi_s3']
 full=matrix_mesh('mi_s3',after['mi_s3'],'Rails.cs')
 base=matrix_mesh('mi_s3',before['mi_s3'],'Base.cs')
 assert np.array_equal(full[458:],base)
 t=full[:458]
 assert not probe(a.n,t)
 print('Only mi_s3 has additions. All previous transforms preserved. Bounds',box(t),'nav prism contacts 0 /',len(a.n))
 # Every rail top and lower lateral corner must meet at both joins.
 v=a.t[72]
 def edge(block,last):
  if last:
   return np.vstack([np.vstack((block[i,1:],block[i+3,1],block[i+4,0]))for i in [48,54]])
  return np.vstack([np.vstack((block[i,0],block[i+1,1],block[i+8,0],block[i+23,2]))for i in [0,24]])
 def gap(old,new):
  e=edge(old,True)
  return float(np.max(np.min(np.linalg.norm(e[:,None]-new.reshape(-1,3),axis=2),axis=1)))
 gap1=gap(v[372:432],t[:48])
 end=np.vstack([np.vstack((t[i+6,1:],t[i+15,1],t[i+16,0]))for i in [0,24]])
 gap2=float(np.linalg.norm(end[:,None]-t[48:108].reshape(-1,3),axis=2).min(1).max())
 print('Both joins, maximum corner discrepancy in mm:',round(gap1*1000,4),round(gap2*1000,4))
 assert gap1<.0001 and gap2<.0001
 tips=np.vstack([t[i,1:]for i in (96,102)]);q=tips.copy();q[:,0]=16
 z,k=segments(a.t[4],q,np.tile([1,0,0],(4,1)))
 assert np.all(k==6573) and np.min(tips[:,0]-16-z)>.06
 print('Both rail tops meet existing inclined wall 4.6573. End depth behind rock in m:',(tips[:,0]-16-z).round(3))
 assert np.min(np.array([a.p['start'+str(i)]for i in range(4)])[:,1])-t[:,:,1].max()>.4
 dd=[];oo=[];hh=[];rr=[]
 for n in names:
  o,d,h,r,j,rgb=samples(n)
  dd.append(d.reshape(-1,3));oo.append(np.repeat(o[None,:],h.size,0));hh.append(h);rr.append(r)
 z,k=segments(t,np.vstack(oo),np.vstack(dd))
 for n,r,h,depth in zip(names,rr,hh,z.reshape(len(names),*hh[0].shape)):
  mask=depth<h
  assert set(r[mask].tolist())<={4,72}
  print(n,int(mask.sum()),'rail/rock samples behind new rails. Other object contacts 0.')
if __name__=="__main__":railtest()

