from survey import *
def extra():
 a=Room("mi_s3")
 t=[];r=[];idx=[]
 for k,v in a.t.items():
  if not a.r[k]['visible_in_game'] or tx(a.r[k])or a.r[k]['effect']!='RenderDeferredEffect':continue
  t.append(v);r.append(np.repeat(k,len(v)));idx.append(np.arange(len(v)))
 return np.concatenate(t),np.concatenate(r),np.concatenate(idx)
def navtest(t,r,i):
 eyes,ds,h,r0,i0=floorHitData()
 h1,k=front.rays(t,eyes,ds)
 pick=(k>=0)&(h1<h)
 print('extra inputs in static nav scene',np.unique(r[k[pick]],return_counts=True))
 miss=(r0==-1)&~pick;print('remaining',miss.sum(),'missed above',np.sum(miss&(ds[:,1]>=0)))
 if pick.any():
  q=pick&(r[k]==155)
  samples=eyes[:,None,:]+ds[None,:,:]*h1[:,:,None]
  if q.any():print('155',int(q.sum()),box(samples[q]),sortedRanges(i[k[q]]))
 h=np.where(pick,h1,h);r0=np.where(pick,r[k],r0);i0=np.where(pick,i[k],i0)
 for root in (1,2,4,5,72):
  pre=verts('vertex'if root in [2,5]else 'lit',root);v=verts('west',root)
  result=balance(eyes,ds,h,r0,i0,root,pre,v)
  if not result:continue
  p,old,new=result
  m=p[:,1]>-3
  print(root,'dark above Y -3',int(((old<.2)&m).sum()),'after',int(((new<.2)&m).sum()))
def frames(t,r,i):
 names=[n for n in group() if (here/(n+"front.npz")).exists() and json.loads((shots/(n+'-state.json')).read_text(encoding="utf-8-sig"))["camera"]["render_active"]]
 # Check surface coverage for black samples in the recorded frames.
 result={}
 for n in names:
  o,d,h,r0,j,rgb=samples(n)
  mask=rgb.max(2)<7
  h1,k=front.rays(t,o[None,:],d[mask]);h1=h1[0];k=k[0]
  pick=(k>=0)&(h1<h[mask])
  z=np.where(pick,r[k],r0[mask])
  detail={int(root):int((r[k[pick]]==root).sum())for root in set(r[k[pick]])}
  result[n]=(int(len(z)),detail)
 for n,(count,detail) in result.items():
  if detail:print(n,'black samples',count,'untextured roots ahead',detail)
if __name__=="__main__":
 t,r,i=extra();navtest(t,r,i);frames(t,r,i)

