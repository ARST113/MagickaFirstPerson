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

    } }