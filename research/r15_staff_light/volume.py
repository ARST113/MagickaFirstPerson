"""Sample the frame-visible part of the stock 80-face point-light volume.
No graphics device or game used. Reads il numeric operations dumped by inspect.ps1.
"""
import math,json,sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.dont_write_bytecode=True
base=Path(__file__).parent.resolve()
sys.path.insert(0,str(base.parent/'r15_niflheim'))
from survey import front,here,csv
assert (here/'Front.exe').exists()
def sphere():
 # Replay only the vector and index array arithmetic before graphics setup.
 rows=(base/'sphere-math.txt').read_text(encoding="ascii").strip().splitlines()
 prog=[(line.split(': ')[0],*line.split(': ',1)[1].partition(' ')[::2])for line in rows]
 pc={addr:i for i,(addr,_,_)in enumerate(prog)}
 stack=[];local={};ip=0;limit=0
 push,pop=stack.append,stack.pop
 while ip<len(rows):
  addr,op,arg=prog[ip];ip+=1;limit+=1
  assert limit<50000
  if op.startswith('ldc.i4'):push(int(arg or op[-1]))
  elif op=='ldc.r8':push(float(arg.replace(',','.')))
  elif op.startswith(('ldloc','stloc')):
   var=int(arg[2:]if arg else op[-1])
   if op.startswith('ldloc'):push(local[var])
   else:local[var]=pop()
  elif op=='dup':push(stack[-1])
  elif op=='conv.u2':push(int(pop())%65536)
  elif op=='conv.r4':push(float(np.float32(pop())))
  elif op=='conv.r8':push(float(pop()))
  elif op in ('add','sub','mul','rem'):
   b,a=pop(),pop()
   push(a+b if op=='add'else a-b if op=='sub'else a*b if op=='mul'else a%b)
  elif op=='newarr':push(np.zeros((pop(),3))if arg.endswith('Vector3')else np.zeros(pop(),dtype=int))
  elif op=='ldelema':i=pop();push(pop()[i])
  elif op=='stelem.i2':x,i=pop(),pop();pop()[i]=x
  elif op=='stobj':x=pop();pop()[:]=x
  elif op=='stfld':x=pop();pop()['XYZ'.index(arg[-1])]=x
  elif op in ('br','br.s'):ip=pc[arg]
  elif op in ('blt','blt.s'):
   b,a=pop(),pop()
   if a<b:ip=pc[arg]
  elif op=='call':
   if '::get_Up' in arg:push([0,1,0])
   elif '::get_Down'in arg:push([0,-1,0])
   elif '::Sin'in arg:push(math.sin(pop()))
   elif '::Cos'in arg:push(math.cos(pop()))
   else:raise ValueError(arg)
  else:raise ValueError(op)
 assert len(stack)==0 and len(local[0])==42 and len(local[14])==240
 return local[0][local[14].reshape(-1,3)]
def ray(name,camkey,t,light,cam,frame=None):
 e=np.array([cam['position'][axis]for axis in 'xyz'])
 f=np.array([cam['direction'][axis]for axis in 'xyz']);f/=np.linalg.norm(f)
 right=np.cross(f,[0,1,0]);right/=np.linalg.norm(right)
 up=np.cross(right,f)
 if cam['render_active']:
  y,x=np.mgrid[0:90,0:160]
  ds=f+np.tan(cam['fov']/2)*(((x.ravel()[:,None]-79.5)*right+(44.5-y.ravel()[:,None])*up)/45)
  eyes=e+.15*ds
 else:
  # Stock overhead FOV differs from the saved FPS preference.
  # Cast a ray from the true eye straight at the torch instead.
  ds=(light-e)[None,:]
  eyes=e[None,:]
 ds/=np.linalg.norm(ds,axis=1)[:,None]
 native,nidx=front.segments(t,eyes,ds)
 flipped,fidx=front.segments(t[:,::-1],eyes,ds)
 d=np.linalg.norm(light-e)
 print(name,camkey,'dist to torch %.3f m'%d,'rays',len(nidx),'stock visible',sum(nidx>=0),'flipped visible',sum(fidx>=0),'min/max',np.round([flipped.min(),flipped.max()],2))
 if cam['render_active']and d<3:
  assert (nidx<0).all() and (fidx>=0).all()
 if not cam['render_active']:assert (nidx>=0).all()
 if frame:
  a=np.asarray(Image.open(frame).convert('RGB')).astype(np.float32)
  black=(a.max(2)<3)
  print('  all black (<3/max RGB) %.2f%%'%(100*black.mean()),'left floor mean',np.round(a[234:315,12:140].mean((0,1)),2),'middle floor mean',np.round(a[282:329,330:468].mean((0,1)),2))
def main():
 target=next(r for r in csv.reader((here/'lights.tsv').open('r',encoding='utf-8-sig'),delimiter='\t') if r[0]=='nh_s1'and r[2]=='light_torch3')
 light=np.array(target[4:7],dtype=float);radius=float(target[16]);print('torch',light,'r',radius)
 v=sphere()
 normals=np.cross(v[:,1]-v[:,0],v[:,2]-v[:,0])
 signed=np.sum(normals*v[:,0],axis=1)/np.linalg.norm(normals,axis=1)
 print('inward normals',sum(signed<0),'of',len(v),'min interior radius',round(-signed.max()*radius,2))
 assert (signed<0).all()
 t=v*radius+light
 data=base.parent/'r13_run'
 for arg in (sys.argv[1:]or ['live-35556/niflP6','live-35556/niflP7','live-35556/niflP8']):
  name,key=arg.split('/')
  cam=json.loads((data/(arg+'-state.json')).read_text(encoding='utf-8-sig'))['camera']
  ray(name,key,t,light,cam,data/(arg+'.png'))
if __name__=="__main__":main()
