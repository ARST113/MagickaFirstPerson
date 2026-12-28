from inspectroom import *
cap=np.r_[890:896,909]
def layout():
 a=Room("mi_s1")
 cm=matrix_file('matrices.txt')['mi_s1']
 t=matrix_mesh('mi_s1',cm,'Base.cs')
 native,r,i=static_view(a)
 pick=(r==5)&np.isin(i,cap)
 assert pick.sum()==7
 kept=np.concatenate([native[~pick],t])
 return a,kept,a.t[5][cap],len(native)-7
def survey():
 a,t,c,split=layout()
 nv=a.n
 centers=nv.mean(1)
 positions=np.vstack([centers+[0,y,0] for y in (.22,.88)]) 
 near=local(centers)[:,2]>.5
 print('centers',len(nv),'positive halfspace',near.sum())
 corners=c[:,[0,1,2,0]]
 for i in range(len(c)):
  for j in range(3):
   p=corners[i,j];q=corners[i,j+1]
   m=((np.linalg.norm(a.t[5]-p,axis=2)<.0001).any(1)&(np.linalg.norm(a.t[5]-q,axis=2)<.0001).any(1))
   assert m.sum()>=2
 w=np.array([[i,j,5-i-j]for i in range(6)for j in range(6-i)])/5
 w=.998*w+.002/3
 targets=(w@c).reshape(-1,3)
 o=np.repeat(positions,len(targets),axis=0);d=np.tile(targets,(len(positions),1))-o
 h,j=segments(t,o,d)
 hc,jc=segments(c,o,d)
 aa=local(o)
 outward=aa[:,2]>1.4
 before=(hc>0)&(hc<=1.0001)&(hc<h)
 changed=before&outward
 leak=changed&(j<0)
 print('Exteriors',len(o),'exposure through lip',changed.sum(),'chamber backing cells',np.sum(changed&(j>=split)),'leaks',leak.sum())
 if leak.any(): print('  first 4 leaked start points',aa[leak][:4].round(2),'direction', (d[leak][:4]@axis).round(2))
 print('From behind cap: exposed',np.sum(before&~outward),'sky',np.sum(before&~outward&(j<0)))
 print('Color frame rays center')
 for name in names:
  o,d=frame(name,6)
  x=d.reshape(-1,3);oo=o[None,:]
  v,k=rays(t,oo,x);h,j=rays(c,oo,x)
  print(name,'cap',int(np.sum(h<v)),'cave',int(np.sum(k>=split)),'sky',int(np.sum(k<0)),'minD',float(v.min()))
 for z in [4.5,2.4,1.8,1.2,.7,.25,0,-.17]:
  eye=np.array([.18,.995,z])
  d=a.p['spawn_item0']-world(eye)
  w,j=rays(t,world(eye)[None,:],d[None,:]);u,k=rays(c,world(eye)[None,:],d[None,:])
  print('  book',z,'prev',min(w[0,0],u[0,0]).round(3),'now',w[0,0].round(3))
if __name__=="__main__":survey()

