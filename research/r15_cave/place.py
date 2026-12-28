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

