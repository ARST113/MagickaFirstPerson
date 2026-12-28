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
d={};totals={}
for row in csv.DictReader(open(here/'support.tsv'),delimiter='\t'):
 name,key=row['model'],row['key']
 d.setdefault(name,{})[key]=[np.array([float(row[x])for x in 'xyz']),float(row['gap']),row['part']]
for name,vs in d.items():
 for key,idx,gap in csv.reader(open(here/('static-'+name+'.tsv')),delimiter='\t'):
  vs[key]+=[float(gap),int(idx)]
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

def collision(name):
 path=next((here.parent/'r8_native_collision_all/collider_obj_y_up').glob('*_'+name+'.obj'))
 v1=[[0,0,0]];ids=[];slot=[]
 for l in path.read_text().splitlines():
  if l.startswith('o '):r=int(l.split('_')[-1]) if 'collision_slot_' in l else 99
  elif l.startswith('v '):v1.append([float(c)for c in l.split()[1:]])
  elif l.startswith('f '):
   ids.append([int(c.split('/')[0])for c in l.split()[1:]])
   slot.append(r)
 return np.array(v1)[np.array(ids)],np.array(slot)
def nearest_edges(t,points):
 a=t[:,:,[0,2]]
 v=a[:,[1,2,0]]-a
 norm=np.maximum(np.sum(v*v,axis=2),1.e-9)
 for p in points:
  r=p[::2]-a
  f=(r*v).sum(2)/norm
  d=np.linalg.norm(r-v*np.clip(f,0,1)[:,:,None],axis=2)
  yield float(np.min(d))
def basis(deg):
 a=np.radians(deg);return np.array([[np.cos(a),0,-np.sin(a)],[0,1,0],[np.sin(a),0,np.cos(a)]])
def major(t):
 a,b,c=t.transpose(1,0,2);n=np.cross(b-a,c-a);length=np.linalg.norm(n[:,::2],axis=1);deg=np.arctan2(n[:,0],n[:,2])
 return np.angle(np.sum(np.exp(1j*deg*4)*length))*180/np.pi/4

levels=here.parents[2]/'Content/Levels/EndOfWorld'
xml={f.stem:ET.parse(f).getroot() for f in levels.glob('*.xml')}
assert {k for k,t in xml.items()if t.findtext('model')=='ew_s3'}=={'ew_s3','ew_s5','ew2_s1'}
assert len(xml['ew_s5'].findall('.//Animation[@animation="cutscene_teleport_out"]'))==4
assert len(xml['ew2_s1'].findall('.//Animation[@animation="cutscene_teleport_in"]'))==4
assert xml['ew2_s1'].find('.//playAnimation[@name="cliff"]') is not None
assert xml['ew_s2'].find('.//playAnimation[@name="island3"]') is not None
assert xml['ew_s4'].find('.//spawnboss[@boss="grimnir"]') is not None
for name in ['ew_s2','ew2_s2']:
 interaction=xml[name].find('.//OnInteract[@locator="poi_moose"]')
 assert d[name]['poi_moose'][2]==interaction.get('animHighlight')+'@last'
 assert d[name]['poi_moose'][1]<.6
print('Examine locators on both moose animations confirmed. No new geometry on those scenes.')
for i in range(4):assert d['ew_s3'][f'teleport{i}'][3]<.70
parts={(r['model'],r['part']):r for r in csv.DictReader(open(here/'parts.tsv'),delimiter='\t')}
cliff=parts['ew_s3','cliff@first']
assert cliff['frames']=='60' and cliff['triangles']=='1546' and abs(float(cliff['time'])-4.7)<1.e-5
assert float(parts['ew_s3','cliff@last']['y1'])<-50
for i in range(6):assert int(parts['ew_s2',f'island{i}@first']['frames'])>1
gaps={}
for name,vs in d.items():
 navkeys=[k for k in vs if k.startswith('nav')]
 gaps[name]={k for k in navkeys if vs[k][3]>3}
 print(name,len(navkeys),'samples, >3 m to static geometry on',len(gaps[name]))
assert not gaps['ew_s1'] and not gaps['ew2_s2']
assert len(gaps['ew_s3'])==28
assert all(d['ew_s3'][k][2]=='cliff@first' and d['ew_s3'][k][1]<2.3 for k in gaps['ew_s3'])
print('All 28 static misses on ew_s3 belong to the moving cliff. The 4.7s animation belongs to ew2_s1, not ew_s5.')
def model(name):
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
 
 return tris,nav,pts,roots
name='ew_s2'
tris,nav,pts,roots=model(name)
q=[v[0]for k,v in d[name].items()if k.startswith('nav0-')]
p=[v[0]for k,v in d[name].items()if k.startswith('nav192-') and k in gaps[name]]
assert len(q)==4 and len(p)==3 and len(gaps[name])==7
ct,cs=collision(name)
rock=sample(tris[1],np.ones(len(tris[1])), np.array(q)+[0,2,0])
phys=sample(ct,cs,np.array(q)+[0,2,0])
for (_,z),(k,v) in zip(rock,phys): assert k==0 and abs(z-v)<1.e-5
assert max(nearest_edges(tris[27],p))<.49
print('ew_s2 rock agrees with native collision, 3 edge samples near island3 retained.')
name='ew_s4'
tris,nav,pts,roots=model(name)
assert gaps[name]=={'nav42-0','nav43-1','nav58-3'}
assert next(nearest_edges(tris[51],[d[name]['nav58-3'][0]]))<.045
grimnir=(here.parent/'r13_bosses/Grimnir.cs').read_text(encoding='utf-8-sig')
assert 'GetLocator(SPAWN_HASH[id, i]' in grimnir and 'iSeg.Delta.Y -= 7f' in grimnir
assert 'GetLocator(MINION_SPAWN_HASH[' in grimnir
keys=[f'{p}{letter}{i}' for p in ('start','spawn')for letter in 'abcdef'for i in range(4)]
assert all(f'"{k}".GetHashCodeCustom()' in grimnir for k in keys)
assert [k for k in keys if d[name][k][3]>3]==['startd3']
table=dict(t.split('\n',1)for t in (here/'matricesCandidate.txt').read_text().split('scene=')[1:])
r=np.fromstring(table[name],sep=' ')
assert len(r)==21 and tuple(r[:3])==(55,180,12)
native=tris[55]
candidate=native[180:192] @ r[3:12].reshape(3,3)+r[12:15]
assert np.min(nav[:,:,1])>1.0 and np.max(candidate[:,:,1])<.39
def gap(a,b):
 distances=[]
 for t in (a,b):
  v=t[:,:,::2];side=v[:,[1,2,0]]-v
  for x,z in side.reshape(-1,2):
   if np.hypot(x,z)<.001:continue
   n=np.array([-z,x])/np.hypot(x,z);pa=a[:,:,::2]@n;pb=b[:,:,::2]@n
   distances.append(max(pa.min()-pb.max(),pb.min()-pa.max()))
 return max(distances)
clear=[gap(candidate,native[i:i+12])for i in (168,204)]
assert min(clear)>.03 and max(clear)<.09
beam=-np.inf
for rid,t in tris.items():
 local=np.flatnonzero(((t.min(1)<=candidate.max((0,1))+[0,.12,0])&(t.max(1)>=candidate.min((0,1))-[0,.18,0])).all(1))
 for i in local:
  if gap(candidate,t[i:i+1])<=0:
   assert t[i,:,1].max()<candidate[:,:,1].min(),(rid,i,t[i])
   beam=max(beam,t[i,:,1].max())
assert .005<candidate[:,:,1].min()-beam<.012
print('Underboard support offset to native beams, same as adjacent planks',round(candidate[:,:,1].min()-beam,4))
print('One native plank',np.round([candidate.min((0,1)),candidate.max((0,1))],4).tolist(),'clearance to adjacent planks',np.round(clear,4))
q=np.array([d[name][k][0]for k in ('startd3','nav42-0','nav43-1')])
ct,cs=collision(name)
assert not any(np.isfinite(d[name][k][3])for k in ('startd3','nav42-0','nav43-1'))
for pt, (j,z), (k,v) in zip(q,sample(candidate,np.arange(len(candidate)),q),sample(ct,cs,q)):
 assert j!=-1 and k==3 and 0<z-v<.12
 print('XYZ',pt,'native collider',k,'Y',round(pt[1]-v,4),'plank top Y',round(pt[1]-z,4))
affected=[k for k,(i,s)in zip(pts,sample(candidate,np.arange(len(candidate)),pts.values())) if i!=-1]
assert affected==['startd3'],affected
print('24 player and 24 minion spawns supported. No overlap with 6 floating boss positions.')
a=basis(-30);c=np.array([-90,0,0])@a
f=np.concatenate([tris[i]for i in range(72,90)])@a-c
count=0
for k in ('startf0','startf1','startf2','startf3'):
 o=pts[k]@a-c
 rd=np.array([[1.77,y,z]for y in np.linspace(.80,4.,41)for z in np.linspace(-6.34,7.23,153)])-o
 h,j=hits(f,o,rd);assert not np.any(j<0)
 count+=len(j)
print(count,'rays hit the original city facade on arena F. No assembly beyond arena D required.')
print('EndOfWorld geometry checks passed.')

