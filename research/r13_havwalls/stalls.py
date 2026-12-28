"""Write a patch and an isolated helper for offline XNA transform checks."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
method="""        // The two long houses behind the stalls and the end house have
        // different projecting bays. Keep their existing roofs and posts.
        private static void MarketRow(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode house, Matrix place, bool retainWindow)
        {
            Matrix source = Matrix.CreateRotationY(MathHelper.ToRadians(-43.0694f)) *
                Matrix.CreateTranslation(-228.14038f,-1.67850f,-28.77849f);
            Vector3 p = Vector3.Transform(new Vector3(0,4,-4.8f),place);
            Vector3 pad = new Vector3(11.9f,7.6f,11.9f);
            BoundingBox box = new BoundingBox(p-pad,p+pad);
            // The eastern wing still has one bay of both its floors. Avoid
            // drawing duplicate faces in that same plane.
            int[] ground = retainWindow
                ? new int[]{3394,4,3400,4,4845,4,5254,4}
                : new int[]{3394,4,3400,4,4845,4,5254,4,5482,4};
            int[] upper = retainWindow
                ? new int[]{3392,2,3398,2,4849,2,5235,2,3050,42,3982,42}
                : new int[]{3392,2,3398,2,4849,2,5235,2,5480,2,3050,42,3982,42};
            pieces.Add(new Surface(house,ground,source * Matrix.CreateScale(1,1,-1) * place,box,true));
            pieces.Add(new Surface(house,upper,source * Matrix.CreateScale(1,1.08f,-1) *
                Matrix.CreateTranslation(0,-.24f,0) * place,box,true));
            pieces.Add(new Surface(house,new int[]{3418,2,3490,2,5052,2,5272,2,5488,2},
                source * Matrix.CreateScale(1,1,-2.3f) * Matrix.CreateTranslation(0,-.010f,5.45f) * place,box,true));
            pieces.Add(new Surface(house,new int[]{3416,6,3488,6,5050,4,5486,6,3522,16,3546,8,5288,13},
                source * Matrix.CreateScale(1,1,-1) * place,box,true));

            // End of the cross wing, including its stepped sill, two windows
            // and triangular gable. No door mesh or interaction is duplicated.
            float setback = retainWindow ? 1.235f : 0;
            Matrix end = source * Matrix.CreateScale(1,1,-1);
            pieces.Add(new Surface(house,new int[]{5979,8,5838,6,5872,6},end *
                Matrix.CreateTranslation(0,0,setback) * place,box,true));
            pieces.Add(new Surface(house,new int[]{5237,17,5260,1,5612,42,5862,10,5928,10,5940,20,5747,12},
                end * Matrix.CreateTranslation(0,-.068f,setback) * place,box,true));
        }

        private static void MarketEnds(GameScene scene, System.Collections.Generic.List<Surface> pieces)
        {
            BiTreeRootNode house = (BiTreeRootNode)scene.Model.Trees[29];
            MarketRow(pieces,house,Matrix.CreateScale(-1,1,1) *
                Matrix.CreateTranslation(172.32597f,1.67050f,-90.93875f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(10.5921f)),false);
            MarketRow(pieces,house,Matrix.CreateTranslation(228.14038f,1.67850f,28.77849f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(43.0694f)),true);
            MarketRow(pieces,house,Matrix.CreateScale(-1,1,1) *
                Matrix.CreateTranslation(244.314f,1.72259f,-85.311f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(16.3114f)),false);

            // The shorter gable by the exit belongs to a separate building.
            BiTreeRootNode end = (BiTreeRootNode)scene.Model.Trees[31];
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(-15f));
            Matrix reflect = axis * Matrix.CreateTranslation(0,0,93.98245f) *
                Matrix.CreateScale(1,1,-1) * Matrix.CreateTranslation(0,0,-93.98245f) * Matrix.Transpose(axis);
            BoundingBox bounds = new BoundingBox(new Vector3(187,-1.8f,-158),new Vector3(199,12.3f,-152));
            pieces.Add(new Surface(end,new int[]{3395,8},
                reflect * Matrix.CreateScale(1,1.030f,1) * Matrix.CreateTranslation(0,.046f,0),bounds,true));
            pieces.Add(new Surface(end,new int[]{3403,18,4217,12},reflect,bounds,true));
        }

"""
assert 'MarketEnds(' not in src
needle='        private static Surface[] SquareShell(GameScene scene)\n'
assert src.count(needle)==1
changes=src.replace(needle,method+needle)
needle='            BiTreeRootNode house = (BiTreeRootNode)scene.Model.Trees[27];\n'
assert changes.count(needle)==1
changes=changes.replace(needle,'            MarketEnds(scene,pieces);\n'+needle)
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'Stalls.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'StallsMethods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))
(here/'CastleDungeonStalls.cs').write_bytes(changes.encode('utf-8'))

