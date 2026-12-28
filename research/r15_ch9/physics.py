from locate import *
def floorcheck(a):
 n=samples(a.n)
 t,k,j=group({i:v for i,v in a.phys.items() if i!=10})
 eyes=n+[0,.75,0]
 look=np.array([[0,-1.,0]])
 h,index=front.rays(np.concatenate((t,t[:,::-1])),eyes,look)
 h=h[:,0];idx=index[:,0]
 where=np.where(idx<0,-1,k[idx%len(t)])
 t,r,j=a.mesh()
 hv,hit,_=cast(t,r,j,eyes,look)
 hv=hv[:,0];hit=hit[:,0]
 miss=(idx<0)|(h>2.25)
 bad=(hit<0)|(hv>2.25)
 diff=(~miss)&(~bad)&(abs(h-hv)>.35)
 print(a.name,len(n),'missing support or deeper 1.5',miss.sum(),'missing visuals',bad.sum(),'differences >.35',diff.sum(),Counter(where))
 for title,mask in zip(('phys','vis','delta'),(miss,bad,diff)):
  if mask.any():
   print(' ',title,box(n[mask]),'after root',Counter(hit[mask]).most_common(3))
   for i in np.flatnonzero(mask)[:2]:print(' ',n[i].round(2),[int(where[i]),float(np.round(h[i],2)),int(hit[i]),float(np.round(hv[i],2))])
 return n,where,h,hit,hv
def unreachable(a):
 n,where,h,hit,hv=floorcheck(a)
 if not a.name in indoor:return
 e,d,dist,r,j,s=a.data()
 dirs=np.arange(-180,180,4)
 t,k,idx=group({i:v for i,v in a.phys.items()if i!=10})
 rays=front.fan(dirs,[0])
 q,z=front.rays(np.concatenate([t,t[:,::-1]]),n+[0,.35,0],rays)
 print('  horizontal at feet',np.sum(z<0),'/',z.size,'origins',np.sum((z<0).any(1)))
 if (z<0).any():
  ix,iy=np.where(z<0)
  top=np.argmax((z<0).sum(1))
  print('  beyond walls',box(n[ix]),'worst',n[top].round(2),dirs[z[top]<0][:10])
 for r0 in set(r[s<.03]):
  mask=(r==r0)&(s<.03)
  whereLight=mask.sum(1)
  top=whereLight.argmax()
  print('  black on root',r0,int(mask.sum()),'worst',n[top].round(2),'phys-vs-visual',np.round([n[top,1]+.75-h[top],n[top,1]+.75-hv[top]],2))
if __name__=="__main__":
 for name in swamps:
  a=Scene(name);unreachable(a)

