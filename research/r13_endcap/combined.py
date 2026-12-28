"""Recheck all captured matrices against one integrated CastleDungeon snapshot."""
from pathlib import Path
import hashlib, json,io
import numpy as np
from collections import Counter
here=Path(__file__).parent.resolve()
code=(here/'CastleDungeon.cs').read_text(encoding='utf-8-sig')
data=(here/'combined.txt').read_text().split('scene=')[1:]
compares={'havindr_s1':[],'havindr_s2':['matrix.txt'],'havindr_s3':['matrix3market.txt','matrix3stalls.txt'],'havindr_s4':['matrix4.txt'],'havindr_s5':['matrix5.txt'],'havindr_s7BF':['matrix7.txt']}
snapshot=hashlib.sha256((here/'CastleDungeon.cs').read_bytes()).hexdigest().upper()
print('CastleDungeon.cs',snapshot)
expected_o={'havindr_s1':(19,5646),'havindr_s2':(25,306),'havindr_s3':(188,13316),'havindr_s4':(185,7338),'havindr_s5':(40,164),'havindr_s7BF':(45,154)}
for part in data:
 name,columns=part.split('\n',1)
 assert name in compares
 src=here.parents[1]/'rebuild_all/output/geometry_obj/Havindr'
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
 digest=hashlib.sha256((here.parents[2]/('Content/Levels/Havindr/'+name+'.xnb')).read_bytes()).hexdigest().upper()
 assert digest==fields['source_sha256'].upper() and digest in code
 assert ('"'+name+'"').lower() in code.lower()
 rows=np.loadtxt(io.StringIO(columns))
 assert np.isfinite(rows).all()
 merged=Counter(columns.strip().splitlines())
 for sample in compares[name]:
  expected=Counter((here/sample).read_text().strip().splitlines())
  assert not expected-merged,(name,sample,list((expected-merged).keys())[:2])
  merged.subtract(expected)
 exits=[]
 total=0
 for row in rows:
  r,start,count=row[:3].astype(int)
  assert roots[r]['index_start']==0 and roots[r]['effect']=='RenderDeferredEffect' and roots[r]['visible_in_game']
  assert any(u['xnb_ref'] for u in roots[r]['texture_refs'] if u['role']=='diffuse0')
  assert start+count<=len(tris[r]) and start>=0 and count>=1
  mat=row[3:15].reshape(4,3)
  assert abs(np.linalg.det(mat[:3]))>1.e-6
  world=tris[r][start:start+count]@mat[:3]+mat[3]
  assert (world>=row[15:18]-.002).all() and (world<=row[18:]+.002).all(),(name,r,start,count,box(world),row[15:])
  total+=count
  if name=='havindr_s3' and r in [14,17]:
   exits.append((r,start,count,world,mat))
 if name=='havindr_s3':
  assert len(exits)==3
  for (r,first,count,world,mat),(node,yaw,x,dy,z) in zip(exits,[(17,185,223,-.34,-183.8),(17,8,229.9,-.34,-163.15),(14,71,242.8,-4.58,-174.45)]):
   assert (r,first,count)==(node,0,len(tris[node]))
   ox,oz={17:(126.597,-141.475),14:(128.045,-198.067)}[node]
   a=np.deg2rad(yaw)
   rot=np.array([[np.cos(a),0,-np.sin(a)],[0,1,0],[np.sin(a),0,np.cos(a)]])
   oracle=(tris[r]-[ox,0,oz])@rot+[x,dy,z]
   err=np.max(abs(oracle-world))
   assert err<.00015,(node,err)
   print(' MarketExitHouses',r,'deviation from VerifyMarketEnd.py',round(err,7))
  print(' MarketExitHouses triangles',sum(v[2]for v in exits))
 if snapshot in ('D7693B1EFA8E677CC4DFCC85259DBADD59EA358D711EF19A6A2500C6312F158F',
                 '4DFFBDCDABC597719EE9EDC28463FE2C5D7C531BD19866F0644DFB439B1DC94F'):
  assert expected_o[name]==(len(rows),total),(name,len(rows),total)
 print(name,len(rows),'ranges,',total,'triangles,',sum(merged.values()),'additional ranges from other patches')
assert len(data)==6
print("OK. All tested matrices still present in the merged source. Native ranges, textures, digests and bounds checked.")

