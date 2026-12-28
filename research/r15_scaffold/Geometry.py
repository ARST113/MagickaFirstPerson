from pathlib import Path
import math, numpy as np, hashlib
root=Path(__file__).resolve().parent.parent
content=root.parent.parent/'Content'
xnb=content/'Levels/Mines/mi_s3.xnb'
digest=hashlib.sha256(xnb.read_bytes()).hexdigest().upper()
obj=root/'r8_native_collision_all/collider_obj_y_up'/(digest[:16]+'_mi_s3.obj')
v=[]; f=[]; slots=[]
for line in obj.open():
 if line.startswith('# source_xnb_sha256='): assert line.split('=')[1].strip()==digest
 if line.startswith('o '): name=line.split()[1]
 if line.startswith('v '): v.append(tuple(map(float,line.split()[1:4])))
 if line.startswith('f '):
  f.append([int(i)-1 for i in line.split()[1:4]])
  slots.append(name)
T=np.array(v)[f]
import sys
if len(sys.argv)>1:
 moving=[]
 for ln in Path(sys.argv[1]).read_text().splitlines():
  if ln.startswith('mi_s3 '):
   print(ln)
   continue
  row=ln.split('\t')
  moving.append(np.array(row[1:],float).reshape(3,3));slots.append(row[0])
 T=np.vstack([T,np.array(moving)])
slots=np.array(slots)
import json,csv
def vec(p): return np.array([p[a] for a in ('x','y','z')])
run=root/'r13_run/live-15636'
def read(n): return json.loads((run/f'shaftMainH{n}-state.json').read_text(encoding='utf-8-sig'))
locators={row[1]: np.asarray(row[2:5],float) for row in csv.reader((root/'r13_map/mi_s3.tsv').open(encoding='utf-8-sig'),delimiter='\t') if row[0]=='point'}
center=locators['wobbly']
body=vec(read(30)['player']['position'])
eye=vec(read(30)['camera']['position'])
near=(T.min(axis=1)-center<8).all(axis=1)&(T.max(axis=1)-center>-8).all(axis=1)&(slots!='camera_mesh')
ns=np.where(near)[0]
a,b,c=T[near].transpose(1,0,2); e1=b-a;e2=c-a
def inter(fr,to,ray=False):
 d=to-fr
 p=np.cross(d,e2)
 det=(e1*p).sum(axis=1)
 mask=abs(det)>1e-8
 det[~mask]=1
 s=fr-a; q=np.cross(s,e1)
 u=(s*p).sum(axis=1)/det;v=(q*d).sum(axis=1)/det;t=(e2*q).sum(axis=1)/det
 mask&=(u>=0)&(v>=0)&(u+v<=1)&(t>=0)&((t<=1) if not ray else True)
 return [(round(float(t[i]),4),str(slots[ns[i]]),int(ns[i]),(fr+d*t[i]).round(4).tolist(),int(np.sign(det[i]))) for i in np.argsort(t) if mask[i]]
def aim(fr,to):
 x,y,z=to-fr
 return (round(math.degrees(math.atan2(x,z)),1),round(math.degrees(math.atan2(y,math.hypot(x,z))),1))
print('XNB validated',digest,'triangles',len(T),'nearby',len(ns))
print('body to target',aim(body,center),inter(body,center))
print('eye to target',aim(eye,center),inter(eye,center))
print('vertical ground under target',inter(center+[0,4,0],center-[0,4,0]))
print('vertical ground under player',inter(body+[0,4,0],body-[0,4,0]))
obstructed=0
for angle in range(0,360,15):
 z=math.cos(math.radians(angle));x=math.sin(math.radians(angle))
 p=center+[1.6*x,.59,1.6*z]
 ground=inter(p+[0,1,0],p-[0,3,0])
 if any(t[1]=='scaffolding/falling/' and t[-1]==1 for t in inter(p,center)): obstructed+=1
 print('%03d'%angle,p.round(2), 'ground',ground[0][3][1] if ground else '-', 'body blocked',len(inter(p,center)), 'eye blocked',len(inter(p+[0,.76,0],center)))
print('Scaffold first-frame forward-facing occlusion in 24 radial samples:',obstructed)
if len(sys.argv)>1:
 assert obstructed==24
 assert abs(inter(body,center)[0][0]-.8415)<.001
 assert inter(body,center)[0][1]=='scaffolding/falling/'
else: assert not inter(body,center)
print('distance between POI and actual target',round(float(np.linalg.norm(center-locators['poi_wobbly'])),3))
def arc(p,deg):
 d=center-p;horizontal=math.hypot(d[0],d[2]);yaw,pitch=aim(p,center)
 gap=(deg-yaw+180)%360-180
 return np.linalg.norm(d)<=4 and horizontal>0 and abs(d[1])<=2 and abs(gap)<81
for i in [30,49,55]:
 v=read(i);p=vec(v['player']['position']);yaw=math.degrees(v['camera']['yaw'])
 target=aim(p,center)[0]
 print('H%d range3d=%.3f currentYaw=%.1f targetYaw=%.1f in arc=%s after turn=%s'%(i,np.linalg.norm(center-p),yaw,target,arc(p,yaw),arc(p,target)))
assert arc(body,-40) and not arc(body,140)
assert not arc(np.array([-49.434,1.,1.078]),-24.)
print('Nominal damage before any external wards or combat modifiers')
for recipe in ['EEEEE','EFFFF','EQQQQ','EQQQF']:
 # Spell.GetSpellType chooses Beam for Arcane before Lightning.
 damage=225*min(1,recipe.count('E')) + 125*math.sqrt(recipe.count('Q')) + 60*math.sqrt(recipe.count('F'))
 print(recipe,'+ LMB:',int(damage),'per hit;',math.ceil(400/int(damage)),'hits; range',len(recipe)*.5+1.5)
print('REEEE + X2:',int(225*math.sqrt(4)),'before line-of-sight; range %.3f'%(10*math.sqrt(1/5)))
print('RRRRR + X2: 0 (Knockdown has no Damage bit)')
