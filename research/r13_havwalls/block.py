"""Write a patch and an isolated helper for offline XNA transform checks."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'BlockShell(' not in src
changes=src
def sub(old,new):
 global changes
 assert changes.count(old)==1,old
 changes=changes.replace(old,new)
method="""        // The burning street is viewed from the cutaway side. Use the
        // standing bays of node 15 and the intact casement of node 11.
        // Widths and setbacks are measured independently at each storey.
        private static void BlockHouse(GameScene scene, System.Collections.Generic.List<Surface> pieces,
            float yaw, float x, float z, float width, float bottom,
            float upperX, float upperZ, float upperWidth, float sill, float top, float brokenEdge)
        {
            BiTreeRootNode timber = (BiTreeRootNode)scene.Model.Trees[15];
            Matrix local = Matrix.CreateRotationY(MathHelper.ToRadians(-8.5442f));
            Matrix place = Matrix.CreateRotationY(MathHelper.ToRadians(yaw));
            Vector3 p = Vector3.Transform(new Vector3(x,(bottom+top)*.5f,z),place);
            Vector3 half = new Vector3(upperWidth*.5f+.93f,(top-bottom)*.5f+.25f,
                Math.Abs(place.M13)*upperWidth*.5f+1.70f);
            BoundingBox box = new BoundingBox(p-half,p+half);
            bool longHouse = width>16;
            float span = longHouse ? 20 : 12;
            int[] lower = longHouse
                ? new int[]{703,4,709,8,737,6,779,6,797,6,855,16,879,16,1051,4,1061,6,1087,4,1097,6,1109,16}
                : new int[]{709,4,779,6,1051,4,1061,6,1087,4,1097,6,1109,16};
            int[] upper = longHouse
                ? new int[]{701,2,707,2,717,2,731,6,773,6,791,6,871,8,895,8,1049,2,1055,6,1085,2,1091,6,1125,8}
                : new int[]{707,2,773,6,1049,2,1055,6,1085,2,1091,6,1125,8};
            int[] soffit = longHouse ? new int[]{733,2,775,2,793,2,1057,2,1093,2}
                : new int[]{775,2,1057,2,1093,2};
            Matrix baseWall = Matrix.CreateScale(width/span,(sill-bottom+.02f)/6f,-1) *
                Matrix.CreateTranslation(x,bottom,z) * place;
            Matrix highWall = Matrix.CreateScale(upperWidth/span,(top-sill)/3.65f,-1) *
                Matrix.CreateTranslation(upperX,sill,upperZ) * place;
            pieces.Add(new Surface(timber,lower,local * Matrix.CreateTranslation(-.817f,.690665f,-31.44f) *
                baseWall,box,true));
            // A corner of the angled house is torn down. Follow the
            // surviving diagonal by lowering just the outer top vertex.
            if (brokenEdge>0)
            {
                upper[1] = 1;
                float drop = brokenEdge*3.65f/(top-sill);
                Matrix tilt = Matrix.Identity;
                tilt.M12 = drop/4.01993f;
                tilt.M22 = 1-drop/3.64819f;
                pieces.Add(new Surface(timber,new int[]{708,1},local *
                    Matrix.CreateTranslation(5.22928f,-5.309335f,-32.0472f) * tilt *
                    Matrix.CreateTranslation(-5.99628f,0,0) * highWall,box,true));
            }
            pieces.Add(new Surface(timber,upper,local * Matrix.CreateTranslation(-.767f,-5.309335f,-32.0472f) *
                highWall,box,true));
            // Return the underside of the overhanging storey to the wall.
            pieces.Add(new Surface(timber,soffit,local * Matrix.CreateTranslation(-.810f,-5.309335f,-32.26268f) *
                Matrix.CreateScale(upperWidth/span,1,-(z-upperZ+.15f)/.3384f) *
                Matrix.CreateTranslation(upperX,sill-.009f,upperZ-.10f) * place,box,true));
            // The western brace is absent on the donor but the eastern one
            // has the right height. Do not copy any doors or interactive props.
            pieces.Add(new Surface(timber,new int[]{1109,16},local *
                Matrix.CreateTranslation(-4.817f,.690665f,-31.44f) * baseWall,box,true));
            pieces.Add(new Surface(timber,new int[]{1125,8},local *
                Matrix.CreateTranslation(-4.767f,-5.309335f,-32.0472f) * highWall,box,true));
            Matrix window = Matrix.CreateRotationY(MathHelper.ToRadians(-9.3046f)) *
                Matrix.CreateTranslation(-77.58f,-6.81f,-25.72f) * Matrix.CreateScale(1,1,-1);
            for (int i=-1; i<=1; i+=2)
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[11],new int[]{2134,42},
                    window * Matrix.CreateTranslation(upperX+i*upperWidth*4/span,
                    (top+sill)*.5f,upperZ+.01f) * place,box,true));
        }

        private static Surface[] BlockShell(GameScene scene)
        {
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            // Across the fires. No panels cross the burning ruins or alley
            // leading to the collectible on the opposite side of the street.
            BlockHouse(scene,pieces,5.8813f,-2.445f,8.55f,10.72f,-.95f,-2.72f,7.68f,11.46f,3.73f,7.15f,0);
            BlockHouse(scene,pieces,8.5442f,.827f,24.86f,20.06f,-.69f,.81f,24.23f,20.22f,5.31f,9.04f,0);
            BlockHouse(scene,pieces,-24.3973f,25.08f,2.22f,10.26f,-.04f,25.41f,1.40f,9.98f,4.49f,7.59f,.93f);
            BlockHouse(scene,pieces,10.1875f,30.52f,19.51f,10.72f,-.08f,30.62f,18.95f,11.80f,4.18f,7.16f,0);
            BlockHouse(scene,pieces,10.1781f,43.15f,19.49f,10.78f,-.08f,43.25f,18.94f,11.73f,4.18f,7.16f,0);
            // The original broken roofs and their own charred sides remain.
            BlockHouse(scene,pieces,9.3046f,73.50f,18.77f,12.05f,-.02f,73.54f,18.17f,12.28f,5.40f,8.78f,0);
            BlockHouse(scene,pieces,8.9596f,93.39f,17.25f,21.65f,-.18f,93.39f,16.64f,23.0f,4.49f,7.71f,0);
            return pieces.ToArray();
        }

"""
asset='Content/Levels/Havindr/havindr_s4.xnb'
digest=hashlib.sha256((here.parents[2]/asset).read_bytes()).hexdigest().upper()
assert digest=='D1FD4833DFCB410E101202A44B5BCCDC99D429AEA038670192D491D675506213'
needle='        private static readonly int[] Wall = '
sub(needle,'        private const string Block = "'+asset+'";\n        private const string BlockDigest = "'+digest+'";\n'+needle)
sub('String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase));',
    'String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase) ||\n                 String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase));')
sub('string source = square ? Square :',
    'bool block = String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase);\n            string source = block ? Block : square ? Square :')
sub('(square ? SquareDigest :','(block ? BlockDigest : square ? SquareDigest :')
sub('new CastleDungeon(scene, classroom, hall, cave, inn, house, palace, square);','new CastleDungeon(scene, classroom, hall, cave, inn, house, palace, square, block);')
needle='        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave, bool inn, bool house, bool palace, bool square)\n        {\n'
sub(needle,method+needle.replace('bool square)','bool square, bool block)')+'            if (block)\n            {\n                surfaces = BlockShell(scene);\n                return;\n            }\n')
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'Block.diff').write_bytes(diff.encode('utf-8'))
header="""using System;\nusing Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'BlockMethods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))
(here/'CastleDungeonBlock.cs').write_bytes(changes.encode('utf-8'))

