from candidate import *
def lining(a,root,ranges,pivot,scale):
 m=np.eye(4);m[:3,:3]=np.diag(scale);m[3,:3]=np.array(pivot)*(1.-np.array(scale))
 idx=len(a.pieces)
 a.add(root,ranges,m)
 t=a.pieces[-1][-1]
 raw=np.concatenate([a.t[root][i:j] for i,j in ranges])
 assert np.linalg.norm(t-raw,axis=2).max()<.079
 pts=a.world(t).reshape(-1,3)
 lo=np.floor(pts.min(0)-.12)
 hi=np.ceil(pts.max(0)+.12)
 a.code.append('RuinLining(scene,band,'+nums([a.angle,root])+',new int[]{'+spans(ranges)+'},\n                '+vector(pivot)+','+vector(scale)+',\n                new BoundingBox('+vector(lo)+','+vector(hi)+'));')
def facelift(f):
 a=f()
 if f==tiers:
  a.comment('Recover the original stone UVs where the lower tunnel and upper arrival arch fade to black.')
  lining(a,16,[(398,405),(487,490),(639,640),(648,649),(679,682)],(33.22,7,-77.5),(.995,.997,.9975))
  lining(a,16,[(550,552),(669,670),(672,674),(676,677)],(5.68,12,-72),(1,1,.996))
 if f==bridge:
  a.comment('The return arch and the secret alcove. Leave both lifting gate panels and their tracks alone.')
  lining(a,18,[(59,65)],(49.95,6,-62),(1,1,.996))
  lining(a,20,[(60,62),(227,229),(363,365),(367,373)],(6.11,9,-72.64),(.996,1,.996))
 if f==hall:
  a.comment('Original side walls, floor and the runner beyond the army gate carry near-zero vertex RGB.')
  lining(a,0,[(692,714)],(-92.5,7,.18),(1,.997,.994))
  lining(a,15,[(124,128),(130,132),(134,138)],(-92.5,-1.6,.15),(1,1.008,1.004))
 return a
helper="""        // Reuse the masked faces themselves a few centimetres inside the original
        // portal. Keep their UVs and vertex normals, and leave the source effect intact.
        private static void RuinLining(GameScene scene, MarshBand band, float degrees,
            int tree, int[] spans, Vector3 center, Vector3 scale, BoundingBox box)
        {
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(degrees));
            Matrix fit = Matrix.CreateTranslation(-center) * Matrix.CreateScale(scale)
                * Matrix.CreateTranslation(center);
            BiTreeRootNode donor = (BiTreeRootNode)scene.Model.Trees[tree];
            band.Pieces.Add(new Surface(donor,spans,axis * fit * Matrix.Transpose(axis),
                box).WithoutVertexTint());
        }

"""
def produce_tint():
 current=(here/'CastleRuins.cs').read_text(encoding='utf-8-sig')
 body=once(current,'using Microsoft.Xna.Framework;','using Microsoft.Xna.Framework;\nusing PolygonHead.Models;')
 for f,method,_ in cases:
  if f in (tiers,bridge,hall):body=once(body,render(f(),method),render(facelift(f),method))
 anchor='        private static Surface[] RuinsEntrance('
 body=once(body,anchor,helper+anchor)
 (here/'Tint.cs').write_bytes(body.encode())
 (here/'Tint.diff').write_bytes(diff('src/CastleRuins.cs',current,body).encode())
if __name__=='__main__':produce_tint()

