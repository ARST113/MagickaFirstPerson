"""Write a patch and an isolated helper for offline XNA transform checks."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'HouseShell(' not in src
changes=src
def sub(old,new):
 global changes
 assert changes.count(old)==1,old
 changes=changes.replace(old,new)
method="""        // The burning house has a raised central bay, two low wings and
        // narrow passages to the start/exit points. Work on its native axes.
        private sealed class HousePanels
        {
            private readonly BiTreeRootNode wood;
            private readonly Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(-9.5f));
            private readonly Matrix back;
            private readonly System.Collections.Generic.List<Surface> pieces =
                new System.Collections.Generic.List<Surface>();

            internal HousePanels(GameScene scene)
            {
                wood = (BiTreeRootNode)scene.Model.Trees[1];
                back = Matrix.Transpose(axis);
                // The stock floor stops 1.7 m short of the end of both paths.
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[0],new int[]{85,8},
                    axis * Matrix.CreateTranslation(.01f,-.015f,2.67f) * back,
                    new BoundingBox(new Vector3(-19,-.1f,10),new Vector3(26,.1f,22))));
            }

            private void Panel(Vector3 start, Vector3 along, Vector3 up)
            {
                // Intact woodboards02 from the right wall with its own UVs.
                Matrix fit = Matrix.Identity;
                fit.Right = Vector3.Normalize(Vector3.Cross(up,along));
                fit.Up = up / 8.74513f;
                fit.Backward = along / 12.41451f;
                fit.Translation = start;
                Vector3 p = Vector3.Transform(start+(along+up)*.5f,back);
                Vector3 a = Vector3.TransformNormal(along,back);
                Vector3 b = Vector3.TransformNormal(up,back);
                Vector3 half = Vector3.Max(Vector3.Max(a+b,-a-b),Vector3.Max(a-b,b-a))*.5f+new Vector3(.06f);
                pieces.Add(new Surface(wood,new int[]{16,4},
                    axis * Matrix.CreateTranslation(-29.55717f,0,9.96707f) * fit * back,
                    new BoundingBox(p-half,p+half)));
            }

            private void Wall(float x, float z, float toX, float toZ, float low, float high)
            {
                Panel(new Vector3(x,low,z),new Vector3(toX-x,0,toZ-z),new Vector3(0,high-low,0));
            }

            private void Roof(float x, float z, float toX, float toZ, float y)
            {
                Panel(new Vector3(x,y,z),new Vector3(toX-x,0,0),new Vector3(0,0,toZ-z));
            }

            private void Passage(float a, float b, float left, float right)
            {
                Wall(b,8.60f,a,8.60f,4.25f,8.74f);
                Wall(left,9.82f,a,8.60f,-.05f,4.28f);
                Wall(b,8.60f,right,9.82f,-.05f,4.28f);
                Wall(left,17.81f,left,9.82f,-.05f,4.28f);
                Wall(right,9.82f,right,17.81f,-.05f,4.28f);
                Wall(right,17.81f,left,17.81f,-.05f,4.28f);
                Roof(a,8.60f,b,17.82f,4.27f);
            }

            internal Surface[] Build()
            {
                Wall(-27.75f,8.63f,-27.75f,-9.99f,-.05f,8.74f);
                Wall(-21.03f,8.60f,-27.77f,8.60f,0,8.74f);
                Wall(-10.18f,8.60f,-16.90f,8.60f,0,8.74f);
                Passage(-21.03f,-16.90f,-20.31f,-17.61f);
                Wall(18.83f,8.60f,3.376f,8.60f,0,8.74f);
                Wall(29.59f,8.60f,22.95f,8.60f,0,8.74f);
                Passage(18.83f,22.95f,19.59f,22.21f);
                Roof(-27.76f,-9.98f,-10.18f,8.62f,8.71f);
                Roof(3.376f,-9.98f,16.47f,8.62f,8.71f);
                Roof(16.47f,-9.98f,29.58f,8.62f,8.71f);

                // Keep the taller beams clear of the lower ceilings.
                Wall(-10.18f,12.86f,-10.18f,8.59f,0,8.73f);
                Wall(3.376f,8.59f,3.376f,12.86f,0,8.73f);
                Wall(3.376f,12.85f,-10.18f,12.85f,0,12.22f);
                Wall(-10.18f,12.86f,-10.18f,-12.90f,8.70f,12.22f);
                Wall(3.376f,-12.90f,3.376f,12.86f,8.70f,12.22f);
                Wall(-10.19f,-12.875f,3.38f,-12.875f,8.70f,12.22f);
                Roof(-10.19f,-12.89f,3.38f,0,12.19f);
                Roof(-10.19f,0,3.38f,12.86f,12.19f);

                // Continue the far edge of the snow-covered street. Leave the
                // two animated gates and the three enemy starts unobstructed.
                Wall(-27.75f,-9.99f,-27.75f,-27.30f,-.5f,8.75f);
                Wall(29.55f,-27.30f,29.55f,-9.97f,-.5f,8.75f);
                Wall(-27.75f,-27.30f,-8.65f,-27.30f,-.5f,8.75f);
                Wall(-8.65f,-27.30f,10.45f,-27.30f,-.5f,8.75f);
                Wall(10.45f,-27.30f,29.55f,-27.30f,-.5f,8.75f);
                return pieces.ToArray();
            }
        }

        private static Surface[] HouseShell(GameScene scene)
        {
            return new HousePanels(scene).Build();
        }

"""
asset='Content/Levels/Havindr/havindr_s5.xnb'
digest=hashlib.sha256((here.parents[2]/asset).read_bytes()).hexdigest().upper()
assert digest=='A6748D782E8615F59EC341AE9C7E6472D5DA6A819D9D666A3FD1A823BA9DD9E3'
needle='        private static readonly int[] Wall = '
sub(needle,'        private const string House = "'+asset+'";\n        private const string HouseDigest = "'+digest+'";\n'+needle)
sub('String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase));',
    'String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase) ||\n                 String.Equals(scene.Name, "havindr_s5", StringComparison.OrdinalIgnoreCase));')
sub('string source = gate ? Gate : inn ? Inn :',
    'bool house = String.Equals(scene.Name, "havindr_s5", StringComparison.OrdinalIgnoreCase);\n            string source = house ? House : gate ? Gate : inn ? Inn :')
sub('(gate ? GateDigest : inn ? InnDigest :','(house ? HouseDigest : gate ? GateDigest : inn ? InnDigest :')
sub('new CastleDungeon(scene, classroom, hall, cave, inn);','new CastleDungeon(scene, classroom, hall, cave, inn, house);')
needle='        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave, bool inn)\n        {\n'
sub(needle,method+needle.replace('bool inn)','bool inn, bool house)')+'            if (house)\n            {\n                surfaces = HouseShell(scene);\n                return;\n            }\n')
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'House.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'HouseMethods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))
(here/'CastleDungeonHouse.cs').write_bytes(changes.encode('utf-8'))

