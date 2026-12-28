"""Produce a dry, source-only patch. Never write into the game's src or Content."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'MountainVault' not in src
changes=src
def sub(old,new):
 global changes
 assert changes.count(old)==1,old
 changes=changes.replace(old,new)
method="""        // md_s5s. Follow the axis of trigger_goback from the fridge to
        // the passage. The low bank of rock ends well below the high wall.
        // Fold the high wall's cliff03 / stone01 strip over the two banks.
        // Both wings extend through the ridge so their open edges stay buried.
        private static Surface[] MountainVault(GameScene scene)
        {
            BiTreeRootNode cliff = (BiTreeRootNode)scene.Model.Trees[1];
            int[] rock = {92,77,211,62};
            Matrix axis = Matrix.CreateRotationY(.5378122f);
            Matrix into = Matrix.CreateTranslation(-2.2545f,0,23.4698f) * axis;
            Matrix back = Matrix.Transpose(axis) * Matrix.CreateTranslation(2.2545f,0,-23.4698f);
            // Remove the long diagonal drift of the donor, keeping its relief.
            Matrix align = Matrix.Identity;
            align.M13 = -.145f;
            align.M43 = 3.33f;
            Matrix stone = into * align;
            Matrix span = stone * Matrix.CreateScale(2.35f,1,1) * Matrix.CreateTranslation(33.5f,0,0);
            return new Surface[]{
                new Surface(cliff,rock,span * new Matrix(
                    1,0,0,0, 0,.22f,1.56f,0, 0,-1.10f,0,0, 0,8.85f,-16.5f,1) * back,
                    new BoundingBox(new Vector3(-48,7,-59),new Vector3(22,15,-6))).WithoutVertexTint(),
                new Surface(cliff,rock,span * new Matrix(
                    1,0,-.12f,0, 0,-.55f,1.29f,0, 0,-1.04f,-.32f,0, 0,16.95f,-4.1f,1) * back,
                    new BoundingBox(new Vector3(-55,7,-44),new Vector3(17,17,-1))).WithoutVertexTint(),
                // Follow the receding low ledge until it meets the vault.
                new Surface(cliff,rock,span * new Matrix(
                    1,0,-.323f,0, 0,.88f,-.227f,0, 0,0,-.78f,0, 0,1.7f,9.40f,1) * back,
                    new BoundingBox(new Vector3(-56,2,-30),new Vector3(15,17,-12))).WithoutVertexTint(),
                // The native tunnel stops just beyond the shafts of light.
                // Turn the rock there, past both trigger_goback and exit.
                new Surface(cliff,rock,stone * new Matrix(
                    -.094f,0,1.17f,0, 0,1.15f,0,0, -.68f,0,0,0, 5.96f,-2.85f,24.57f,1) * back,
                    new BoundingBox(new Vector3(-1,-2,-35),new Vector3(21,17,-5))).WithoutVertexTint()
            };
        }

"""
asset='Content/Levels/MountainDale/md_s5S.xnb'
digest=hashlib.sha256((here.parents[2]/asset).read_bytes()).hexdigest().upper()
assert digest=='2B8877C3AEA0A2C1D1583D455F66B28698FE016E3F868C5DDFCCC4F4F2F190CD'
sub('Draw only the masonry and tile ranges','Draw only selected environment ranges')
sub('the three original castle models','the original models')
needle='        private static readonly int[] Wall = '
sub(needle,'        private const string Hideout = "'+asset+'";\n        private const string HideoutDigest = "'+digest+'";\n'+needle)
sub('String.Equals(scene.Name, "wc_s1", StringComparison.OrdinalIgnoreCase));',
    'String.Equals(scene.Name, "wc_s1", StringComparison.OrdinalIgnoreCase) ||\n                 String.Equals(scene.Name, "md_s5s", StringComparison.OrdinalIgnoreCase));')
sub('string source = classroom ? Classroom : hall ? Hall : Source;',
    'bool cave = String.Equals(scene.Name, "md_s5s", StringComparison.OrdinalIgnoreCase);\n            string source = cave ? Hideout : classroom ? Classroom : hall ? Hall : Source;')
sub('(classroom ? ClassroomDigest : hall ? HallDigest : Digest)','(cave ? HideoutDigest : classroom ? ClassroomDigest : hall ? HallDigest : Digest)')
sub('Unexpected tutorial model path','Unexpected scene model path')
sub('Unexpected tutorial model version','Unexpected scene model version')
sub('new CastleDungeon(scene, classroom, hall);','new CastleDungeon(scene, classroom, hall, cave);')
needle='        private CastleDungeon(GameScene scene, bool classroom, bool hall)\n        {\n'
sub(needle,method+needle.replace('bool hall)','bool hall, bool cave)')+'            if (cave)\n            {\n                surfaces = MountainVault(scene);\n                return;\n            }\n')
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'Cave.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'Methods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))

