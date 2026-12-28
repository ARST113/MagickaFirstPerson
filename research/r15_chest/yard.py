from views import *
def move(x,y,z):
 r=np.eye(4);r[3,:3]=x,y,z;return r
def yard(name='wc_s4',soil=True):
 a=Fit(name)
 # Same slope and texture density as the source, tucked behind the originals.
 band=move(.018,-3.4095,.012)
 a.add(64,[(169,173)],move(.018,-3.795,.012))
 a.add(64,[(173,181)],band)
 # Fill under the separated gateway piers, keeping the opening.
 a.add(64,[(57,59),(81,83),(97,99)],move(.018,-3,.012))
 a.add(64,[(55,57),(95,97)],move(-.018,-3,-.012))
 a.add(65,[(0,2)],move(-.018,-3,-.012))
 a.add(67,[(14,20),(68,80)],move(0,-.015,0))
 # Mirror through the terminal edge and follow the original walkable grass.
 bend=move(39.518574,0,-16.805283)@np.diag([1,1,-1,1])@upmatrix(basis(120))@move(-39.448574,0,16.835283)
 a.add(64,[(127,143),(173,181)],bend)
 a.add(64,[(173,181)],band@bend)
 a.add(67,[(0,14),(31,37),(45,49),(55,67)],bend)
 if soil:
  a.add(0,[(29,31)],move(0,-.02,.37))
 return a
if __name__=='__main__':
 a=yard()
 for i,sp,m,t in a.pieces:print(i,sp,box(t))

