import math,numpy as np, json,csv
from pathlib import Path
import hashlib
import xml.etree.ElementTree as ET
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/EndOfWorld'
maps=here.parent/'r13_map'
def tx(k):return ','.join(Path(i['xnb_ref']).name for i in roots[k]['texture_refs']if i['role'].startswith('diffuse') and i['xnb_ref'])
def hits(tri,origin,dirs,far=128):
 # Batch Moller-Trumbore in camera space. Rays and vertices are in XNA order.
 a,b,c=tri.transpose(1,0,2)
 e1=b-a;e2=c-a
 normal=np.cross(e1,e2)
 delta=origin-a
 sided=np.sign(np.einsum('ij,ij->i',-normal,delta))[:,None]
 n1=np.cross(delta,e2)*sided
 n2=np.cross(e1,delta)*sided
 n3=normal*sided-n1-n2
 s=-np.einsum('ij,ij->i',normal,delta)*sided[:,0]
 out=[];idx=[]
 for p in range(0,len(dirs),512):
  rays=dirs[p:p+512]
  uv=np.einsum('ij,kj->ik',n1,rays)
  mask=uv>=-1.e-7
  mask&=np.einsum('ij,kj->ik',n2,rays)>=-1.e-7
  mask&=np.einsum('ij,kj->ik',n3,rays)>=-1.e-7
  mask&=s[:,None]>1.e-8
  j,k=np.where(mask)
  dep=s[j]/np.maximum(1.e-10,np.einsum('ij,ij->i',normal[j]*sided[j],rays[k]))
  dep[dep<=1.e-3]=far+1
  depth=np.full(len(rays),float(far))
  np.minimum.at(depth,k,dep)
  part=np.full(len(rays),-1)
  valid=(dep>1.e-3)&(dep==depth[k])&(s[j]>1.e-8)
  part[k[valid]]=j[valid]
  out.append(depth); idx.append(part)
 return np.concatenate(out),np.concatenate(idx)

levels=here.parents[2]/'Content/Levels'
folder=levels/'EndOfWorld'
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

names=[]
for ch,f in [(6,'EndOfWorld'),(12,'EndOfWorld2')]:
 xml=ET.parse(levels/(f+'.lvl')).getroot()
 assert xml.findtext('Name')=='#Chapter_'+f'{ch:02d}'
 for s in xml.findall('./Scenes/Scene'):
  n=Path(s.text).stem
  data=ET.parse(levels/s.text).getroot()
  model=data.findtext('model')
  meta=json.loads((src/(n+'.export.json')).read_text(encoding="utf-8-sig"))
  assert data.findtext('Indoor','false').lower()=='false' and data.findtext('skymap').endswith('Horizon')
  assert meta['source_sha256'].upper()==hashlib.sha256((folder/(model+'.xnb')).read_bytes()).hexdigest().upper()
  if model not in names:names.append(model)
  print('chapter',ch,n,model,'exterior, horizon, XML and asset hash OK')
for name in names:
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
 
 net={k:q for k,q in tris.items() if roots[k]['visible_in_game'] and tx(k)}
 t=np.concatenate(list(net.values()));keys=np.concatenate([np.full(len(q),k)for k,q in net.items()])
 # Centre and three interior points. Outer edges can legitimately border the void.
 points={k:q for k,q in pts.items()}
 for i,w in enumerate([[1/3]*3,[.76,.12,.12],[.12,.76,.12],[.12,.12,.76]]):
  for j,q in enumerate(np.einsum('j,ijk->ik',w,nav)):points[f'nav{j}-{i}']=q
 p=np.asarray(list(points.values()))
 sampled=sample(t,keys,p)
 with open(here/('spots-'+name+'.tsv'),'w')as fw,open(here/('static-'+name+'.tsv'),'w')as gg:
  for (k,q),(index,gap) in zip(points.items(),sampled):
   print(k,*q,sep='\t',file=fw)
   print(k,index,gap,sep='\t',file=gg)
 navresult=np.asarray(sampled[len(pts):])
 print(name,len(nav),'nav faces',len(pts),'locators',int((navresult[:,0]<0).sum()),'no static support of',len(navresult),'gap >3m',int((navresult[:,1]>3).sum()))

