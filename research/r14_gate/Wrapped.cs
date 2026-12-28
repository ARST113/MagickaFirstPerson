using System; using Magicka.Levels; using Microsoft.Xna.Framework; using PolygonHead; using PolygonHead.Models; namespace MagickaFirstPerson { internal sealed partial class CastleDungeon {
        // bf_s3. The original rear face and soffit sample black texels, and
        // both tapering skirts end before the corner. Line the same passage
        // with two intact panels of the fort's own superstructure (node 17).
        private sealed class StrongholdPassage
        {
            private readonly GameScene scene;
            private readonly System.Collections.Generic.List<Surface> pieces =
                new System.Collections.Generic.List<Surface>();
            private readonly BoundingBox bounds = new BoundingBox(
                new Vector3(18f,.35f,-171f),new Vector3(30f,14.4f,-151f));
            internal StrongholdPassage(GameScene scene) { this.scene = scene; }

            private void Panel(Vector3 corner, Vector3 u, Vector3 v, bool inset)
            {
                Vector3 origin = inset ? new Vector3(21.611385f,19.054539f,-150.839081f)
                                       : new Vector3(28.774650f,19.054539f,-151.526978f);
                Matrix fit = Matrix.Identity;
                fit.Right = u / (inset ? 3.598110f : 2.160330f);
                fit.Up = v / 7.206529f;
                fit.Backward = Vector3.Normalize(Vector3.Cross(u,v));
                fit.Translation = corner;
                Matrix placement = Matrix.CreateTranslation(-origin) *
                    Matrix.CreateRotationY(-.095739f) * fit;
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[17],
                    inset ? new int[]{4942,1,6872,1} : new int[]{6870,2},
                    placement,bounds,true));
            }

            internal Surface[] Build()
            {
                // The lifting portcullis sweeps Z=-150.939..-149.034.
                // Match the narrow end of the splayed jambs behind it.
                Vector3 left = new Vector3(21.735f,.49f,-151.24f);
                Vector3 right = new Vector3(28.418f,.49f,-151.24f);
                Vector3 farLeft = new Vector3(19.928f,.49f,-167.28f);
                Vector3 farRight = new Vector3(27.217f,.49f,-167.78f);
                Vector3 rise = Vector3.Up * 13.79f;
                for (int i=0; i<4; ++i)
                {
                    Vector3 a = (farLeft-left)*.25f, b = (right-farRight)*.25f;
                    Panel(left+a*i,a,rise,false);
                    Panel(farRight+b*i,b,rise,false);
                }
                // Span the ceiling right up to the walls, with the original
                // front arch still visible between the lift and the lining.
                for (int i=0; i<3; ++i)
                    Panel(new Vector3(19.79f+2.52f*i,14.182f,-167.84f),
                        new Vector3(2.52f,0,0),new Vector3(1.38f,0,16.60f),false);

                // Stay at the native rear plane, behind the two active NPC
                // spawns. Two bays and a horizontal seam across the panels.
                Vector3 back = new Vector3(19.86f,.49f,-167.181f);
                Vector3 across = new Vector3(7.46f,0,-.5015f);
                for (int i=0; i<2; ++i)
                    for (int j=0; j<2; ++j)
                        Panel(back+across*(i*.5f)+rise*(j*.5f),across*.5f,rise*.5f,true);
                Panel(back+new Vector3(0,7.19f,.011f),Vector3.Down*.57f,across,false);
                Panel(back+across*.47f+new Vector3(0,0,.022f),across*.06f,rise,false);

                // Continue the approach's two-material dirt strip instead of
                // the nearly black floor. Keep the native vertex blend.
                Matrix road = Matrix.Identity;
                road.Right = new Vector3(1.45f,0,.445f);
                road.Backward = new Vector3(.26f,0,2.85f);
                road.Translation = new Vector3(25.05f,.012f,-151.95f);
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[1],
                    new int[]{156,4,172,4},Matrix.CreateTranslation(-25f,0,146.5f)*road,bounds,true));
                return pieces.ToArray();
            }
        }



}}
