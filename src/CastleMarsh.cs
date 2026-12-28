using System.Collections.Generic;
using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson
{
    internal sealed partial class CastleDungeon
    {
        // Measurements are in the local axes of each hash-checked hall.
        // Mirrored bays retain the trim and window holes in the original indices.
        private enum MarshPaint { Native, First, Second, NoTint }

        private sealed class MarshBand
        {
            private readonly GameScene scene;
            private readonly Matrix axis;
            private readonly Matrix world;
            private readonly BoundingBox bayBounds;
            private BiTreeRootNode donor;
            private Matrix source;
            private int[] pair;
            private MarshPaint paint;
            // Ruins only. Mirror UVs across tile joins without also
            // flipping the lighting normal on every other planar patch.
            internal int Facing;
            internal readonly List<Surface> Pieces = new List<Surface>();

            internal MarshBand(GameScene scene, float degrees, BoundingBox bounds)
            {
                this.scene = scene;
                axis = Matrix.CreateRotationY(MathHelper.ToRadians(degrees));
                world = Matrix.Transpose(axis);
                bayBounds = bounds;
            }

            internal void Mirror(int tree, int[] spans, bool flipX, float offset, float sink)
            {
                Mirror(tree,spans,flipX,offset,sink,false);
            }
            internal void Mirror(int tree, int[] spans, bool flipX, float offset, float sink, bool keepPaint)
            {
                Matrix place = Matrix.Identity;
                if (flipX)
                {
                    place.M11 = -1;
                    place.M41 = offset;
                }
                else
                {
                    place.M33 = -1;
                    place.M43 = offset;
                }
                place.M42 = -sink;
                BiTreeRootNode root = (BiTreeRootNode)scene.Model.Trees[tree];
                Surface part = new Surface(root,spans,axis * place * world,bayBounds);
                Pieces.Add(keepPaint ? part : part.WithoutVertexTint());
            }

            internal void UpperStairWall()
            {
                // In the stairwell the whole upper ring and the bevel under it fade to black.
                // Keep the curved wall and the window outline. Skip the lower jamb faces.
                BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[1];
                Matrix inset = Matrix.CreateScale(.99932f,1f,.99932f);
                inset.M41 = .1555f * (1f - inset.M11);
                inset.M43 = -22.3f * (1f - inset.M33);
                Pieces.Add(new Surface(wall,new int[]{312,2,323,87,413,86,500,6},
                    axis * inset * world,bayBounds).OpaqueLayer(true));
                Matrix reflect = Matrix.Identity;
                reflect.M11 = -1;
                reflect.M41 = .30918f;
                Pieces.Add(new Surface(wall,new int[]{401,2,489,2},
                    axis * reflect * world,bayBounds).OpaqueLayer(true));
            }

            private static Matrix Frame(Vector3 p, Vector3 u, Vector3 v)
            {
                Matrix m = Matrix.Identity;
                m.Right = u;
                m.Up = v;
                m.Backward = Vector3.Normalize(Vector3.Cross(u,v));
                m.Translation = p;
                return m;
            }

            internal void Source(int tree, int start, Vector3 corner, Vector3 u, Vector3 v)
            {
                Source(tree,start,MarshPaint.NoTint,corner,u,v);
            }
            internal void Source(int tree, int start, MarshPaint layer, Vector3 corner, Vector3 u, Vector3 v)
            {
                Facing = 0;
                paint = layer;
                donor = (BiTreeRootNode)scene.Model.Trees[tree];
                pair = new int[] {start,2};
                source = axis * Matrix.Invert(Frame(corner,u,v));
            }

            // Alternate the winding at the seams to match both texture layers.
            internal void Span(Vector3 corner, Vector3 along, Vector3 up, int nx, int ny)
            {
                Vector3 u = along / nx, v = up / ny;
                Vector3 normal = Facing == 0 ? Vector3.Zero : Vector3.Normalize(Vector3.Cross(u,v)) * Facing;
                Vector3 dx = Vector3.TransformNormal(u,world);
                Vector3 dy = Vector3.TransformNormal(v,world);
                Vector3 pad = (Vector3.Max(dx,-dx) + Vector3.Max(dy,-dy)) * .5f + new Vector3(.1f);
                for (int i=0; i<nx; i++)
                {
                    for (int j=0; j<ny; j++)
                    {
                        Vector3 p = corner + (i+i%2) * u + (j+j%2) * v;
                        Matrix fit = Frame(p,i%2 == 0 ? u : -u,j%2 == 0 ? v : -v);
                        if (Facing != 0) fit.Backward = normal;
                        Vector3 center = Vector3.Transform(corner + (i+.5f)*u + (j+.5f)*v,world);
                        Surface part = new Surface(donor,pair,source * fit * world,
                            new BoundingBox(center-pad,center+pad));
                        if (paint == MarshPaint.NoTint) part.WithoutVertexTint();
                        else if (paint != MarshPaint.Native) part.OpaqueLayer(paint == MarshPaint.Second);
                        Pieces.Add(part);
                    }
                }
            }

            internal void Wall(float x, float z, float endX, float endZ,
                float low, float high, int nx, int ny)
            {
                Span(new Vector3(x,low,z),new Vector3(endX-x,0,endZ-z),
                    new Vector3(0,high-low,0),nx,ny);
            }

            internal void Deck(float x, float z, float endX, float endZ, float height, int nx, int ny)
            {
                Span(new Vector3(x,height,z),new Vector3(endX-x,0,0),
                    new Vector3(0,0,endZ-z),nx,ny);
            }
        }

        private static Surface[] CryptRoom(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,46.9f,
                new BoundingBox(new Vector3(-8,-1,-8),new Vector3(20,11,21)));
            // The octagonal stonework and its upper bevel return opposite the two recesses.
            band.Mirror(2,new int[]{0,4,14,4,26,2,30,6,44,2,48,2},false,0.006f,0,true);
            band.Source(2,6,MarshPaint.Native,new Vector3(-5.4585f,0,-5.0012f),
                new Vector3(-0.0019f,0,3.3046f),new Vector3(0,6.5171f,0));
            band.Wall(-3.19f,7.15f,3.44f,7.15f,-0.47f,6.59f,2,1);
            band.Wall(8.81f,-5.08f,8.81f,-3.96f,-0.02f,6.58f,1,1);
            band.Wall(8.81f,3.77f,8.81f,5.08f,-0.02f,6.58f,1,1);
            band.Wall(8.785f,-5.06f,8.785f,5.06f,6.53f,7.58f,3,1);
            band.Span(new Vector3(8.81f,7.53f,-5.07f),new Vector3(0,0,10.14f),new Vector3(-0.98f,2.7f,0),3,1);
            // Only the north side of the staircase reaches its landing in the original.
            band.Wall(8.78f,-4.065f,23.72f,-3.87f,6.5f,10.22f,4,1);
            band.Wall(22.75f,-3.9f,23.72f,-3.81f,5.6f,6.54f,1,1);
            band.Wall(8.75f,3.83f,23.72f,3.96f,-0.05f,10.22f,4,2);
            band.Wall(23.68f,-3.93f,23.68f,4.02f,5.6f,10.22f,2,1);
            band.Deck(22.7f,-3.95f,23.75f,4.06f,5.76f,1,1);
            band.Deck(-4.61f,-6.27f,8.86f,6.27f,10.16f,4,2);
            band.Deck(8.82f,-4.12f,23.74f,4.12f,10.145f,4,1);
            return band.Pieces.ToArray();
        }

        private static Surface[] MonasteryRoom(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,20,
                new BoundingBox(new Vector3(-12,0,-46),new Vector3(45,14,15)));
            // Leave the two breakable windows, their ghoul spawns and the damaged west parapet open.
            band.Source(3,91,MarshPaint.First,new Vector3(-12.1125f,9.7787f,-43.812146f),
                new Vector3(7.8957f,0,0),new Vector3(0,3.58503f,.000256f));
            band.Wall(11.62f,-15.86f,11.62f,-1.7f,0.16f,13.4f,2,3);
            band.Wall(11.57f,-15.78f,17.35f,-19.85f,0.16f,13.4f,1,3);
            band.Wall(17.32f,-19.81f,17.32f,-20.72f,0.16f,13.4f,1,3);
            band.Wall(17.26f,-20.7f,35.65f,-20.7f,0.16f,13.4f,2,3);
            band.Wall(27.75f,-28.73f,35.65f,-28.73f,0.16f,13.4f,1,3);
            band.Wall(35.62f,-28.78f,35.62f,-20.64f,0.16f,13.4f,1,3);
            // Enclose the arrival side beyond the two southern necromancer spawns.
            band.Wall(-12.19f,-1.80f,-5.72f,-1.80f,0.17f,13.4f,1,3);
            band.Wall(5.47f,-1.80f,11.67f,-1.80f,0.17f,13.4f,1,3);
            band.Wall(-5.75f,-1.83f,-5.75f,13.76f,0.17f,13.4f,2,3);
            band.Wall(5.51f,-1.83f,5.51f,13.76f,0.17f,13.4f,2,3);
            band.Wall(-5.8f,13.72f,5.55f,13.72f,0.17f,13.4f,2,3);
            // The original black transition plane is still at Y=0.265 at both
            // portals. Place the planks 7 mm above it, below the carpet.
            band.Source(1,45,MarshPaint.Native,new Vector3(-3.776f,0.265f,-1.9956f),
                new Vector3(7.55f,0,0),new Vector3(-0.011f,0,4.6213f));
            band.Deck(-5.8f,4.50f,5.56f,13.8f,0.272f,2,2);
            band.Deck(27.77f,-28.78f,35.7f,-20.64f,0.272f,1,2);
            // Return the same wood at the height of the existing cornice.
            band.Deck(-12.22f,-43.92f,11.68f,-1.71f,13.32f,3,7);
            band.Deck(-17.54f,-34.68f,-12.16f,-15.54f,13.31f,1,3);
            band.Deck(11.63f,-34.7f,17.39f,-15.57f,13.31f,1,3);
            band.Deck(17.35f,-31.54f,35.7f,-19.72f,13.3f,2,2);
            band.Deck(-5.84f,-1.76f,5.6f,13.78f,13.3f,2,3);
            return band.Pieces.ToArray();
        }

        private Surface[] CastlePassage(GameScene scene)
        {
            // The one moving leaf swings past the original arch at Z=-91.438.
            // Start the wider inner vault just inside the rim. Its profile
            // clears the top of the leaf and follows the original marble ramp.
            BoundingBox bounds = new BoundingBox(new Vector3(20,-1,-103),new Vector3(27,10,-91));
            MarshBand hall = new MarshBand(scene,0,bounds);
            BiTreeRootNode posts = (BiTreeRootNode)scene.Model.Trees[71];
            BiTreeRootNode arch = (BiTreeRootNode)scene.Model.Trees[79];
            int[] sides = {16,8,30,2,38,2}, crown = {16,12};
            float light = .92f;
            for (int i=0; i<6; ++i)
            {
                // Reflected pairs keep both ends of the stone UVs continuous.
                bool flip = (i&1)==0;
                Matrix fit = Matrix.CreateScale(1.14f,1.08f,(flip ? -1.8f : 1.8f)/1.35197f);
                fit.M41 = 23.77f * (1f-fit.M11);
                fit.M42 = 2.4f * (1f-fit.M22);
                fit.M43 = -91.42f - 1.8f*i + fit.M33*(flip ? 91.43835f : 90.08638f);
                hall.Pieces.Add(new Surface(posts,sides,fit,bounds).OpaqueLayer(false).ArchLight(null,light));
                hall.Pieces.Add(new Surface(arch,crown,fit,bounds).OpaqueLayer(true).ArchLight(null,light));
                light *= .89f;
            }
            // The tower has a flat masonry panel. Mirror it across the far
            // landing, 8.66 m beyond trigger_hard and ahead of the floor edge.
            hall.Source(42,6,MarshPaint.First,new Vector3(34.49063f,10.57367f,-93.91451f),
                new Vector3(2.75883f,-.25292f,0),new Vector3(.70234f,7.66113f,0));
            int first = hall.Pieces.Count;
            hall.Wall(21.22f,-102.19f,26.06f,-102.19f,2f,9.12f,2,1);
            for (int i=first; i<hall.Pieces.Count; ++i) hall.Pieces[i].ArchLight(null,light);
            Surface[] result = hall.Pieces.ToArray();

            // Use the existing per-channel tint adapter. Unsupported readback
            // keeps the original floor and still draws the passage.
            TunnelPart floor = new TunnelPart();
            try
            {
                if (floor.PrepareTint(scene,114,15))
                {
                    alcoveOwner = scene;
                    mineTint = new TunnelPart[]{floor};
                }
            }
            catch (System.InvalidOperationException) { }
            catch (System.NotSupportedException) { }
            finally { if (mineTint == null) floor.Release(); }
            return result;
        }

        private static Surface[] CastleStairs(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,45,
                new BoundingBox(new Vector3(-8,-1,-35),new Vector3(35,22,8)));
            band.UpperStairWall();
            // Continue the original curved stair landing along the right side.
            band.Mirror(1,new int[]{266,2},true,0.30918f,0,true);
            band.Mirror(4,new int[]{152,2},true,0.30918f,0,true);
            // Pairs of arches in the entry. Exclude the marble floor and all props.
            band.Mirror(0,new int[]{0,2,4,2,8,18,29,2,33,16},true,0.49f,0,true);
            band.Mirror(3,new int[]{0,80},true,0.49f,0,true);
            band.Mirror(6,new int[]{0,100},true,0.49f,0);
            band.Mirror(9,new int[]{128,128},true,0.49f,0,true);
            band.Source(1,401,MarshPaint.Second,new Vector3(-15.3006f,11.2262f,-22.3117f),
                new Vector3(0,0,14.1248f),new Vector3(0,10.2976f,0));
            band.Wall(-15.34f,-8.20f,-3.4f,-8.20f,0.12f,21.58f,1,2);
            band.Wall(3.88f,-8.20f,15.65f,-8.20f,0.12f,21.58f,1,2);
            band.Wall(-3.5f,-8.20f,4,-8.20f,6.14f,21.59f,1,2);
            band.Wall(-3.59f,-8.2f,-3.59f,3.1f,6.14f,7.2f,1,1);
            band.Wall(4.08f,-8.2f,4.08f,3.1f,6.14f,7.2f,1,1);
            band.Wall(-3.58f,2.38f,-3.58f,5.8f,0.12f,7.22f,1,1);
            band.Wall(4.08f,2.38f,4.08f,5.8f,0.12f,7.22f,1,1);
            band.Wall(-3.67f,5.74f,4.16f,5.74f,0.12f,7.22f,1,1);
            // Matching marble above both stair branches, clear of the shared exit.
            band.Source(0,51,MarshPaint.Native,new Vector3(-3.41263f,0.159667f,-22.2741f),
                new Vector3(7.31566f,0,0),new Vector3(0,0.006324f,14.10194f));
            band.Deck(-3.71f,2.32f,4.18f,5.82f,0.15f,1,1);
            band.Deck(-4.47f,-8.23f,4.95f,5.82f,7.16f,1,1);
            band.Deck(-15.4f,-33.32f,15.71f,-8.1f,21.49f,4,2);
            return band.Pieces.ToArray();
        }

        private static Surface[] VladHall(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,45,
                new BoundingBox(new Vector3(-15,-3,-33),new Vector3(34,11,16)));
            // Reflect the structural bays and jambs, without Simon, the throne or its occupant.
            // The eastern floor is 3 cm lower. Sink the bases slightly and omit its eight existing sill faces.
            band.Mirror(1,new int[]{0,156,160,220},true,0.489f,0.042f);
            band.Mirror(2,new int[]{0,3766},true,0.489f,0.042f,true);
            band.Mirror(4,new int[]{6,2,11,36,51,2,57,38,99,36,136,2,142,43,186,30,217,30,248,28,301,30},true,0.489f,0.042f);
            band.Source(4,152,MarshPaint.Second,new Vector3(-3.5331f,1.6843f,1.3021f),
                new Vector3(-0.0003f,0,9.9663f),new Vector3(0,7.3585f,0));
            band.Wall(-4.45f,11.21f,-4.45f,15.54f,-2.1f,10.23f,1,1);
            band.Wall(4.97f,11.21f,4.97f,15.54f,-2.1f,10.23f,1,1);
            band.Wall(-4.54f,15.5f,5.08f,15.5f,-2.1f,10.23f,1,1);
            // The runner stops before the back of the entry.
            band.Source(4,282,MarshPaint.Native,new Vector3(-3.41234f,0.172315f,-17.55642f),
                new Vector3(7.31528f,0,0),new Vector3(0,0,2.86561f));
            band.Deck(-4.55f,11.18f,5.11f,15.6f,0.15f,1,1);
            band.Deck(-4.85f,-19.02f,5.42f,15.64f,10.08f,1,8);
            band.Deck(-9.4f,-36.7f,9.97f,-18.95f,10.09f,2,4);
            return band.Pieces.ToArray();
        }
    }
}
