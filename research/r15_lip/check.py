from lip import *
def interpolation(native,updated,pos,points,faces):
 x,y,z=np.moveaxis(pos[ix[faces],:3].astype(float),1,0)
 nor=np.cross(y-x,z-x);den=np.sum(nor*nor,axis=1)
 f=lambda u,v:np.sum(np.cross(u,v)*nor,axis=1)/den
 w=np.stack([f(y-points,z-points),f(z-points,x-points),f(x-points,y-points)],1)
 assert w.min()>-.001 and w.max()<1.001
 return [(v[ix[faces]]*w[:,:,None]).sum(1)for v in [native,updated]]
def textured(verts,tex):
 z=verts[:,11,None]
 def pixel(t,uv):
  x,y=((uv%1)*t.shape[1::-1]).astype(int).T
  return t[y,x,:3]
 return ((1-z)*pixel(tex[0],verts[:,6:8])+z*pixel(tex[1],verts[:,12:14]))*verts[:,8:11]
def verify():
 a=Room("mi_s1")
 material=color.inspect(a,[1,5])
 old=here.parent/'r15_cave'
 new=bins('lip');ring=bins('ring')
 stock=(np.fromfile(old/'ring.bin',dtype='<f4').reshape(-1,20))
 assert np.array_equal(ix,bins('index','<u2',3)) and np.max(np.abs(a.t[5]-v5[ix,:3]))<.000005
 assert not (v5[:,8:11]<0).any()
 assert np.array_equal(stock[:,np.r_[:8,12:20]],ring[:,np.r_[:8,12:20]])
 assert np.array_equal(v5[:,np.r_[:8,12:20]],new[:,np.r_[:8,12:20]])
 assert np.array_equal(np.fromfile(old/'cut.bin',dtype='<u2'),np.fromfile(here/'cut.bin',dtype='<u2'))
 cut=bins('cut','<u2',3)
 assert np.array_equal(np.flatnonzero((ix!=cut).any(1)),cap)
 assert (cut[cap,:]==ix[cap,:1]).all()
 changed=np.any(v5!=new,axis=1)
 assert not changed[np.unique(ix[966:1008])][local(v5[np.unique(ix[966:1008]),:3])[:,2]>1.7].any()
 used=np.setdiff1d(np.where(changed[ix].any(1))[0],cap)
 assert np.array_equal(used,np.arange(966,1008))
 assert np.max(new[:,8:12])<=1 and np.min(new[:,8:12])>=0
 print('Only 42 original mouth triangles affected. Active vertices',np.intersect1d(np.flatnonzero(changed),np.unique(ix[966:1008])).size,'total in copied buffer',int(changed.sum()))
 print('Vertex positions, normal/tangent frames, both UV sets, hidden cap mask, all outer lip vertices unchanged. Collar bounds unchanged.')
 m=matrix_file('matrices.txt')['mi_s1']
 t=matrix_mesh('mi_s1',m,'Lip.cs')
 lip=ring[ix[966:1008],:3]
 assert not probe(a.n,t)
 assert {i for i,j in probe(a.n,lip)}=={341,342}
 assert np.max(np.abs(local(lip)-collar(a)))<.00003
 print('Collision/nav baseline preserved. No new geometry.')
 total=0;deep=0;raised=0
 for n in names:
  o,d,h,r,j,rgb=samples(n)
  mask=(r==5)&(j>=966)&(j<1008)
  if not mask.any():print(n,'no original mouth in view');continue
  p=o+d[mask]*h[mask,None];faces=j[mask];oldv,newv=interpolation(v5,new,v5,p,faces)
  fullmask=(rgb[mask].max(1)<22)&(oldv[:,:3].sum(1)!=0)&(oldv[:,8]<.24)
  deep+=int(fullmask.sum());raised+=int((fullmask&(newv[:,8]>.52)).sum())
  total+=int(mask.sum())
  print(n,'lip samples',int(mask.sum()),'black + original red below .24',int(fullmask.sum()),'lifted above .52',int((fullmask&(newv[:,8]>.52)).sum()))
  if n=='minesR10':
   q=local(p)
   for lo,hi in [(0,.33),(.33,.9),(.9,1.3),(1.3,1.75),(1.75,2.1)]:
    pick=(faces<978)&(q[:,2]>lo)&(q[:,2]<hi)
    u,v=[textured(z[pick],material[5][1])for z in [oldv,newv]]
    print('  lip depth %.2f..%.2f median diffuse RGB'%(lo,hi),np.median(u,0).round(1),'->',np.median(v,0).round(1))
   mask=(r==-3)&(j<978)
   p=o+d[mask]*h[mask,None];faces=j[mask]
   posed=v5.copy()
   posed[ix[966:978],:3]=t[42:54]
   v,_=interpolation(bins('tiled'),bins('tiled'),posed,p,faces)
   print('  original new cave floor median diffuse RGB',np.median(textured(v,material[1][1]),0).round(1))
   mask=(r==-5)&(j<978)
   p=o+d[mask]*h[mask,None];faces=j[mask]
   u,v=interpolation(stock,ring,ring,p,faces)
   print('  collar strip median diffuse RGB',np.median(textured(u,material[5][1]),0).round(1),'->',np.median(textured(v,material[5][1]),0).round(1))
 assert deep==raised
 print('total',total,'dark+tint',deep,'lifted',raised)
if __name__=="__main__":verify()

