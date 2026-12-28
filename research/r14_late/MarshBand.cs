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
        private sealed class MarshBand
        {
            private readonly GameScene scene;
            private readonly Matrix axis;
            private readonly Matrix world;
            private readonly BoundingBox bayBounds;
            private BiTreeRootNode donor;
            private Matrix source;
            private int[] pair;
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
                Pieces.Add(new Surface(root,spans,axis * place * world,bayBounds).WithoutVertexTint());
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
                donor = (BiTreeRootNode)scene.Model.Trees[tree];
                pair = new int[] {start,2};
                source = axis * Matrix.Invert(Frame(corner,u,v));
            }

            // Alternate the winding at the seams to match both texture layers.
            internal void Span(Vector3 corner, Vector3 along, Vector3 up, int nx, int ny)
            {
                Vector3 u = along / nx, v = up / ny;
                Vector3 dx = Vector3.TransformNormal(u,world);
                Vector3 dy = Vector3.TransformNormal(v,world);
                Vector3 pad = (Vector3.Max(dx,-dx) + Vector3.Max(dy,-dy)) * .5f + new Vector3(.1f);
                for (int i=0; i<nx; i++)
                {
                    for (int j=0; j<ny; j++)
                    {
                        Vector3 p = corner + (i+i%2) * u + (j+j%2) * v;
                        Matrix fit = Frame(p,i%2 == 0 ? u : -u,j%2 == 0 ? v : -v);
                        Vector3 center = Vector3.Transform(corner + (i+.5f)*u + (j+.5f)*v,world);
                        Pieces.Add(new Surface(donor,pair,source * fit * world,
                            new BoundingBox(center-pad,center+pad)).WithoutVertexTint());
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

