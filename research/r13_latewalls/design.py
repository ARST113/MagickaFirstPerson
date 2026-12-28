from shape import *
class Rock:
 def __init__(self,name,root,ranges,a,b,c,y,sy,z,sz):
  self.name,self.root,self.ranges=name,root,ranges
  self.fit=(a,b,c,y,sy,z,sz)
  self.pre=np.array([[1,0,0,0],[-a,1/sy,0,0],[-b,0,1/sz,0],[-c,-y/sy,-z/sz,1]],float)
  tris,nav,pts,roots,tree,digest=load(name)
  assert roots[root]['visible_in_game'] and roots[root]['effect']=='RenderDeferredEffect' and roots[root]['index_start']==0 and 'cliff' in tx(roots[root])
  self.src=np.concatenate([tris[root][i:j]for i,j in ranges])
  self.local=self.src@self.pre[:3,:3]+self.pre[3,:3]
  self.ext=np.abs(self.local).max((0,1))
  self.pieces=[]
 def span(self,origin,across,drift,along,comment=''):
  t=self.local@np.array([drift,across,along])+origin
  self.pieces.append((t,origin,across,drift,along,comment))
  return t
 def mesh(self):return np.concatenate([t[0]for t in self.pieces]+([self.floor]if hasattr(self,'floor')else[]))
def drift():
 a=Rock('mi_s2',18,[(2821,2836),(2877,2909),(2937,2969),(2981,2995)],-.009,-.269,-16.932,11,9.3,-44.5,18.3)
 a.span((-5,13,-37),(11,2.4,0),(0,1,0),(-8,.1,46),'Approach above the rail track, following the bend.')
 a.span((14,13,-37),(-12,2.8,0),(0,.95,0),(-8,.1,46))
 a.span((32,13.8,-80),(0,-2.7,21),(0,1.1,0),(29,0,4),'The transverse passage at the blocked track.')
 a.span((55,14.4,-113),(14,2.5,0),(0,-1.05,0),(-5,0,39),'Join both sides above the crane and the secret ledge.')
 a.span((80,14.2,-113),(-14,2.7,0),(0,1.12,0),(-5,0,39))
 a.span((55,13.2,-157),(11,1.2,0),(0,1.05,0),(5,0,22),'Leave the door and exit area clear.')
 a.span((0,9,8),(0,12,0),(0,0,1.1),(26,0,1.25),'Turn back past the two ends of the tracks.')
 a.span((-15,7,5),(0,11,0),(.72,0,0),(-1,0,9))
 a.span((15,7,5),(0,11,0),(-.72,0,0),(1,0,9))
 a.span((52,9,-174),(0,12,0),(0,0,-1.5),(12,0,-2.6))
 a.floor=load(a.name)[0][17]@np.diag([1.73,.06,-.73])+[0,-.416,1.42]
 return a
def scaffold():
 a=Rock('mi_s3',4,[(5539,5545),(6068,6169),(6187,6220),(6565,6570),(6572,6574),(6649,6671)],.018,.003,18.074,6.8,6,-12.5,20.2)
 a.span((-37,-3,27),(0,22,0),(0,0,1.85),(66,0,-4),'Continue the back wall behind the entrance and the secret alcove.')
 a.span((27,2,23),(0,16,0),(1,0,0),(3,0,12))
 a.span((-101,1,-29),(0,16,0),(1.6,0,0),(-1,0,64),'Close the far break beyond the falling platform.')
 a.span((15,6,-105),(0,15,0),(0,0,-1.1),(22,0,4),'A rear face past the far exit.')
 a.span((-84,13,-39),(21,5,0),(0,1.15,0),(2,0,70),'Vault across the outer ledges, keeping the shaft below open.')
 a.span((-41,19,-39),(-26,-1.5,0),(0,1.5,0),(2,0,70))
 a.span((5,16,-39),(-24,4,0),(0,-1.1,0),(2,0,70))
 return a
def bridge():
 a=Rock('mi_s4',17,[(378,406),(432,456),(492,504),(1053,1055),(1114,1117)],.74,-.08,34.63,9.25,5.08,-88.5,18.25)
 a.span((-10,14.4,-29),(23,3.8,0),(0,.45,0),(-12,-1.4,45),'Approach to the water. Stay above the side tunnels.')
 a.span((28,14.4,-29),(-19,3.8,0),(0,-.55,0),(-12,-1.4,45))
 a.span((-6,15.8,-89),(26,4.4,0),(0,.53,0),(-3,0,49),'The high span above the drawbridge and lock.')
 a.span((41,15.8,-89),(-25,4.4,0),(0,-.55,0),(-3,0,49))
 a.span((31,15.3,-146),(14,2.2,0),(0,.37,0),(-6,0,28),'Rise past the far gate.')
 a.span((54,15.6,-146),(-14,2.6,0),(0,-.35,0),(-6,0,28))
 a.span((1,15,16),(0,8,0),(0,0,.4),(24,0,2),'Recessed return over the southern mine mouth.')
 a.span((7,16,-131),(0,7,0),(0,0,-.55),(24,0,-7),'Recess over the far arc, clear of the door animation.')
 return a
def cult():
 a=Rock('mi_s5BF',31,[(3538,3548),(3605,3623),(3924,3935),(4156,4164),(4426,4452),(4874,4885),(4887,4895)],-.15,-.28,-7,4.1,8.8,31.05,4.45)
 a.span((0,27,-2),(24,0,0),(0,1.1,0),(0,-.8,17),'The high crown meets the native stalactites.')
 a.span((-27,18,-1),(0,0,31),(0,-.9,0),(-11,-9,0),'Fold the rock behind the seated spectators.')
 a.span((29,18,0),(0,0,-31),(0,-.9,0),(13,-9,0))
 a.span((-3,18.75,24),(36,-.8,0),(0,-.8,0),(0,-9,11))
 a.span((3,20.8,-22),(-35,-.3,0),(0,-.72,0),(0,-7.8,-11))
 a.span((-12,-1,38),(0,19,4),(0,0,.6),(19,0,8),'Turn past the ends of the staircases.')
 a.span((15,5,-45),(0,15,0),(0,0,-1),(-23,0,-6))
 return a
def stats(a,pitches=(-12,0,12,22,38,57,79,89),stride=10,verbose=True):
 name=a.name
 tris,nav,pts,roots,tree,digest=load(name)
 old=np.concatenate(list(static(tris,roots).values()))
 eyes=nav.mean(1)+[0,.62,0]
 ds=fan(np.arange(0,359,stride),pitches)
 path=here/(name+'-'+str(len(ds))+'-base.npz')
 if not path.exists():
  h,j=rays(old,eyes,ds)
  np.savez(path,h=h,j=j,ds=ds)
 base=np.load(path)
 assert np.allclose(ds,base['ds'])
 h,j=base['h'],base['j']
 v,k=rays(a.mesh(),eyes,ds)
 print(name,len(a.mesh()),'faces, bounds',box(a.mesh()),'local',a.ext.round(2),'closest',round(v.min(),2))
 def count(f):return f.reshape(len(eyes),len(pitches),-1).sum((0,2))
 print('gaps before',count(j<0),'after',count((j<0)&(k<0)),'of',len(v)*len(ds)//len(pitches))
 print('new depth <6m',count((v<h)&(v<6)))
 for i,p in enumerate(a.pieces):
  if verbose:print(i,box(p[0]))
 return eyes,ds,h,j,v,k
if __name__=='__main__':
 for form in (drift,scaffold,bridge,cult):stats(form())

