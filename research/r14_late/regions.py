from survey import *
def coordinates(a,test=lambda k:True):
 rows=[r for r in csv.reader(open(here/(a.name+'-gaps.tsv')),delimiter='\t')if test(r[0])]
 if not rows:return np.zeros((0,3)),np.zeros((0,3))
 q=np.array([r[1:4]for r in rows],float)
 theta=np.radians(np.array([r[4:]for r in rows],float))
 yaw,pitch=theta.T
 d=np.column_stack([np.sin(yaw)*np.cos(pitch),np.sin(pitch),np.cos(yaw)*np.cos(pitch)])
 return q,d
def plane(q,d,k,p,positive=True):
 t=(p-q[:,k])/np.where(abs(d[:,k])<1.e-6,1.e-8,d[:,k])
 u=q+t[:,None]*d
 return u[(t>0)&(t<120)]if positive else u
def onwall(q,d,k,p,lower,upper):
 x=plane(q,d,k,p)
 return x[((x>=lower)&(x<=upper)).all(1)]
def grid(arr,a,b,du=2,dv=2):
 c=Counter((round(r[a]/du)*du,round(r[b]/dv)*dv)for r in arr)
 return sorted(c.items(),key=lambda z:-z[1])[:9]
def reviewwalls(a):
 eye,d=coordinates(a,lambda k:k!='trigger_exit')
 for x in (-17.4,-12.1,-15.3,-8.6,-4.1,4.7,9.1,15.61):
  m=onwall(eye,d,0,x,[-25,0,-45],[25,15,12])
  if len(m):print(x,len(m),grid(m,1,2)[:5])

