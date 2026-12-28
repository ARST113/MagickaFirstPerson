from west import *
def floorHitData():
 a=Room("mi_s3")
 f=here/'nav.npz'
 if not f.exists():
  t,r,j=layout(a)
  m=(r==-9)
  t=np.concatenate([t,t[m,::-1]]);r=np.r_[r,r[m]];j=np.r_[j,j[m]]
  eyes=a.n.mean(1)+[0,.87,0]
  eyes=np.vstack([eyes,[a.p[k]+[0,.82,0] for k in ('trigger_exit','exit','spawn_item0','trigger_secretarea0','poi_fall','poi_wobbly')]])
  d=fan(range(-180,180,4),[-46,-32,-20,-12,-6,-2,0,3,7,13,22,32,46,61,72])
  h,k=front.rays(t,eyes,d)
  np.savez_compressed(f,o=eyes,d=d,h=h,r=np.where(k<0,-1,r[k]),i=np.where(k<0,-1,j[k]))
 b=np.load(f)
 return tuple(b[k]for k in 'odhri')
def balance(o,d,h,r,j,k,pre,post):
 q=r==k
 if not q.any():return
 f=faces(k)[j[q]]
 t=pre[f,:3].astype(float)
 if o.ndim==2:
  ii,jj=np.where(q)
  p=o[ii]+d[jj]*h[q,None]
 else:p=o+d[q]*h[q,None]
 x,y,z=t.transpose(1,0,2);nor=np.cross(y-x,z-x)
 den=(nor*nor).sum(1)
 proj=lambda s,t:(np.cross(s,t)*nor).sum(1)/den
 w=np.stack([proj(y-p,z-p),proj(z-p,x-p),proj(x-p,y-p)],1)
 assert w.min()>-.03 and w.max()<1.03
 return p,(w*pre[f,8]).sum(1),(w*post[f,8]).sum(1)
def analyze(folder=''):
 o,d,h,r,j=floorHitData()
 print('samples',r.size,'mod surfaces',int(np.sum(r==-9)), 'above horizon sky',np.sum((r==-1)&(d[:,1]>=0)),'sky incl down',np.sum(r==-1))
 mask=r==-1
 if mask.any():
  counts=mask.sum(1)
  for n in np.argsort(counts)[-5:]:
   print('  miss',n,o[n].round(2),counts[n],np.min(d[mask[n],1]).round(2),np.max(d[mask[n],1]).round(2))
 for k in [1,2,4,5,72]:
  pre=verts('vertex'if k in [2,5] else 'lit',k)
  post=verts(folder,k)if folder else pre
  result=balance(o,d,h,r,j,k,pre,post)
  if not result:continue
  p,raw,lit=result
  for x in [raw,lit]if folder else[raw]:
   low=(x<.2)&(p[:,1]>-3)
   ct=np.zeros_like(r,dtype=bool);ct[r==k]=low
   print(k,'vis',len(p),'very dark',int((x<.10).sum()),'dark above Y-3',int(low.sum()),'box',box(p[low])if low.any()else '-')
   if low.any():
    print('  most affected eyes',[(int(n),o[n].round(1).tolist(),int(ct[n].sum()))for n in np.argsort(ct.sum(1))[-4:] if ct[n].sum()])
    for lo,hi in [(-110,-90),(-90,-80),(-80,-70),(-70,-50),(-50,-20),(-20,25),(25,40)]:
     points=p[low&(p[:,0]>=lo)&(p[:,0]<hi)]
     if len(points):print('x',lo,'n',len(points),box(points))
if __name__=="__main__":analyze()

