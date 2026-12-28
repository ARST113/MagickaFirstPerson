from pathlib import Path
import numpy as np
from PIL import Image
import json,csv
here=Path(__file__).parent.resolve()
shots=here.parent/"r13_run/live-14684"
things={r[1]:np.array(r[2:5],float)for r in list(csv.reader(open(here.parent/'r13_map/ew_s2.tsv', encoding="utf-8-sig"),delimiter='\t'))[1:]}
def load(name):
 f=shots/("ewRideH"+str(name)if isinstance(name,int)else name)
 a=json.loads((f.parent/(f.name+"-state.json")).read_text(encoding="utf-8-sig"))
 data=a['camera']
 assert a['scene']['scene_name']=='ew_s2' and data['render_active']
 assert Image.open(f.with_suffix('.png')).size==(800,450)
 d=np.array([data['direction'][k] for k in 'xyz']); p=np.array([data['position'][k] for k in 'xyz'])
 right=np.cross(d,[0,1,0]);right/=np.linalg.norm(right)
 up=np.cross(right,d)
 return p,np.column_stack([right,up,d]),225/np.tan(data['fov']/2)
def project(name,v):
 p,d,f=load(name)
 u=(v-p)@d
 return np.array([400+f*u[0]/u[2],225-f*u[1]/u[2],u[2]])
def ray(name,x,y):
 p,d,f=load(name)
 v=d@np.array([(x-400)/f,(225-y)/f,1])
 return p,v
def transfer(src,dst,x,y):
 p,v=ray(src,x,y)
 return project(dst,p+v)
def fit(records,offset=13.0):
 rows=[];rhs=[]
 for name,x,y in records:
  eye,d,f=load(name)
  ux,uy=(x-400)/f,(225-y+offset)/f
  for line in (d[:,0]-ux*d[:,2],d[:,1]-uy*d[:,2]):
   rows.append(line);rhs.append(line@eye)
 return np.linalg.lstsq(rows,rhs,rcond=None)[0]
first=[(4,344,97),(5,373,216.5),(6,127.5,254.5),(7,454.5,214.5),('Ew-Ray-Aim-H',256.5,240.5)]
second=[(5,624.5,220.5),(6,400,244),(9,716.5,256),('Ew-Ray-Aim-H',436.5,240.5)]
third=[(5,776,253.5),(6,475,259.5),('Ew-Ray-Aim-H',491,225.5)]
groups=[first,second,third]
def audit():
 out=open(here/'anchors.tsv','w')
 def sample(name,point,visible):
  p,d,f=load(name)
  row=np.r_[p,d[:,2],point,2*np.arctan(225/f),int(visible)]
  print(name,*row,sep='\t',file=out)
 count=0
 for n,records in enumerate(groups,1):
  point=fit(records)
  print('Track',n,'fitted anchor XYZ',point.round(2))
  for name,x,y in records:
   f=shots/("ewRideH"+str(name)if isinstance(name,int)else name)
   img=np.asarray(Image.open(f.with_suffix('.png')).convert('RGB')).astype(int)
   strip=img[int(y),round(x)-17:round(x)+17]
   assert np.all(strip[:,0]>1.6*strip[:,1])
   sx,sy,depth=project(name,point)
   error=np.linalg.norm([sx-x,sy+13-y])
   assert error<1.4
   visible=name in [9,'Ew-Ray-Aim-H']
   assert (depth>0)==visible
   print(' ',name,'measured',x,y,'W',round(depth,2),'residual px',round(error,3),'keep'if visible else 'remove')
   sample(name,point,visible);count+=1
  if n==1:
   for name,expected in [(8,454.5),(9,469.5),(10,420),('ewMooseH1',635)]:
    sx,sy,depth=project(name,point)
    assert abs(sx-expected)<(8 if name=='ewMooseH1' else 1)
    assert (depth>0)==(name in [9,10])
    sample(name,point,name in [9,10])
    print('  validation',name,'X',round(sx,2),'signed W',round(depth,2))
 out.close()
 print('PASS',count,'bar observations, 3 tracks. Centers are fitted estimates, not game state positions.')
if __name__=='__main__':audit()

