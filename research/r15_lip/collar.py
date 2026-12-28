from nearby import *
def collar(a):
 x=local(a.t[5][966:1008])
 q=x*np.array([3.35,2.46,4.61])+np.array([-1.30,.14,-8.97])
 mid=(x[:,:,2]>=.7)&(x[:,:,2]<=1.7)
 p=np.where((x[:,:,2]<.7)[:,:,None],x,q)
 p[mid]=.5*(x[mid]+q[mid])
 p[mid,2]=.34+.5*(x[mid,2]-1)
 return p
def test():
 a,b,r,i,t,c=nearby()
 ring=collar(a)
 print('ring',box(ring),'foliage',len(t))
 v=np.concatenate([b,t,ring]);vf=np.concatenate([v,t[:,::-1],ring[:,::-1]])
 p=np.array([[x,.995,z]for x in (-.64,.08,.72,1.05)for z in (-4.2,-2.8,-1.1,-.38,-.1,.12,.33,.72,1.1,1.5)])
 p=np.vstack([p,local(camera('mines15o')[0])])
 d=fan(np.arange(-179,180,4),np.arange(-86,88,4))
 h,j=rays(v,p,d)
 f,k=front.rays(vf,p,d)
 miss=(j>=0)&(j<len(b))&(k<0)
 print('front miss',miss.sum(),'rearwards',np.sum(miss&(d[:,2]<0)))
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
 print('o 4px',miss.sum(),'ring',np.sum(j>len(b)+len(t)-1))
 for root in (1,5):
  ids=j[miss];ids=ids[r[ids]==root]
  print(root,len(ids),sortedRanges(i[ids]))
 print('nav',probe(a.n,world(ring))[:12])
 print('near',np.min(rays(ring,np.array([p]),fan(range(-180,180,2),range(-88,89,2)))[0]))
 for n in names:
  o,d=frame(n,6);p=local(o)
  h,j=rays(v,p[None,:],d.reshape(-1,3)@axis)
  print(n,'ring visible',np.sum(j>=len(b)+len(t)),'sky lanes',np.sum(j<0))
if __name__=="__main__":test()

