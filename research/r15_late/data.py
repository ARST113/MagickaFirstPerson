import math,numpy as np, json,csv
from pathlib import Path
import hashlib
import xml.etree.ElementTree as ET
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj'
maps=here.parent/'r13_map'

levels=here.parents[2]/'Content/Levels'
objects=src
scenes=["ru_s1","ru_s2","ru_s3","ru_s3s","ru_s4","ru_s4s","ru_s5","ru_s6BF","nh_s1","nh_s2","nh_s3BF"]
def model(name):
 folder='Ruins' if name.startswith('ru_') else 'Niflheim'
 tree=ET.parse(levels/folder/(name+'.xml')).getroot()
 src=objects/folder
 fields=json.loads((src/(name+'.export.json')).read_text(encoding="utf-8-sig"))
 roots={r['id']:r for r in fields['roots']}
 v=[None]
 faces={}
 for ln in open(src/(name+'.obj')):
  if ln.startswith('o root_'):r=int(ln.split('_')[1]);faces[r]=[]
  elif ln.startswith('v '):v.append(list(map(float,ln.split()[1:4])))
  elif ln.startswith('f '):faces[r].append([int(k.split('/')[0])for k in ln.split()[1:]])
 v=np.asarray([[0,0,0]]+v[1:])
 tris={r:v[f]for r,f in faces.items() if f}
 def box(ts):return np.round([ts.reshape(-1,3).min(0),ts.reshape(-1,3).max(0)],2).tolist()
 nav=np.loadtxt(maps/(name+'-nav.tsv'),skiprows=1,usecols=range(1,10)).reshape(-1,3,3)
 pts={k[1]:np.array(k[2:5],float) for k in list(csv.reader(open(maps/(name+'.tsv'),encoding='utf-8-sig'),delimiter='\t'))[1:]}
 
 actual=hashlib.sha256((levels/folder/(tree.findtext('model')+'.xnb')).read_bytes()).hexdigest().upper()
 assert fields['source_sha256'].upper()==actual
 return tris,nav,pts,roots,tree,actual
def tx(m):return ','.join(Path(i['xnb_ref']).name for i in m['texture_refs']if i['role'].startswith('diffuse') and i['xnb_ref'])
def box(ts):return np.round([ts.reshape(-1,3).min(0),ts.reshape(-1,3).max(0)],2).tolist()
def sample(t,keys,p):
 a,b,c=t.transpose(1,0,2)
 u,v=b-a,c-a
 det=u[:,0]*v[:,2]-v[:,0]*u[:,2]
 ids=np.flatnonzero(abs(det)>1.e-7)
 lo=t.min(1);hi=t.max(1);lo[:,1]-=.2
 out=[]
 for point in p:
  f=ids[(point[0]>=lo[ids,0]) & (point[0]<=hi[ids,0]) & (point[2]>=lo[ids,2]) & (point[2]<=hi[ids,2]) & (point[1]>=lo[ids,1])]
  q=point-a[f]
  f1=(q[:,0]*v[f,2]-q[:,2]*v[f,0])/det[f]
  f2=(u[f,0]*q[:,2]-u[f,2]*q[:,0])/det[f]
  h=q[:,1]-u[f,1]*f1-v[f,1]*f2
  ok=(f1>=-1.e-5)&(f2>=-1.e-5)&(f1+f2<=1.00001)&(h>=-.2)
  if ok.any():
   i=np.argmin(np.where(ok,h,np.inf))
   out.append((keys[f[i]],h[i]))
  else:out.append((-1,np.inf))
 return out

def basis(deg):
 a=np.radians(deg);return np.array([[np.cos(a),0,-np.sin(a)],[0,1,0],[np.sin(a),0,np.cos(a)]])
def major(t):
 a,b,c=t.transpose(1,0,2);n=np.cross(b-a,c-a);length=np.linalg.norm(n[:,::2],axis=1);deg=np.arctan2(n[:,0],n[:,2])
 return np.angle(np.sum(np.exp(1j*deg*4)*length))*180/np.pi/4

def static(tris,roots):
 return {i:t for i,t in tris.items() if roots[i]['visible_in_game'] and tx(roots[i])}
if __name__=='__main__':
 for name in scenes:
  tris,nav,pts,roots,tree,digest=model(name)
  vis=static(tris,roots)
  allgeo=np.concatenate(list(vis.values()))
  p=nav.mean(1)
  print(name,len(tris),'roots',len(vis),'visible textured,',len(allgeo),'faces',len(nav),'nav',box(nav),len(pts),'locators')
  print('bounds',box(allgeo),'indoor',tree.findtext('Indoor','unknown'),'sky',tree.findtext('skymap','unknown'),'sha',digest)
  with open(here/(name+'-geo.txt'),'w')as fw:
   for i,t in tris.items():print(i,'V'if i in vis else '-',len(t),tx(roots[i]),roots[i]['effect'],*box(t),file=fw)
  rng=np.arange(len(allgeo))
  for sign in [1,-1]:
   u=np.array([1.,sign,1.]);eye=(p+[0,.6,0])*u
   samples=sample(allgeo*u,rng,eye)
   print('floor' if sign==1 else 'ceiling',sum(i!=-1 for i,g in samples),'/',len(eye),'<10m',sum(g<10 for i,g in samples))


