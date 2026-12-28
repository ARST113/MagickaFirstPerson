from extra import *
def trycase():
 a=Room("mi_s3")
 t,r,i=extra();eyes,ds,h,r0,i0=floorHitData()
 h1,k=front.rays(t,eyes,ds)
 pick=(k>=0)&(h1<h)
 base=np.minimum(h,h1)
 edge=pick&(r[k]==155)
 print('expected',int(edge.sum()),'by source',np.unique(i[k[edge]],return_counts=True))
 v=a.t[155]
 for scale in [.005,.01,.015,.02,.025,.04]:
  candidates=v.copy()
  candidates[:2]+=[0,scale,0]
  candidates[16:20]+=[.6*scale,0,.8*scale]
  candidates[2:16]+=[.25*scale,.9*scale,-.45*scale]
  candidates[20:]+=[.25*scale,.9*scale,-.45*scale]
  depth,idx=front.rays(candidates,eyes,ds)
  hits=(idx>=0)&(depth<base)
  new=hits&~edge
  print(scale,int(hits.sum()),'correct',int((hits&edge).sum()),'off',int(new.sum()),'missed',int((edge&~hits).sum()),'extra',np.unique(idx[new]),'max diff off',round(float((base-depth)[new].max()),4)if new.any()else None)
 if __name__=="_nothing":return
if __name__=="__main__":trycase()

