from pixels import *
def verify(scene,ids):
 a=Room(scene)
 rec=color.inspect(a,ids)
 cells={}
 for k in ids:
  raw=np.fromfile(here/("vertex%d.bin"%k),dtype="<f4").reshape(-1,15)
  new=np.fromfile(here/("lit%d.bin"%k),dtype="<f4").reshape(-1,15)
  f=np.fromfile(here/("index%d.bin"%k),dtype="<u2").reshape(-1,3)
  assert len(raw)==a.r[k]['vertex_count'] and len(f)==a.r[k]['primitive_count']
  assert np.max(np.abs(a.t[k]-raw[f][:,:,:3]))<0.00006
  assert np.array_equal(raw[f][:,:,8:12],rec[k][0]['c'])
  assert np.array_equal(raw[:,:8].view(np.int32),new[:,:8].view(np.int32))
  assert np.array_equal(raw[:,11:].view(np.int32),new[:,11:].view(np.int32))
  assert (raw[:,8:11]<=new[:,8:11]).all() and (new[:,8:11]<=1.00001).all()
  changed=raw[:,8]!=new[:,8];t=raw[changed,:3]
  x,y,z=t.T
  if k==18:
   assert ((x>=46)&(x<=64)&(z>=-168)&(z<=-141)&(y>=.7)&(y<=12)).all()
  else:
   assert (((x>9)&(x<20)&(y>-2)&(y<18)&(z>1.8)&(z<19))|((x>12)&(x<23.5)&(y>3.8)&(y<15)&(z< -80)&(z> -91))).all()
  print(scene,k,'RGB only',int(changed.sum()),'/',len(raw),'vertices,',int(changed[f].any(1).sum()),'triangles affected, tint',np.round([new[changed,8].min(),new[changed,8].max()],3))
  cells[k]=raw[f][:,:,:3],raw[f][:,:,8],new[f][:,:,8]
 for n in (['drift15E32'] if scene=='mi_s2'else names):
  o,d,h,r,j,rgb=samples(n)
  assert not np.any(r==-1)
  black=rgb.max(2)<5; old=np.ones(r.shape);new=old.copy()
  hits=np.zeros(r.shape,dtype=bool)
  for k,(tri,pre,post) in cells.items():
   mask=r==k
   if not mask.any():continue
   ids=j[mask];p=o+d[mask]*h[mask,None]
   u,v,w=np.moveaxis(tri[ids].astype(float),1,0)
   normal=np.cross(v-u,w-u)
   s=(normal**2).sum(1)
   assert s.min()>1e-14
   f=lambda a,b:(np.cross(a,b)*normal).sum(1)/s
   b=np.stack([f(v-p,w-p),f(w-p,u-p),f(u-p,v-p)],1)
   assert -.02 < b.min() and b.max()<1.02
   old[mask]=(pre[ids]*b).sum(1);new[mask]=(post[ids]*b).sum(1)
   hits[mask]=np.any(pre[ids]!=post[ids],axis=1)
  dark=black&(old<.2)
  good=dark&(new>.23)
  print(n,'sampled',r.size,'black',int(black.sum()),'affected',int((black&hits).sum()),'initially dim',int(dark.sum()),'lifted',int(good.sum()),'after',np.round(np.percentile(new[dark],[0,5,50,95]),3))
  if n=='shaftForward15E1':
   yy,xx=np.indices(r.shape)
   q=(xx>130)&(xx<138)&(yy>55)&(yy<64)&black
   print('  far exit behind lamp',int(q.sum()),'lifted',int((q&good).sum()))
  q=dark&~good
  if q.sum()>15:
   print('  residual dark',int(q.sum()),'box',box(o+d[q]*h[q,None]))
   for k in set(r[q]):print('  ',int(k),sortedRanges(j[q&(r==k)])[:16])
if __name__=="__main__":
 verify("mi_s2",[18]);verify("mi_s3",[1,4,72])

