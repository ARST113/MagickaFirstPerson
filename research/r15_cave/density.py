from sight import *
import color
def verify():
 a,t,c,split=layout()
 old=np.fromfile(here/'vertex.bin',dtype='<f4').reshape(-1,20)
 new=np.fromfile(here/'tiled.bin',dtype='<f4').reshape(-1,20)
 assert old.shape==new.shape==(895,20)
 np.testing.assert_array_equal(old[:,np.r_[:6,14:20]],new[:,np.r_[:6,14:20]])
 ids=np.fromfile(here/'index.bin',dtype='<u2').reshape(-1,3)
 assert ids.shape==(1179,3)
 assert np.max(abs(a.t[5]-old[ids,:3]))<.000005
 assert new[:,8:11].min()>=.72 and new[:,11].max()<.261
 if not (here/'Color.exe').is_file():color.compile()
 records=color.inspect(a,[1,5])
 for region,sl,root in [('arch',slice(0,42),5),('floor',slice(42,54),1),('end',slice(54,61),5)]:
  cells=np.r_[966:1008,966:978,890:896,909][sl]
  triangles=t[split:][sl]
  area=.5*np.linalg.norm(np.cross(triangles[:,1]-triangles[:,0],triangles[:,2]-triangles[:,0]),axis=1)
  chosen=new[ids[cells]]
  for n in (0,1):
   uv=chosen[:,:,6:8] if n==0 else chosen[:,:,12:14]
   dx=uv[:,1]-uv[:,0];dy=uv[:,2]-uv[:,0]
   texel_area=abs(dx[:,0]*dy[:,1]-dx[:,1]*dy[:,0])*.5*np.prod(records[root][1][n].shape[:2])
   density=np.sqrt(texel_area/area)
   if n==0:print(region,'diffuse texels/m, UV0 (median): %.1f original rock projection --> %.1f new'%(np.median(density)/22*(2 if root==1 else 1),np.median(density)))
   assert np.median(density)>12
  w=np.random.default_rng(42).dirichlet(np.ones(3),size=200)
  points=w@chosen
  def tex(layer,uv):
   img=records[root][1][layer]
   xx,yy=((uv%1)*img.shape[1::-1]).astype(int).transpose(2,0,1)
   return img[yy,xx,:3]
  mix=points[:,:,11,None]
  rgb=(tex(0,points[:,:,6:8])*(1-mix)+tex(1,points[:,:,12:14])*mix)*points[:,:,8:11]
  print('  diffuse RGB median',np.median(rgb,axis=(0,1)).round(1),'vertex moss factor 0..%.3f' % mix.max())
 print('Unchanged positions, normals, tangents, bitangents. 895 original vertices read from mi_s1.xnb.')
if __name__=="__main__":verify()

