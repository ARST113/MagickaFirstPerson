from contact import *
def rows(name):
 return {k:np.atleast_2d(np.loadtxt(io.StringIO(v))) for k,v in matrix_file(name).items()}
def proofs(a,old,new,ref):
 name=a.name
 assert np.array_equal(old[:,:21],ref)
 baseline=new[np.r_[5,3,4,6:len(new)]]if name=='sw_s6'else new
 assert np.array_equal(old[:,:3],baseline[:,:3])
 changed=np.where((old[:,:21]!=baseline[:,:21]).any(1))[0]
 if name=='sw_s3':
  floors=(old[:,0]==1)&(old[:,13]<1)
  assert floors.sum()==6 and np.max(np.abs(baseline[floors][:,[13,16,19]]-old[floors][:,[13,16,19]]-.019))<1e-5
 if name=='sw_s7BF':assert not len(changed)
 print(name,len(old),'=>',len(new),'draws. Changed existing positions',len(changed))
 modeList=Counter();newblocks=[]
 for i,row in enumerate(new):
  k,start,n=map(int,row[:3])
  mode=int(row[-1])
  block=a.t[k][start:start+n]@row[3:12].reshape(3,3)+row[12:15]
  newblocks.append((k,start,n,block))
  assert ((block>=row[15:18])&(block<=row[18:21])).all()
  u=a.u[k][start:start+n]
  if mode==0:assert u[:,:,4:7].min()>.74
  if mode==2:assert u[:,:,7].max()<1.e-5
  if mode==3:assert u[:,:,7].min()>.99999 and np.allclose(u[:,:,:2],u[:,:,2:4])
  modeList[mode]+=1
 print('native, previous no tint, first and second textures',modeList)
 mesh=np.concatenate([q[3]for q in newblocks])
 bad=probe(a.n,mesh)
 assert not bad,bad[:10]
 print(len(a.n),'navigation triangle prisms clear.')
 moving(name,mesh)
 paths(name,mesh)
 e,d,h,r,j,s=a.data()
 if name=='sw_s7BF':return
 a.blocks=newblocks
 h2,r2,j2=cast(*a.mesh(),e,d)
 b=a.t;z=local(name)
 a.t={k:v@z for k,v in b.items()}
 i,p=np.where(r2==-1)
 gaps=uncategorized(a,e[i]@z,d[p]@z)
 print("after missing",len(i),"unclassified",int(gaps.sum()),"horizontal and below",int(np.sum(gaps&(d[p,1]<=0))))
 if gaps.any():
  for g in np.unique(i[gaps]):
   print("   miss",e[g].round(2),np.array([[yaw(v),pitch(v)]for v in d[p[(i==g)&gaps]]])[:3])
 a.t=b
 if name=='sw_s2S':return
 if name=='sw_s3':
  focus=(r==7)&np.isin(j,[17,60,61,62,146,147,148,149,150])
  fixed=focus&(r2<-1)
  other=(~focus)&(h2<h-.0001)
  assert int(fixed.sum())==int(focus.sum())
  print('portal masks covered',int(fixed.sum()),int(focus.sum()),'remaining faces',Counter(j[focus&~fixed]),'other hits',Counter(r[other]).most_common(4))
  assert np.sum((r==7)&(j==61)&(r2!=-1))>0
  fp=(e[:,None,:]+h[:,:,None]*d)[focus&~fixed]
  if len(fp):print('unfixed box',box(fp@local(name)))
  assert not ((r!=-1)&(r2==-1)).any()
  for i in np.flatnonzero(focus.sum(1)>25)[:4]:
   print('  camera',e[i].round(2),'hits',focus[i].sum(),'fixed',fixed[i].sum())
 else:
  section=np.r_[323:410,413:499,500:506]
  focus=(r==1)&np.isin(j,section)
  fixed=focus&(r2>=-4)&(r2<=-2)
  other=(~focus)&(r2>=-4)&(r2<=-2)
  print('ring',int(fixed.sum()),'/',int(focus.sum()),'other hits',Counter(r[other]),'other faces',Counter(zip(r[other],j[other])).most_common(8))
  print('unfixed',Counter(j[focus&~fixed]).most_common(3))
  orig=a.t[1][section]
  z=np.cross(orig[:,1]-orig[:,0],orig[:,2]-orig[:,0]);z/=np.linalg.norm(z,axis=1)[:,None]
  displacement=-(z*(mesh[:len(section),0]-orig[:,0])).sum(1)
  print('front displacement in mm',np.round(np.array([displacement.min(),displacement.max()])*1000,3))
  assert displacement.min()>.007
  assert not np.sum((r2==-1)&(r!=-1))
 if name=='sw_s6':assert np.sum((s<.03)&~fixed)<100
 print('distance gained depth 0.15 24bit',np.percentile((1/h2[fixed]-1/h[fixed])*.15*2**24,[0,1,50,100]).round(2))
 print('shade<.03 after',int(np.sum((s<.03)&~fixed)),'was',int(np.sum(s<.03)))
if __name__=="__main__":
 old,new,ref=map(rows,('Before.txt','After.txt','matricesCandidate.txt'))
 assert np.array_equal(old['other'],new['other'])
 for name in indoor:proofs(Scene(name),old[name],new[name],ref[name])

