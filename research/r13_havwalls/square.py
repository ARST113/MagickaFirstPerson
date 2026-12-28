"""Write a patch and an isolated helper for offline XNA transform checks."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'SquareShell(' not in src
changes=src
def sub(old,new):
 global changes
 assert changes.count(old)==1,old
 changes=changes.replace(old,new)
method="""        // Four houses on the riverfront share the same missing rear elevation.
        // The opposite facade of the first one has intact windows and braces.
        private static void SquareHouse(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode house, float yaw, float x, float y, float z)
        {
            Matrix local = Matrix.CreateRotationY(MathHelper.ToRadians(-30f));
            Matrix place = Matrix.CreateTranslation(x,y,z) * Matrix.CreateRotationY(MathHelper.ToRadians(yaw));
            Vector3 p = Vector3.Transform(new Vector3(111.894f,3.06f,-72.30f),place);
            Vector3 half = new Vector3(6.43f,4.65f,3.85f);
            BoundingBox box = new BoundingBox(p-half,p+half);
            // The rear corner posts, roof, gables and upper cornice are
            // already present. Reflect only the missing bays between them.
            int[] face = {1891,48,2177,105,2307,51,2424,15,2623,21,2655,9,2682,3};
            pieces.Add(new Surface(house,face,local * Matrix.CreateScale(1,1,-1) *
                Matrix.CreateTranslation(0,0,-137.361f) * place,box,true));
            // The upper storey projects 64 cm over the ground floor. Return
            // the underside of its own beam to the lower wall at eye level.
            int[] underside = {2311,1,2315,2,2333,2,2659,1};
            pieces.Add(new Surface(house,underside,local * Matrix.CreateTranslation(0,-.013f,64.5587f) *
                Matrix.CreateScale(1,1,-2) * Matrix.CreateTranslation(0,0,-72.635f) * place,box,true));
        }

        private static Surface[] SquareShell(GameScene scene)
        {
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            BiTreeRootNode house = (BiTreeRootNode)scene.Model.Trees[27];
            SquareHouse(pieces,house,30f,0,0,0);
            SquareHouse(pieces,house,15f,6.60977f,0,-32.76328f);
            SquareHouse(pieces,house,15f,85.02153f,0,-8.07952f);
            SquareHouse(pieces,house,-.6773f,27.62982f,-.24825f,-70.29708f);
            return pieces.ToArray();
        }

"""
asset='Content/Levels/Havindr/havindr_s3.xnb'
digest=hashlib.sha256((here.parents[2]/asset).read_bytes()).hexdigest().upper()
assert digest=='5277FA4FECBC93E746D612EC48D3A59F1C691D224E5F48A5EC168007529C3309'
needle='        private static readonly int[] Wall = '
sub(needle,'        private const string Square = "'+asset+'";\n        private const string SquareDigest = "'+digest+'";\n'+needle)
sub('String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase));',
    'String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase) ||\n                 String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase));')
sub('string source = palace ? Palace :',
    'bool square = String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase);\n            string source = square ? Square : palace ? Palace :')
sub('(palace ? PalaceDigest :','(square ? SquareDigest : palace ? PalaceDigest :')
sub('new CastleDungeon(scene, classroom, hall, cave, inn, house, palace);','new CastleDungeon(scene, classroom, hall, cave, inn, house, palace, square);')
needle='        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave, bool inn, bool house, bool palace)\n        {\n'
sub(needle,method+needle.replace('bool palace)','bool palace, bool square)')+'            if (square)\n            {\n                surfaces = SquareShell(scene);\n                return;\n            }\n')
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'Square.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'SquareMethods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))
(here/'CastleDungeonSquare.cs').write_bytes(changes.encode('utf-8'))

