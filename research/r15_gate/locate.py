from scan import *
ang=dict(zip(indoor,[46.9,20,45,45]))
def local(name):return basis(ang[name])
def where(a,k,lim=15,level=.2):
 e,d,h,r,j,s=a.data()
 z=local(a.name)
 m=(r==k)&(s<level)
 print(a.name,k,'hits',int(m.sum()),'local',box(a.n@z))
 for f,count in Counter(j[m]).most_common(lim):
  ids=(r==k)&(j==f)&m
  i,q=np.where(ids)
  x=1 if len(i)==1 else len(i)//2
  tri=a.t[k][f]@z
  tint=a.u[k][f,:,4:]
  print(f,count,box(tri),'color',tint[:,0].round(2),'blend',tint[:,3].round(2))
def gaps(a):
 e,d,h,r,j,s=a.data()
 z=local(a.name)
 t,r0,j0=a.mesh()
 t=t[r0>=0]
 p,q=np.where(r==-1)
 if not len(p):return
 tb=np.concatenate((t,t[:,::-1]))
 h0,k=front.segments(tb,e[p],d[q])
 gap=k<0
 print(a.name,len(p),'void',gap.sum())
 print('movement bounds',box(e@z))
 for mask in [~gap]:
  print('rear hit',int(mask.sum()),'local',box((e[p[mask]]+d[q[mask]]*h0[mask,None])@z)if mask.any()else None)
  key=r0[r0>=0][k[mask]%len(t)]
  idx=j0[r0>=0][k[mask]%len(t)]
  for f,count in Counter(zip(key,idx)).most_common(10):
   print(f,count,box(a.t[f[0]][f[1]]@z))
 if gap.any():
  dd=d[q[gap]]@z
  print('open',box(dd),Counter(np.round(np.degrees(np.arctan2(dd[:,0],dd[:,2])),-1)).most_common(6),Counter(np.round(np.degrees(np.arcsin(dd[:,1])))).most_common(6))
if __name__=="__main__":
 for n,k in zip(indoor,[0,7,1,4]):
  a=Scene(n)
  where(a,k)
  gaps(a)

