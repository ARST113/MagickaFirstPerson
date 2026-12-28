from scan import *
ang=dict(zip(indoor,[20,10,10,30,45,-25,0]))
def local(name):return basis(ang[name])
def where(a,k,lim=15,level=.03):
 e,d,h,r,j,s=a.data()
 z=local(a.name)
 m=(r==k)&(s<level)
 print(a.name,k,'hits',int(m.sum()),'local',box(a.n@z))
 for f,count in Counter(j[m]).most_common(lim):
  ids=(r==k)&(j==f)&m
  i,q=np.where(ids)
  tri=a.t[k][f]@z
  tint=a.u[k][f,:,4:]
  print(f,count,box(tri),'rgb',tint[:,0].round(2),'alpha',tint[:,3].round(2))
def report():
 for name,ids in [('ru_s1',[8]),('ru_s2',[16,42,43]),('ru_s3',[14,20,30]),('ru_s3s',[7,14,15]),('ru_s4',[0,5,6,7]),('ru_s6BF',[12])]:
  a=Scene(name)
  for k in ids:where(a,k,6)
  print('locs',[(k,(v@local(name)).round(2).tolist())for k,v in a.p.items() if k.startswith(('exit','trigger_exit','start0','start_top','start2','checkbox_exit','movepoint','back_','enter','move0'))][:14])
  e,d,h,r,j,s=a.data()
  if name=='ru_s1':continue
  p,l=np.where((r==-1)&(d[:,1]>=0))
  for g in np.unique(p)[:4]:
   print('  gap',e[g].round(2),np.array([[yaw(v),pitch(v)]for v in d[l[p==g]]])[:3])
if __name__=="__main__":report()

