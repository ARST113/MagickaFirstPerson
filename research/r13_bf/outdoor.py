import math,numpy as np, json,csv
from pathlib import Path
import hashlib
import xml.etree.ElementTree as ET
here=Path(__file__).parent.resolve()
src=here.parents[1]/'rebuild_all/output/geometry_obj/BattleField'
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
for sn in (1,2,3):
 name='bf_s'+str(sn)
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
 
 folder=here.parents[2]/'Content/Levels/BattleField'
 assert fields['source_sha256'].upper()==hashlib.sha256((folder/(name+'.xnb')).read_bytes()).hexdigest().upper()
 xml=ET.parse(folder/(name+'.xml')).getroot()
 assert xml.findtext('model')==name and xml.findtext('Indoor','false').lower()=='false'
 print(name,len(nav),'nav triangles,',len(tris),'nodes',sum(map(len,tris.values())),'static triangles')
 print('start',pts['start0'],'end trigger',pts['trigger_exit'])
 if sn<3:
  k=47 if sn==1 else 62
  print(k,tx(k),box(tris[k]))
  if sn==2:
   print('scripted animations',sorted(set(e.attrib['name']for e in xml.iter()if e.tag.lower()=='playanimation')))
  continue
 print('scripted animations',sorted(set(e.attrib['name']for e in xml.iter()if e.tag.lower()=='playanimation')))
 ids=[i for i,q in enumerate(tris[17]) if q[:,2].min()<-159 and q[:,0].mean()<30]
 assert len(ids)==14
 print('stronghold gate',box(tris[17][ids]),'end_point',pts['end_point'])
 t=np.concatenate([q[q[:,:,2].min(1)<-147]for q in tris.values()])
 for o in ((25.31,2.4,-142),(25.34,2.4,-146.29),(25,2.45,-149.75),(24.9778,2.4,-157.72),(24.25,2.5,-161)):
  dest=np.array([[x,y,z]for z in np.linspace(-159.6,-167,52) for y in np.linspace(.735,1.35,20) for x in [20,27.8]])
  d=dest-np.array(o)
  d/=np.linalg.norm(d,axis=1,keepdims=True)
  ds,j=hits(t,o,d)
  print('lower wall targeted samples',o,'missing',np.sum(j<0),len(j))

