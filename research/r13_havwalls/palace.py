"""Write a patch and an isolated helper for offline XNA transform checks."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'PalaceShell(' not in src
changes=src
def sub(old,new):
 global changes
 assert changes.count(old)==1,old
 changes=changes.replace(old,new)
method="""        // Havindr's throne room has a surviving gable at local Z=-64.59.
        // Match its pitch, the shoulders of the floor and the four capitals.
        private sealed class PalacePanels
        {
            private readonly GameScene scene;
            private readonly Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(-20f));
            private readonly Matrix back;
            private readonly System.Collections.Generic.List<Surface> pieces =
                new System.Collections.Generic.List<Surface>();

            internal PalacePanels(GameScene scene)
            {
                this.scene = scene;
                back = Matrix.Transpose(axis);
            }

            private void Add(int node, int start, int count, Matrix transform, Vector3 center, Vector3 half)
            {
                Vector3 p = Vector3.Transform(center,back);
                Vector3 extent = new Vector3(half.X+.35f*half.Z,half.Y,half.Z+.35f*half.X);
                extent += new Vector3(.055f);
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[node],new int[]{start,count},
                    axis * transform * back,new BoundingBox(p-extent,p+extent),true));
            }

            // Two complete native woodboards02 triangles beside the window.
            // Reversed UV directions meet at matching edges on the roof.
            private void Boards(Vector3 origin, Vector3 length, Vector3 rise, bool flip, bool invert)
            {
                Vector3 along = flip ? -length : length;
                Vector3 up = invert ? -rise : rise;
                Matrix fit = Matrix.Identity;
                fit.Right = Vector3.Normalize(Vector3.Cross(rise,length));
                fit.Up = up / 5.70514f;
                fit.Backward = along / 5.53389f;
                fit.Translation = origin + (flip ? length : Vector3.Zero) + (invert ? rise : Vector3.Zero);
                Vector3 half = Vector3.Max(Vector3.Max(length+rise,-length-rise),
                    Vector3.Max(length-rise,rise-length))*.5f;
                Add(0,11,2,Matrix.CreateTranslation(-21.39636f,1.14008f,61.33154f)*fit,
                    origin+(length+rise)*.5f,half);
            }

            private void Side(float x, float z, float toX, float toZ, float low, float high)
            {
                Vector3 along = new Vector3(toX-x,0,toZ-z);
                Vector3 start = new Vector3(x,low,z);
                Boards(start,along,new Vector3(0,high-low,0),false,false);
                // Continue both carved rails from the last surviving side,
                // above the authored low balustrade and clear of all pillars.
                Matrix fit = Matrix.Identity;
                fit.Right = Vector3.Normalize(Vector3.Cross(Vector3.Up,along));
                fit.Translation = new Vector3(x,0,z);
                Vector3 center = fit.Translation + along*.5f;
                Vector3 half = Vector3.Max(along,-along)*.5f + new Vector3(.50f,.40f,.50f);
                fit.Backward = along/8.87142f;
                Add(14,24,6,Matrix.CreateTranslation(-21.36f,0,52.09529f)*fit,
                    center+new Vector3(0,11.44f,0),half);
                fit.Backward = along/7.99124f;
                Add(15,0,6,Matrix.CreateTranslation(-21.39f,0,51.21511f)*fit,
                    center+new Vector3(0,5.49f,0),half);
            }

            private void Slope(float x, float y, float toX, float toY)
            {
                Vector3 across = new Vector3((toX-x)*.5f,(toY-y)*.5f,0);
                Vector3 length = new Vector3(0,0,-14.77f);
                for (int i=0; i<4; i++)
                {
                    Vector3 start = new Vector3(x,y,-5.56f) + length*i;
                    Boards(start,length,across,(i&1)!=0,false);
                    Boards(start+across,length,across,(i&1)!=0,true);
                }
            }

            internal Surface[] Build()
            {
                Slope(-20.74f,12.10f,-.062f,20.32f);
                Slope(-.062f,20.32f,21.42f,12.10f);
                // The west cutaway ends below its own cornice. The opposite
                // wall and the scripted east window are left exactly intact.
                Boards(new Vector3(-20.707f,10.94f,-43.22f),new Vector3(0,0,-21.39f),
                    new Vector3(0,1.23f,0),false,false);
                Side(-10.31f,-35.81f,-20.71f,-43.24f,.37f,16.46f);
                Side(21.395f,-43.25f,10.985f,-35.81f,.37f,16.46f);
                Side(-10.31f,-20.73f,-10.31f,-35.81f,.37f,16.46f);
                Side(-10.31f,-5.65f,-10.31f,-20.73f,.37f,16.46f);
                Side(10.985f,-35.81f,10.985f,-20.73f,.37f,16.46f);
                Side(10.985f,-20.73f,10.985f,-5.65f,.37f,16.46f);
                Side(10.985f,-5.65f,.335f,-5.65f,-1.2f,20.40f);
                Side(.335f,-5.65f,-10.31f,-5.65f,-1.2f,20.40f);

                // Replace only the black cutouts at the very back of each
                // guard passage. The nearest spawn is still 1.1 m in front.
                Boards(new Vector3(-16.95f,-1.17f,-73.34f),new Vector3(4.55f,0,0),
                    new Vector3(0,5.24f,0),false,false);
                Boards(new Vector3(13.06f,-1.17f,-73.64f),new Vector3(4.39f,0,0),
                    new Vector3(0,5.30f,0),false,false);
                // The west soffit's four authored triangles have entirely
                // black vertex tints. Use their exact UVs and inward normals.
                Vector3 p = Vector3.Transform(new Vector3(-14.67f,3.5f,-68.99f),back);
                Vector3 half = new Vector3(3.9f,.6f,5.1f);
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[1],new int[]{114,2,118,2},
                    axis * Matrix.CreateTranslation(0,-.007f,.045f) * back,
                    new BoundingBox(p-half,p+half),true).WithoutVertexTint());
                return pieces.ToArray();
            }
        }

        private static Surface[] PalaceShell(GameScene scene)
        {
            return new PalacePanels(scene).Build();
        }

"""
asset='Content/Levels/Havindr/havindr_s7BF.xnb'
digest=hashlib.sha256((here.parents[2]/asset).read_bytes()).hexdigest().upper()
assert digest=='645DABF16D01431A5DF5A44382029809574F622BAFE732F1B6D04FCA5609F20F'
needle='        private static readonly int[] Wall = '
sub(needle,'        private const string Palace = "'+asset+'";\n        private const string PalaceDigest = "'+digest+'";\n'+needle)
sub('String.Equals(scene.Name, "havindr_s5", StringComparison.OrdinalIgnoreCase));',
    'String.Equals(scene.Name, "havindr_s5", StringComparison.OrdinalIgnoreCase) ||\n                 String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase));')
sub('string source = house ? House :',
    'bool palace = String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase);\n            string source = palace ? Palace : house ? House :')
sub('(house ? HouseDigest :','(palace ? PalaceDigest : house ? HouseDigest :')
sub('new CastleDungeon(scene, classroom, hall, cave, inn, house);','new CastleDungeon(scene, classroom, hall, cave, inn, house, palace);')
needle='        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave, bool inn, bool house)\n        {\n'
sub(needle,method+needle.replace('bool house)','bool house, bool palace)')+'            if (palace)\n            {\n                surfaces = PalaceShell(scene);\n                return;\n            }\n')
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'Palace.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'PalaceMethods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))
(here/'CastleDungeonPalace.cs').write_bytes(changes.encode('utf-8'))

