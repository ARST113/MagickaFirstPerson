from room import *
def vector(v):return 'new Vector3('+nums(v)+')'
def num(x):
 return str(int(x))if float(x).is_integer()else('%.6f'%x).rstrip('0')+'f'
def nums(v):return ','.join(map(num,v))
def frame(o,d,e):
 d=np.array(d,float);e=np.array(e,float)
 n=np.cross(d,e)
 t=np.eye(4);t[:3,:3]=np.array([d,e,n/np.linalg.norm(n)])
 t[3,:3]=o
 return t
def transform(t,m):return t@m[:3,:3]+m[3,:3]
def spans(s):return ','.join(f'{i},{k-i}'for i,k in s)
def upmatrix(axis):
 r=np.eye(4);r[:3,:3]=axis;return r
class Fit(Room):
 def __init__(self,name):
  super().__init__(name)
  self.pieces=[];self.code=[];self.sources={}
 def wall_source(self,root,start,p,d,h):
  self.source(root,start,p,d,(0,h,0))
 def source(self,root,start,p,d,e):
  self.code.append('band.Source('+str(root)+','+str(start)+','+vector(p)+',\n                '+vector(d)+','+vector(e)+');')
  self.selected=(root,[(start,start+2)],np.linalg.inv(frame(p,d,e)))
  self.sources[root,start]=self.selected[2]
 def comment(self,txt):
  self.code.append('// '+txt)
 def span(self,origin,d,e,nx=1,ny=1,method=None):
  root,ranges,norm=self.selected
  if method is None:
   method='band.Span('+vector(origin)+','+vector(d)+','+vector(e)+','+nums([nx,ny])+');'
  self.code.append(method)
  d=np.asarray(d,float)/nx;e=np.asarray(e,float)/ny
  for i in range(nx):
   for j in range(ny):
    p=origin+(i+i%2)*d+(j+j%2)*e
    fit=norm@frame(p,d if i%2==0 else -d,e if j%2==0 else -e)
    self.add(root,ranges,fit)
 def wall(self,x,z,x1,z1,y,y1,nx=1,ny=1):
  self.span((x,y,z),(x1-x,0,z1-z),(0,y1-y,0),nx,ny,'band.Wall('+nums((x,z,x1,z1,y,y1,nx,ny))+');')
 def cap(self,x,z,x1,z1,y,nx=1,ny=1):
  self.span((x,y,z),(x1-x,0,0),(0,0,z1-z),nx,ny,'band.Deck('+nums((x,z,x1,z1,y,nx,ny))+');')
 def add(self,root,ranges,matrix):
  a=self.t[root]
  block=np.concatenate([a[i:j]for i,j in ranges])
  self.pieces.append((root,ranges,matrix,transform(block,matrix)))
 def mirror(self,root,ranges,axis,offset,lower=0):
  m=np.eye(4);m[axis,axis]=-1;m[3,axis]=offset;m[3,1]=-lower
  self.add(root,ranges,m)
  self.code.append('band.Mirror('+str(root)+',new int[]{'+spans(ranges)+'},'+('true'if axis==0 else'false')+','+nums([offset,lower])+');')
 def mesh(self):return np.concatenate([t[3]for t in self.pieces])
 def dimensions(self):
  print(self.name,len(self.pieces),'instances',sum(len(t[1])for t in self.pieces),'ranges',len(self.mesh()),'faces',box(self.mesh()))
  for (k,i),m in self.sources.items():
   t=transform(self.t[k][i:i+2],m)
   print('  donor',k,i,'%.6f'%np.max(np.abs(t-np.round(t))), 'plane error','%.6f'%np.max(np.abs(t[:,:,2])))
def crypt():
 a=Fit('sw_s2S')
 a.comment('The octagonal stonework and its upper bevel return opposite the two recesses.')
 a.mirror(2,[(0,4),(14,18),(26,28),(30,36),(44,46),(48,50)],2,.006)
 a.wall_source(2,6,(-5.4585,0,-5.0012),(-.0019,0,3.3046),6.5171)
 a.wall(-3.19,7.15,3.44,7.15,-.47,6.53,2)
 a.wall(8.81,-5.08,8.81,-3.96,-.02,6.58)
 a.wall(8.81,3.77,8.81,5.08,-.02,6.58)
 a.wall(8.785,-5.06,8.785,5.06,6.53,7.58,3)
 a.span((8.81,7.53,-5.07),(0,0,10.14),(-.98,2.7,.0),3,1)
 a.comment('Only the north side of the staircase reaches its landing in the original.')
 a.wall(8.78,-4.065,23.72,-3.87,6.5,10.22,4)
 a.wall(22.75,-3.9,23.72,-3.81,5.6,6.54)
 a.wall(8.75,3.83,23.72,3.96,-.05,10.22,4,2)
 a.wall(23.68,-3.93,23.68,4.02,5.6,10.22,2)
 a.cap(22.7,-3.95,23.75,4.06,5.76)
 a.cap(-4.61,-6.27,8.86,6.27,10.16,4,2)
 a.cap(8.82,-4.12,23.74,4.12,10.145,4,1)
 return a
def abbey():
 a=Fit('sw_s3')
 a.comment('Leave the two breakable windows, their ghoul spawns and the damaged west parapet open.')
 a.wall_source(3,91,(-12.1127,9.7786,-43.8121),(7.8961,0,0),3.5853)
 a.wall(11.62,-15.86,11.62,-1.7,.16,13.4,2,3)
 a.wall(11.57,-15.78,17.35,-19.85,.16,13.4,1,3)
 a.wall(17.32,-19.81,17.32,-20.72,.16,13.4,1,3)
 a.wall(17.26,-20.7,35.65,-20.7,.16,13.4,2,3)
 a.wall(27.75,-28.73,35.65,-28.73,.16,13.4,1,3)
 a.wall(35.62,-28.78,35.62,-20.64,.16,13.4,1,3)
 a.comment('Enclose the arrival side beyond the two southern necromancer spawns.')
 a.wall(-12.19,-1.74,-5.72,-1.74,.17,13.4,1,3)
 a.wall(5.47,-1.74,11.67,-1.74,.17,13.4,1,3)
 a.wall(-5.75,-1.83,-5.75,13.76,.17,13.4,2,3)
 a.wall(5.51,-1.83,5.51,13.76,.17,13.4,2,3)
 a.wall(-5.8,13.72,5.55,13.72,.17,13.4,2,3)
 a.comment('Continue the floor past the last planks at both portals.')
 a.source(1,45,(-3.776,.265,-1.9958),(7.55,0,0),(-.011,0,4.6218))
 a.cap(-5.8,4.61,5.56,13.8,.253,2,2)
 a.cap(27.77,-28.78,35.7,-20.64,.253,1,2)
 a.comment('Return the same wood at the height of the existing cornice.')
 a.cap(-12.22,-43.92,11.68,-1.71,13.32,3,7)
 a.cap(-17.54,-34.68,-12.16,-15.54,13.31,1,3)
 a.cap(11.63,-34.7,17.39,-15.57,13.31,1,3)
 a.cap(17.35,-31.54,35.7,-19.72,13.30,2,2)
 a.cap(-5.84,-1.76,5.6,13.78,13.30,2,3)
 return a
def gallery():
 a=Fit('sw_s6')
 a.comment('Continue the original curved stair landing along the right side.')
 a.mirror(1,[(266,268),(401,403),(489,491)],0,.311)
 a.mirror(4,[(152,154)],0,.311)
 a.comment('Pairs of arches in the entry. Exclude the marble floor and all props.')
 a.mirror(0,[(0,2),(4,6),(8,26),(29,31),(33,49)],0,.49)
 a.mirror(3,[(0,80)],0,.49)
 a.mirror(6,[(0,100)],0,.49)
 a.mirror(9,[(128,256)],0,.49)
 a.wall_source(1,401,(-15.3006,11.2262,-22.3117),(0,0,14.1248),10.2976)
 a.wall(-15.34,-8.13,-3.4,-8.13,.12,21.58,1,2)
 a.wall(3.88,-8.13,15.65,-8.13,.12,21.58,1,2)
 a.wall(-3.5,-8.125,4,-8.125,6.14,21.59,1,2)
 a.wall(-3.59,-8.2,-3.59,3.1,6.14,7.2)
 a.wall(4.08,-8.2,4.08,3.1,6.14,7.2)
 a.wall(-3.58,2.38,-3.58,5.8,.12,7.22)
 a.wall(4.08,2.38,4.08,5.8,.12,7.22)
 a.wall(-3.67,5.74,4.16,5.74,.12,7.22)
 a.comment('Matching marble above both stair branches, clear of the shared exit.')
 a.source(0,51,(-3.41263,.159667,-22.2741),(7.31566,0,0),(0,.006324,14.10194))
 a.cap(-3.71,2.32,4.18,5.82,.15)
 a.cap(-4.47,-8.23,4.95,5.82,7.16)
 a.cap(-15.4,-33.32,15.71,-8.1,21.49,4,2)
 return a
def vlad():
 a=Fit('sw_s7BF')
 a.comment('Reflect the structural bays and jambs, without Simon, the throne or its occupant.')
 a.comment('The eastern floor is 3 cm lower. Sink the bases slightly and omit its eight existing sill faces.')
 a.mirror(1,[(0,156),(160,380)],0,.489,.042)
 a.mirror(2,[(0,3766)],0,.489,.042)
 a.mirror(4,[(6,8),(11,47),(51,53),(57,95),(99,135),(136,138),(142,185),(186,216),(217,247),(248,276),(301,331)],0,.489,.042)
 a.wall_source(4,152,(-3.5331,1.6843,1.3021),(-.0003,0,9.9663),7.3585)
 a.wall(-4.45,11.21,-4.45,15.54,-2.1,10.23)
 a.wall(4.97,11.21,4.97,15.54,-2.1,10.23)
 a.wall(-4.54,15.5,5.08,15.5,-2.1,10.23)
 a.comment('The runner stops before the back of the entry.')
 a.source(4,282,(-3.41234,.172315,-17.55642),(7.31528,0,0),(0,0,2.86561))
 a.cap(-4.55,11.18,5.11,15.6,.15)
 a.cap(-4.85,-19.02,5.42,15.64,10.08,1,8)
 a.cap(-9.4,-36.7,9.97,-18.95,10.09,2,4)
 return a
forms=[crypt,abbey,gallery,vlad]
if __name__=='__main__':
 for form in forms:form().dimensions()

