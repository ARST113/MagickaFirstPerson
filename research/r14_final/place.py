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
def hexagon():
 a=Fit('ru_s3s')
 a.comment('The six-sided vault. Reflect the two open facets and the carved intermediate moulding.')
 a.mirror(15,[(12,20)],2,-.2282)
 a.mirror(5,[(0,2),(4,10),(12,16),(18,22),(24,28),(30,34)],2,-.2282)
 a.wall_source(15,20,(-15.5563,1.2811,-9.0388),(0,0,17.8494),9.1535)
 a.wall(-15.60,8.77,-.064,17.8,.29,1.33)
 a.wall(-.14,17.8,15.4,8.77,.29,1.33)
 a.comment('Use the break in the stone skirting for the carpeted entrance.')
 a.wall(15.35,-9.08,15.35,-2.91,.31,8.21)
 a.wall(15.35,2.77,15.35,8.86,.31,8.21)
 a.wall(15.35,-9.08,15.35,8.86,8.18,18.33)
 a.wall(15.31,-2.94,26.21,-2.94,.26,8.20)
 a.wall(15.31,2.787,26.21,2.787,.26,8.20)
 a.wall(26.16,-3.02,26.16,2.88,.26,8.2)
 a.cap(-15.64,-18.04,15.41,17.81,18.21,2,4)
 a.cap(15.31,-3.1,26.2,2.89,8.13)
 a.source(14,6,(12.0846,.597,-2.2356),(8.8382,0,0),(0,0,4.3398))
 a.cap(20.86,-2.98,26.22,2.84,.584)
 return a

def smith():
 a=Fit('ru_s4s')
 a.comment('The smithy retains its whole left wall and the lower lip. Match the upper and lower courses.')
 a.mirror(6,[(6,8),(14,20),(24,44),(52,56)],0,-.58)
 a.mirror(8,[(6,10),(18,22),(24,44),(52,66),(78,84)],0,-.58)
 a.source(8,80,(-6.7736,2.1881,-4.8187),(0,0,4.8445),(-.0028,8.6711,-.0002))
 a.wall(-6.77,4.58,-6.77,12.6,-.15,15.72,2,2)
 a.wall(6.19,4.58,6.19,12.6,-.15,15.72,2,2)
 a.wall(-6.8,12.55,6.25,12.55,-.15,15.72,3,2)
 a.comment('Continue the stone floor past the exit marker. The ceiling follows the top of the original masonry.')
 a.source(9,24,(-1.16626,-.0993,-.04125),(3.9201,0,0),(0,0,4.6644))
 a.cap(-6.85,4.56,6.25,12.61,-.114,3,2)
 a.cap(5.1,-7.68,6.32,4.62,-.116,1,2)
 a.cap(6.26,-7.64,8.94,-4.78,-.118)
 a.cap(-9.57,-18.15,9.0,-4.75,15.54,4,3)
 a.cap(-6.87,-4.82,6.28,12.67,15.52,3,3)
 return a

def hall():
 a=Fit('ru_s4')
 a.comment('Follow the surviving opposite scarps, leaving both side chambers and the gate axis open.')
 a.wall_source(0,310,(-26.148,.8274,-6.4911),(14.6451,0,0),9.2702)
 a.wall(-79.76,13.89,-35.29,13.89,-.14,18.54,3,2)
 a.wall(-35.33,13.92,-28.63,6.49,-.14,18.54,1,2)
 a.wall(-28.69,6.51,34.41,6.51,-.14,18.54,5,2)
 a.wall(2.41,-6.45,2.41,-8.70,4.68,18.54,1,2)
 a.wall(2.38,-8.58,6.17,-8.58,4.68,18.54,1,2)
 a.wall(6.14,-8.52,6.14,-10.97,4.68,18.54,1,2)
 a.wall(2.36,-6.54,20.07,-6.54,4.68,18.54,1,2)
 a.wall(19.68,-6.51,34.41,-6.51,-.14,18.54,1,2)
 a.wall(34.36,-6.53,34.36,6.54,-.14,18.54,1,2)
 a.wall(-117.35,-4.38,-117.35,4.75,-.14,18.54,1,2)
 a.comment('The crown and both sliding leaves rise above the main cornice. Step the ceiling over the gate.')
 a.wall(-85.72,-13.6,-72.85,-13.6,17.87,21.39)
 a.wall(-85.72,14.05,-72.85,14.05,17.87,21.39)
 a.wall(-85.67,-13.65,-85.67,14.09,17.87,21.39,2)
 a.wall(-72.9,-13.65,-72.9,14.09,18.37,21.39,2)
 a.source(0,266,(-9.47823,-.0993,-30.63685),(11.8666,0,0),(0,0,8.2792))
 a.cap(19.94,-6.54,34.43,6.59,-.116,1,2)
 a.cap(-72.98,-13.69,-28.61,14.11,18.42,4,3)
 a.cap(-85.76,-13.68,-72.82,14.16,21.32,1,3)
 a.cap(-28.68,-6.57,34.45,6.58,18.4,5,2)
 a.cap(-12.28,-33.28,6.22,-6.41,18.39,2,3)
 a.cap(-65.53,-19.93,-56.49,-13.39,18.4)
 a.cap(-117.47,-4.47,-85.61,4.82,17.92,3,1)
 return a
def dragon():
 a=Fit('ru_s6BF')
 a.comment('Debris first appears 50 m above the target. Three repeats of the unbroken 10.5 m')
 a.comment('stone course above the 23.43 m cornice keep the descending missiles in view.')
 for y in [21.91,32.397,42.884]:a.mirror(6,[(0,80)],0,0,-y)
 a.mirror(8,[(0,560)],0,0,-41.54)
 a.wall_source(6,2,(22.2072,1.5032,-6.2599),(0,0,9.5268),10.5014)
 a.wall(-22.29,11.46,22.29,11.46,-.38,54.89,5,5)
 a.cap(-22.36,-44.97,22.36,11.53,54.81,4,5)
 return a
def bridge():
 a=Fit('ru_s3')
 a.comment('The return gallery stops at the parapet. Reflect its dressed stone on the other side.')
 a.mirror(18,[(0,2),(7,9),(11,15),(27,53),(136,140),(143,149)],0,99.91)
 a.wall_source(18,9,(62.1096,-6.575,-65.3528),(8.2432,0,-12.2637),7.3717)
 a.wall(27.54,-47.78,27.54,-15.46,14.88,20.78,2)
 a.wall(72.38,-47.78,72.38,-24.64,14.88,20.78,2)
 a.wall(27.54,-47.78,27.54,-24.67,-6.64,2.61,2)
 a.wall(72.38,-47.78,72.38,-24.67,-6.64,2.61,2)
 a.wall(72.41,-47.75,72.41,-39.76,2.48,9.13)
 a.wall(27.54,-24.76,27.54,-15.46,2.41,14.94,1,2)
 a.wall(27.50,-15.52,35.75,-15.52,2.41,20.77,1,2)
 a.wall(35.69,-15.48,35.69,-24.79,-.08,20.77,1,2)
 a.wall(35.64,-24.76,41.94,-19.81,-.08,20.77,1,2)
 a.wall(64.16,-24.74,58.01,-19.82,-.08,20.77,1,2)
 a.wall(64.11,-24.69,72.42,-24.69,-.08,20.77,1,2)
 a.comment('The arriving force continues beyond the visible end of the red runner.')
 a.wall(41.87,-19.93,41.87,11.38,-.07,20.77,2,2)
 a.wall(58.06,-19.93,58.06,11.38,-.07,20.77,2,2)
 a.wall(41.81,11.32,58.12,11.32,-.07,20.77,1,2)
 a.source(10,116,(41.8718,0,-.4854),(16.1614,0,0),(0,0,4.3912))
 a.cap(41.8,3.83,58.16,11.41,-.015,1,2)
 a.cap(27.47,-24.76,35.79,-15.41,2.552,1,2)
 a.comment('Complete the outer arc along the native cliff. Keep the chasm under the bridge.')
 a.wall_source(20,77,(3.2551,-6.575,-68.4151),(5.7146,0,-8.4405),7.3717)
 a.wall(3.69,-56.88,7.23,-51.47,14.87,20.78)
 a.wall(7.16,-51.54,12.62,-48.08,14.87,20.78)
 a.wall(12.54,-48.13,19.12,-46.58,14.87,20.78)
 a.wall(19.05,-46.58,24.41,-46.89,14.87,20.78)
 a.wall(24.34,-46.88,27.61,-47.75,14.87,20.78)
 a.wall(72.28,-47.77,81.29,-46.61,-6.63,20.83,1,3)
 a.wall(81.22,-46.62,90.13,-51.22,-6.63,20.83,1,3)
 a.comment('The last upper segment has a single triangle (root 20, face 177). Back it from outside.')
 a.wall(90.10,-51.08,92.17,-56.33,14.91,20.78)
 a.cap(-3.17,-81.26,27.66,-46.49,20.55,3,4)
 a.cap(27.49,-81.26,72.49,-24.61,20.54,4,6)
 a.cap(72.28,-81.26,92.9,-46.53,20.55,2,4)
 a.cap(27.45,-24.73,64.28,-15.39,20.52,3)
 a.cap(41.77,-15.5,58.15,11.44,20.51,2,3)
 return a
def tiers():
 a=Fit('ru_s2')
 a.comment('The upper exit continues 5.2 m past the end of the original vaulted landing.')
 a.source(16,54,(-2.5562,7.4759,-41.2333),(3.7924,0,0),(0,0,3.8317))
 a.cap(-9.01,-41.27,-2.49,-37.36,7.462,2)
 a.comment('The eastern collision floor under the outside troll reaches X=75.50, 11 m past the snow.')
 a.cap(63.34,-10.35,75.56,13.97,-3.113,2,4)
 a.source(19,12,(60.5923,-.0518,-25.1046),(2.8262,0,5.0976),(0,17.8335,.0002))
 a.wall(-8.98,-41.25,-2.49,-41.25,7.4,17.58)
 a.wall(-8.98,-37.38,-2.49,-37.38,7.4,17.58)
 a.wall(-8.92,-41.29,-8.92,-37.36,7.4,17.58)
 a.cap(-9.01,-41.31,-2.45,-37.31,17.49)
 a.comment('The model ends abruptly along the arrival side. Reuse its east gate, leaving the breach and snow trolls clear.')
 a.wall(.78,22.17,10.48,22.17,-4.55,38.39,1,2)
 a.wall(10.42,22.26,63.56,22.26,-4.55,38.39,6,2)
 a.wall(63.47,22.33,78.77,9.82,-9.6,38.39,2,2)
 a.wall(78.71,9.89,78.71,-20.97,-9.6,38.39,4,2)
 a.wall(78.74,-20.86,63.36,-19.98,-9.6,38.39,2,2)
 a.comment('The outside troll starts behind the broken south-east opening. The snow shelf stays passable.')
 a.wall(78.72,-20.95,78.72,-49.91,-8.4,38.41,3,2)
 a.wall(78.76,-49.85,53.79,-50.01,-8.4,38.41,3,2)
 a.wall(53.88,-59.28,53.88,-49.74,33.96,38.39)
 a.source(16,399,(27.61676,6.01043,-89.11856),(0,0,11.6192),(.00092,11.7709,0))
 a.cap(27.54,-89.18,38.92,-71.88,17.69,1,2)
 a.cap(3.55,-79.75,7.76,-71.86,17.34)
 a.cap(.76,-72.07,53.94,22.38,38.19,4,7)
 a.cap(53.76,-50.08,78.86,22.43,38.14,2,5)
 return a
forms=[tiers,bridge,hexagon,hall,smith,dragon]
if __name__=='__main__':
 for form in forms:form().dimensions()

