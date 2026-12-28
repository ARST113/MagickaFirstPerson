from edges import *
def nearby():
 a,t,c,split=layout()
 b,r,i=static_view(a)
 keep=~((r==5)&np.isin(i,cap))
 b=local(b[keep]);r=r[keep];i=i[keep]
 near=((b.max(1)>[-7,-1.7,-9])&(b.min(1)<[8,7,3.25])).all(1)&np.isin(r,[1,5])
 b=b[near];r=r[near];i=i[near]
 return a,b,r,i,local(t[split:]),local(c)
def candidates():
 a,b,r,i,t,c=nearby()
 print(np.unique(r,return_counts=True),len(t))
 v=np.concatenate([b,t]);vf=np.concatenate([v,t[:,::-1]])
 # Eyes available in the main pocket and through the opening.
 p=np.array([[x,.995,z]for x in (-.64,.08,.72,1.05)for z in (-4.2,-2.8,-1.1,-.38,-.1,.12,.33,.72,1.1,1.5)])
 p=np.vstack([p,local(camera('mines15o')[0])])
 d=fan(np.arange(-179,180,4),np.arange(-86,88,4))
 h,j=rays(v,p,d)
 f,k=front.rays(vf,p,d)
 # Outgoing rays stopped only by a backface
 miss=(j>=0)&(j<len(b))&(k<0)
 print('miss',miss.sum(),'rearwards',np.sum(miss&(d[:,2]<0)))
 for root in (1,5):
  ids=j[miss];ids=ids[r[ids]==root]
  print(root,len(ids),sortedRanges(i[ids]))
 aa=(j<0)&(d[:,2]<0)
 print('rear through both',aa.sum())
 if aa.any():print('  sample points',np.unique(p[np.where(aa)[0]],axis=0)[:5])
 # Actual screenshot
 o,d=frame('mines15o',4);p=local(o)
 h,j=rays(v,p[None,:],d.reshape(-1,3)@axis)
 f,k=front.rays(vf,p[None,:],d.reshape(-1,3)@axis)
 miss=(j>=0)&(j<len(b))&(k<0)
 print('o 4px',miss.sum())
 for root in (1,5):
  ids=j[miss];ids=ids[r[ids]==root]
  print(root,len(ids),sortedRanges(i[ids]))
if __name__=="__main__":candidates()

