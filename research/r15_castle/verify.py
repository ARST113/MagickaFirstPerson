from native import *
def patch():
 c=(base/'Proposed.cs').read_text('utf-8-sig')
 m=(base/'Marsh.cs').read_text('utf-8-sig')
 assert f'private const string SwampVillage = "{target}";' in c
 assert f'private const string SwampVillageDigest = "{digest}";' in c
 assert c.count('new SceneLayout("sw_s5",false,SwampVillage,SwampVillageDigest)')==1
 assert c.count('if (model == SwampVillage)')==1 and 'surfaces = CastlePassage(scene);' in c
 assert "layout.Sha256" in c and "entry.Indoors == scene.Indoors" in c
 assert len(a.x.findall('.//changescene[@scene="sw_s6"]'))==1
 assert a.x.find('.//changescene[@scene="sw_s6"]').attrib['transitionTime']=='1'
 x=(base.parents[1]/'src/LevelGeometryOverlay.cs').read_text()
 assert 'active && mirrorEnabled && CastleDungeon.Matches' in x and 'RuntimeHooks.RenderActive' in x
 for row in rowsM:
  k,start,count=map(int,row[:3])
  assert k in [42,71,79] and start>=0 and start+count<=a.r[k]['primitive_count']
  assert a.r[k]['visible_in_game'] and a.r[k]['effect']=='RenderDeferredEffect'
  assert a.r[k]['index_start']==0 and np.allclose(a.u[k][start:start+count,:,:2],a.u[k][start:start+count,:,2:4])
  slot=int(row[-2])
  assert slot==int(k==79)
  assert ('stone00_0' if k!=42 else 'wall_stone01_0') in tx(a.r[k]).split(',')[slot]
 print('Scene sw_s5 outdoors SHA256',a.hash)
 print('PASS 26 source spans,',len(extra),'triangles winding independent, matching source UV, layers, ranges and bounding boxes')
 print('Interior bounds',box(extra),'floor bounds',box(t[114]))
def tint():
 raw=np.fromfile('vertex114.bin','<f4').reshape(15,15)
 now=np.fromfile('floor114.bin','<f4').reshape(15,15)
 idx=np.fromfile('index114.bin','<u2').reshape(16,3)
 assert np.allclose(raw[idx,:3],t[114])
 assert np.array_equal(raw[:,:8],now[:,:8]) and np.array_equal(raw[:,11:],now[:,11:])
 assert np.all(now[:,8:11]>=raw[:,8:11]) and np.array_equal(raw[raw[:,2]>-91],now[now[:,2]>-91])
 assert np.min(now[:,8:11])>.42
 for z in np.unique(raw[:,2])[::-1]:
  j=raw[:,2]==z
  print('floor Z %.3f, Y %.3f, min RGB %.3f -> %.3f'%(z,raw[j,1].mean(),raw[j,8:11].min(),now[j,8:11].min()))
 print('PASS original positions, normals, UVs, layer mix and bright threshold unchanged')
def arch():
 frontEdge=extra[:,:,2].max()
 pts=clipped(slide,frontEdge)
 assert len(pts)>0
 hull=room(rowsM[0,3],rowsM[0,7])
 gap=distances(hull,pts)
 old=distances(room(1,1),pts)
 print('Left door',slide.shape[0],'poses x',slide.shape[1],'faces. Min clearance before %.6f m, widened %.6f m'%(old.min(),gap.min()))
 assert old.min()<0 and gap.min()>.29
 assert (t[108][:,:,2]>frontEdge).all() and (t[111][:,:,2]>frontEdge).all()
 assert frontEdge< -91.4 and frontEdge> -91.438
 assert np.min(extra[:,:,2]) > t[114][:,:,2].min()
 rows=list(csv.reader(open(maps/'sw_s5.tsv',encoding='utf-8-sig'),delimiter='\t'))
 gate=next(q for q in rows if q[1]=='trigger_hard')
 center=np.array(gate[2:5],float)
 ext=np.array(gate[5:11],float)
 rear=np.max(extra[-4:,:,2])
 print('trigger_hard limits',ext,'back wall Z %.5f, distance past far bound %.3f m'%(rear,ext[2]-rear))
 assert ext[2]-rear>8.66
 # At max speed 5 m/s, a full second of forward walking plus all trigger width.
 # Sample 3 eye heights and five lanes, on and well beyond the transition.
 eyes=np.array([[x,y,z]for x in [22.42,22.72,23.20,23.65,24.3]for y in [4.1,4.224,4.59]for z in np.linspace(-91.46,-98.62,20)])
 side=distances(hull,eyes).min()
 print('Minimum side or ceiling distance on 300 passage samples %.3f m'%side)
 assert side>.8 and eyes[:,2].min()-rear>3.5
 # Wide frontal cones all the way to the ramp. No exterior geometry is
 # included, so each ray must meet the vault, floor or terminal masonry.
 ds=front.fan(np.arange(94,267,3),[-81,-70,-58,-48,-37,-27,-20,-14,-9,-5,-3,-1,0,1,3,7,12,17,24,31,45,57,70,83])
 h,j=front.rays(np.r_[extra,extra[:,::-1],t[114],t[114][:,::-1]],eyes,ds)
 print('Passage samples',j.size,'miss',np.sum(j<0),'minimum depth %.4f m'%h.min())
 if np.any(j<0):
  a0,b0=np.where(j<0);print('bad samples',eyes[a0[:4]],ds[b0[:4]])
 assert np.all(j>=0) and h.min()>.8
 print('PASS sweep, aperture, floor profile and interior coverage')
if __name__=='__main__':patch();tint();arch()
