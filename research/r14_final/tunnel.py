from tint import *
from check import *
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

def tunnel():
 a=Fit("ru_s1")
 span=[(i,i+2)for i in [0,10,16,22,28,34,40,46]]
 a.comment('The level change waits three seconds. Navigation continues to Z=-156.90, collision to -158.04.')
 a.comment('Extend only the inside of the original arch, starting at its own back seam at -129.87829.')
 m=np.eye(4);m[2,2]=-1.80;m[3,2]=-129.87829*2.80
 a.add(8,span,m)
 pts=a.world(a.mesh()).reshape(-1,3)
 lo=np.floor(pts.min(0)-.12)
 hi=np.ceil(pts.max(0)+.12)
 a.code.append('RuinLining(scene,band,20,8,new int[]{'+spans(span)+'},\n                new Vector3(0,0,-129.87829f), new Vector3(1,1,-1.8f),\n                new BoundingBox('+vector(lo)+','+vector(hi)+'));')
 a.comment('Keep the end stone beyond the collider and both trigger paths.')
 a.mirror(8,[(416,423)],2,-287.9883)
 a.source(0,28,(27.77684,3.78563,-130.3281),(10.9949,0,0),(0,0,14.00253))
 a.cap(27.777,-158.135,38.772,-130.287,3.773,1,2)
 return a
def produce_tunnel():
 a=tunnel()
 src=(here/'Candidate.cs').read_text(encoding="utf-8-sig")
 text=(here/'Tint.cs').read_text(encoding="utf-8-sig")
 token='        private const string RuinsTiers = '
 body=once(src,token,'        private const string RuneGate = "Content/Levels/Ruins/ru_s1.xnb";\n        private const string RuneGateDigest = "'+a.hash+'";\n'+token)
 token='            new SceneLayout("ru_s2",true,RuinsTiers,RuinsTiersDigest),'
 body=once(body,token,'            new SceneLayout("ru_s1",false,RuneGate,RuneGateDigest),\n'+token)
 token='            if (model == RuinsTiers)'
 body=once(body,token,'            if (model == RuneGate)\n            {\n                surfaces = RuinsPassage(scene);\n                return;\n            }\n'+token)
 token='        private static Surface[] RuinsEntrance('
 extra=once(text,token,render(a,'RuinsPassage')+'\n'+token)
 extra=once(extra,'// Reuse the masked faces themselves a few centimetres inside the original\n        // portal. Keep their UVs and vertex normals, and leave the source effect intact.','// Reuse portal faces in local coordinates. Preserve the native UVs\n        // and leave the source effect intact.')
 (here/'AfterTunnel.cs').write_bytes(body.encode())
 (here/'Tunnel.cs').write_bytes(extra.encode())
 (here/'Tunnel.diff').write_bytes((diff('src/CastleDungeon.cs',src,body)+diff('src/CastleRuins.cs',text,extra)).encode())
def audit_tunnel():
 a=tunnel()
 m0=matrix_file('matricesTint.txt');m1=matrix_file('matricesTunnel.txt')
 assert m0.keys()|{a.name}==m1.keys()
 assert all(m1[n]==txt for n,txt in m0.items())
 print('All',len(m0),'captured layouts preserved.')
 real=matrix_mesh(a.name,m1[a.name],'AfterTunnel.cs')
 dif=np.max(np.abs(real-a.world(a.mesh())))
 print('world transform error',round(dif,6))
 assert dif<.00017
 local=real@a.axis
 assert not probe(a.n,local)
 print(len(a.n),'navigation prisms without contact from -0.05 to +2.10 m')
 moving(a.name,real)
 paths(a,local)
 t,slots=collision(a.name)
 floor=t[slots==5]@a.axis
 part=floor[floor[:,:,2].min(1)<-136]
 assert len(part)==2
 lo=part.reshape(-1,3).min(0)
 hi=part.reshape(-1,3).max(0)
 print('slot 5 native collision',lo.round(3),hi.round(3))
 assert np.min(a.n[:,:,2])>-157 and lo[2]>-158.06
 assert local[16:23,:,2].max()<lo[2]-.03
 print('End visible at',local[16:23,:,2].mean().round(4),'past native floor.')
 grid=np.array([(x,5.06,z)for x in np.linspace(30.69,36.62,7)for z in np.linspace(-130.37,-157.99,13)])
 ds=fan(np.arange(0,360,4),[-88,-60,-30,-15,-9,-5,-2,0,4,8,12,17,24,36,45,65,88])
 v,k=rays(local,grid,ds)
 h,j=rays(a.static(),grid,ds)
 missing=(k<0)&(j<0)
 print(len(grid),'positions',k.size,'rays beyond the seam,',(j<0).sum(),'unbounded before,',missing.sum(),'after including old mask.')
 assert not missing.any()
 # Without the original mask, rays looking back along the original tunnel may still see sky.
 assert not (k[:,ds[:,2]<=0]<0).any()
 check=np.array([[0,-1.,0.]])
 u,w=rays(part,grid,check);q,g=rays(local,grid,check)
 assert not (g<0).any() and not(w<0).any()
 assert np.abs(u-q).max()<.014
 print('Max floor discrepancy to collider',np.abs(u-q).max().round(4),'m')
 print('PASS. No original opaque mask or scripted fade altered.')
if __name__=='__main__':
 if '--test'in sys.argv:audit_tunnel()
 else:produce_tunnel()

