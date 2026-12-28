from verify import *
origin=np.array([-22,0,9]);axis=basis(-33)
def local(v):return (v-origin)@axis
def world(v):return v@axis.T+origin
def inspect(c):
 s=Room("mi_s1")
 cm=matrix_file('matrices.txt')['mi_s1']
 t=matrix_mesh('mi_s1',cm,'Base.cs')
 o,d=frame(c,4);dirs=d.reshape(-1,3)
 b,r,i=static_view(s)
 dt=np.concatenate([b,t]);rt=np.r_[r,np.full(len(t),99)];it=np.r_[i,np.arange(len(t))]
 print(c,'local eye',local(o).round(3))
 h,j=rays(dt,o[None,:],dirs);j=j[0];h=h[0]
 ids,counts=np.unique(j,return_counts=True)
 for k,n in sorted(zip(ids,counts),key=lambda q:-q[1])[:9]:
  ds=h[j==k]
  print(f'{rt[k]}.{it[k]}' if k>=0 else '-',n,round(100*n/len(j),1),np.round(np.percentile(ds,[0,50,100]),3),tx(s.r[rt[k]]) if rt[k]!=99 else 'added')
 print('center',round(h[len(h)//2+100],3))
 if c=="mines15n":
  for k,n in zip(ids,counts):
   if n>100:fp(f'{rt[k]}.{it[k]}',local(dt[k]))
 return dt,rt,it
if __name__=="__main__":
 for c in names:inspect(c)

