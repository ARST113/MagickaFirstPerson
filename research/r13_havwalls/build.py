"""Write a patch and an isolated helper for offline XNA transform checks."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'InnShell(' not in src
changes=src
def sub(old,new):
 global changes
 assert changes.count(old)==1,old
 changes=changes.replace(old,new)
method="""        // Havindr inn, authored on axes rotated by 15 degrees. Only the
        // undamaged wall between the beds is copied. Its normals face +X.
        private static void InnWall(System.Collections.Generic.List<Surface> result,
            BiTreeRootNode wall, BiTreeRootNode trim, Matrix axis, BoundingBox box,
            float x, float z, float endX, float endZ)
        {
            Vector3 delta = new Vector3(endX-x,0,endZ-z);
            float length = delta.Length();
            int halves = length > 9 ? 2 : 1;
            Matrix fit = Matrix.Identity;
            fit.Right = new Vector3(delta.Z,0,-delta.X)/length;
            Matrix back = Matrix.Transpose(axis);
            // Mirror the second half about the meeting edge to continue the UVs.
            for (int i=0; i<halves; i++)
            {
                fit.Backward = delta * ((i==0 ? 1f : -1f)/(7.205249f*halves));
                fit.Translation = i==0 ? new Vector3(x,0,z) : new Vector3(endX,0,endZ);
                result.Add(new Surface(wall,new int[]{72,24},
                    axis * Matrix.CreateTranslation(5.733336f,0,-9.189986f) * fit * back,box));
            }
            if (trim != null)
            {
                fit.Backward = delta/12.20f;
                fit.Translation = new Vector3(x,0,z);
                result.Add(new Surface(trim,new int[]{24,4,32,12},
                    axis * Matrix.CreateTranslation(5.733336f,0,-4.90f) * fit * back,box));
            }
        }

        private static Surface[] InnShell(GameScene scene)
        {
            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[6];
            BiTreeRootNode trim = (BiTreeRootNode)scene.Model.Trees[5];
            BiTreeRootNode boards = (BiTreeRootNode)scene.Model.Trees[10];
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(15f));
            Matrix back = Matrix.Transpose(axis);
            BoundingBox box = new BoundingBox(new Vector3(-19,-.1f,-4.6f),new Vector3(4.5f,5.5f,18.3f));
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            // Bedroom: leave the scripted catapult breach, loose boards and
            // the view down through the hole exactly as authored.
            InnWall(pieces,wall,trim,axis,box,5.235f,17.085f,5.235f,4.79f);
            InnWall(pieces,wall,trim,axis,box,-5.736f,17.069f,5.25f,17.069f);
            // Exit landing. Cover the blank exterior of node 13 only up to
            // the two jambs. The transition and its exit point are inside.
            InnWall(pieces,wall,null,axis,box,-14.904f,-.51f,-14.904f,15.674f);
            InnWall(pieces,wall,null,axis,box,-6.135f,-.49f,-14.92f,-.49f);
            InnWall(pieces,wall,null,axis,box,-14.92f,15.65f,-6.135f,15.65f);
            InnWall(pieces,wall,null,axis,box,-6.157f,6.439f,-6.157f,-.51f);
            InnWall(pieces,wall,null,axis,box,-6.157f,15.674f,-6.157f,9.189f);
            pieces.Add(new Surface(wall,new int[]{3,2},axis * Matrix.CreateScale(-1,1,1) *
                Matrix.CreateTranslation(-11.890336f,-.027f,0) * back,box));
            pieces.Add(new Surface(wall,new int[]{15,2},axis * Matrix.CreateScale(1.15f,1,-1) *
                Matrix.CreateTranslation(.89f,0,15.621f) * back,box));
            pieces.Add(new Surface(boards,new int[]{2,2,31,2,38,2},axis * Matrix.CreateScale(1.15f,-1,1) *
                Matrix.CreateTranslation(.89f,3.136f,0) * back,box));
            // The unbroken landing floor is one continuous board field.
            // Turn it over just below the blank cutaway cap at Y=5.37.
            int[] wood = {4,7,33,4,40,1};
            pieces.Add(new Surface(boards,wood,Matrix.CreateScale(1,-1,1) *
                Matrix.CreateTranslation(0,5.34f,0),box));
            pieces.Add(new Surface(boards,wood,axis * Matrix.CreateTranslation(14.918721f,0,.509184f) *
                Matrix.CreateScale(1.254f,-1,.761f) * Matrix.CreateTranslation(-5.742f,5.34f,4.787f) * back,box));
            return pieces.ToArray();
        }

"""
asset='Content/Levels/Havindr/havindr_s2.xnb'
digest=hashlib.sha256((here.parents[2]/asset).read_bytes()).hexdigest().upper()
assert digest=='F3405642FE6F9A0AC9CAFBA3F79750BC164D3C88D7E2C3FF27A68B79FB9F83FB'
needle='        private static readonly int[] Wall = '
sub(needle,'        private const string Inn = "'+asset+'";\n        private const string InnDigest = "'+digest+'";\n'+needle)
sub('String.Equals(scene.Name, "md_s5s", StringComparison.OrdinalIgnoreCase));',
    'String.Equals(scene.Name, "md_s5s", StringComparison.OrdinalIgnoreCase) ||\n                 String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase));')
sub('string source = cave ? Hideout : classroom ? Classroom : hall ? Hall : Source;',
    'bool inn = String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase);\n            string source = inn ? Inn : cave ? Hideout : classroom ? Classroom : hall ? Hall : Source;')
sub('(cave ? HideoutDigest : classroom ? ClassroomDigest : hall ? HallDigest : Digest)','(inn ? InnDigest : cave ? HideoutDigest : classroom ? ClassroomDigest : hall ? HallDigest : Digest)')
sub('new CastleDungeon(scene, classroom, hall, cave);','new CastleDungeon(scene, classroom, hall, cave, inn);')
needle='        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave)\n        {\n'
sub(needle,method+needle.replace('bool cave)','bool cave, bool inn)')+'            if (inn)\n            {\n                surfaces = InnShell(scene);\n                return;\n            }\n')
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'Inn.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'Methods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))
(here/'CastleDungeon.cs').write_bytes(changes.encode('utf-8'))

