from lip import *
foliage=[*range(330,334),*range(360,592)]
def leaves(a,n,threshold=128):
 o,d=frame(n,1)
 tex=color.inspect(a,[19])[19]
 uv=tex[0]['u'][:,:,0]
 img=tex[1][0]
 t=a.t[19]
 current=np.asarray(Image.open(shots/(n+'.png')))[:,:,:3].astype(int)
 orig=np.ones(d.shape[:2])*375
 new=orig.copy();raw=orig.copy()
 f1=np.full(orig.shape,-1);f2=f1.copy()
 center=d[224:226,399:401].mean((0,1))
 right=d[225,401]-d[225,400]
 down=d[225,400]-d[224,400]
 for i in range(264,592):
  p=t[i];q=p-o
  h=q@center
  if np.min(h)<0:continue
  x=q@right/(right@right)/h+399.5;y=q@down/(down@down)/h+224.5
  lo=np.maximum([int(np.floor(y.min())),int(np.floor(x.min()))],0)
  hi=np.minimum([int(np.ceil(y.max()))+1,int(np.ceil(x.max()))+1],[450,800])
  if (lo>=hi).any():continue
  sel=np.s_[lo[0]:hi[0],lo[1]:hi[1]]
  v=d[sel]
  u,w=p[1:]-p[0];nor=np.cross(u,w)
  num=q[0]@nor
  if abs(num)<1e-8:continue
  if num<0 and i not in foliage:continue
  depth=num/(v@nor)
  corner=v*depth[:,:,None]-q[0]
  b=corner@np.cross(w,nor)/(nor@nor);c=corner@np.cross(nor,u)/(nor@nor)
  mask=(b>=0)&(c>=0)&((b+c)<=1)&(depth>.01)
  if not mask.any():continue
  pix=uv[i,0]+(uv[i,1]-uv[i,0])*b[:,:,None]+(uv[i,2]-uv[i,0])*c[:,:,None]
  xx,yy=((pix%1)*img.shape[1::-1]).astype(int).transpose(2,0,1)
  if num<0:raw[sel][mask]=np.minimum(raw[sel][mask],depth[mask])
  mask &= img[yy,xx,3]>=threshold
  if num>0:
   pick=(depth<orig[sel])&mask
   orig[sel][pick]=depth[pick];f1[sel][pick]=i
  pick=(depth<new[sel])&mask
  new[sel][pick]=depth[pick];f2[sel][pick]=i
 # Exclude ground below the skyline and check native/sky colors separately.
 Y,X=np.indices(orig.shape);roi=(Y<228)&(Y>129)&(X>=299)&(X<455)
 sky=np.logical_or(np.all(current==[36,56,63],axis=2),((current[:,:,2]>current[:,:,1])&(current[:,:,1]>current[:,:,0])))
 changed=(new<orig-.0001)&roi
 now=(orig<375)&roi
 openlim=(new<375)&roi
 blacksky=(raw<375)&roi
 print(n,'threshold',threshold,'front',int(now.sum()),'both',int(openlim.sum()),'more leaf pixels',int(openlim.sum()-now.sum()),'deeper masks',int(changed.sum()),'raw opaque quad pixels',int(blacksky.sum()))
 print(' original visible/observed as non-sky %.3f; extra foliage/observed as sky %.3f'%(np.mean(~sky[now]),np.mean(sky[changed&~now])))
 print('    affected cards',sortedRanges(f2[changed]))
 assert not np.isin(f2[changed],np.setdiff1d(np.arange(264,592),foliage)).any()
 assert openlim.sum()>now.sum()*3
 assert np.mean(sky[changed&~now])>.85
 return orig,new
if __name__=="__main__":
 import pine_read
 a=Room("mi_s1")
 if not (here/'PineRead.exe').exists():pine_read.compile()
 records=pine_read.inspect(a,[19])
 rec=records[19]
 print('leaf triangles',len(foliage),'bounds',box(a.t[19][foliage]),'transparent texture samples',int((rec[1][0][:,:,3]==0).sum()))
 assert rec[0]['u'][foliage,:,0,0].min()>.33
 assert not probe(a.n,a.t[19][foliage])
 assert np.all(a.t[19][foliage]>[-17.2,-4.7,15.7]) and np.all(a.t[19][foliage]<[-12,3,20.9])
 for n in ('minesR11','minesR12'):
  for th in [64,128,192]:leaves(a,n,th)

