"""Stress the projected entrance during the one-second transition.
Positions below are geometry probes, not a reconstruction of actual inputs.
"""
from native import *
from PIL import Image
def run():
 x=np.array([22.52,22.69,22.84,23.04,23.24,23.42,23.56])
 z=np.linspace(-90.19,-92.96,9)
 eyes=np.array([[xx,4.22443,zz] for xx in x for zz in z])
 d=screen(-179,3,80,45)
 # Clip the original moving leaf and any foreground texture out of these
 # tests to get the upper bound on the opening visible to the camera.
 h0,j0=front.rays(np.r_[extra,extra[:,::-1],t[114],t[114][:,::-1]],eyes,d)
 # Only rays wholly inside the original arch at its rear section can be
 # expected to have absolutely no glimpse of a courtyard.
 gap=room(1.,1.)
 old=[]
 for i,p0 in enumerate(eyes):
  u=(-91.43835-p0[2])/d[:,2]
  pts=p0+u[:,None]*d
  within=(pts[:,1]>2.466)&(distances(gap,pts).min(1)>.0001)
  old.append((u<.15)|within)
 mask=np.array(old)
 misses=mask&(j0<0)
 print('Fade stress. Camera X 22.52..23.56, Y 4.224, Z -90.19..-92.96, yaw -179, pitch +3.')
 print('Door ignored to reproduce near clipping. Poses',len(eyes),'rays into the arch',mask.sum(),'miss',misses.sum(),'nearest depth %.3f'%h0[mask].min())
 assert not misses.any() and np.min(h0[mask])>.35
 # Check the opaque rear panel and marble are not black in the source diffuse maps.
 path=base.parents[1]/'rebuild_all/textures/png/Surface'
 for label in ['Nature/Rock/stone00_0.png','Structure/Stone/wall_stone01_0.png','Structure/Floor/marblefloor01_0.png']:
  im=np.asarray(Image.open(path/label).convert('RGB')).astype(float)
  levels=np.percentile(im.mean(-1),[3,50,97])
  assert levels[0]>30
  print(label,'RGB mean percentiles (3 50 97)',np.round(levels,1))
 print('PASS. Source diffuse and geometric coverage only. No engine lighting measured.')
if __name__=="__main__":run()
