using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
        private static Matrix Roof(float start, float end, float low, float high)
        {
            Matrix fit = Matrix.Identity;
            fit.M11 = (end - start) / 7.24f;
            fit.M12 = (high - low) / 7.24f;
            fit.M22 = -1;
            fit.M33 = 19.55f / 19.23f;
            return Local * Matrix.CreateTranslation(-7.77f, 4.19f, -18.7f) *
                fit * Matrix.CreateTranslation(start, low, 18.55f) * World;
        }

        // wc_s1 uses the same local axes as the classroom. Keep separate
        // culling boxes because the spiral is outside the classroom bounds.
        private static BoundingBox LectureBounds(float u, float v, float end, float far,
            float bottom, float top)
        {
            Vector3 center = Vector3.Transform(new Vector3((u+end)*.5f,
                (bottom+top)*.5f,(v+far)*.5f),World);
            float radius = (end-u+far-v)*.353554f+.15f;
            Vector3 half = new Vector3(radius,(top-bottom)*.5f+.15f,radius);
            return new BoundingBox(center-half,center+half);
        }

        private static void AddLectureAnnex(GameScene scene, BiTreeRootNode marble, int[] floor,
            System.Collections.Generic.List<Surface> parts)
        {
            // Continue the classroom's marble strips over the red carpet,
            // both landings and the passage under the second pair of arches.
            // Alternate the height slightly to avoid coplanar edge overlap.
            float[] edges = { 7.8f,16.75f,25.62f,32.66f,40.54f,48.36f,56.25f };
            for (int i=0; i<edges.Length-1; ++i)
            {
                float u = edges[i], end = edges[i+1];
                float v = i == 2 ? -19.86f : i > 3 ? -19.62f : -17.90f;
                float y = (i&1) == 0 ? 3.34f : 3.36f;
                parts.Add(new Surface(marble,floor,Roof(u,end+.11f,y,y) *
                    Local * Matrix.CreateTranslation(0,0,v-18.55f) * World,
                    LectureBounds(u,v,end+.11f,v+19.55f,y,y)));
            }
            // The second arch frames the far cornice. Keep the ceiling
            // continuous all the way to that wall, beyond the arch.
            Matrix shortStrip = Local * Matrix.CreateTranslation(0,0,-18.55f) *
                Matrix.CreateScale(1,1,13.95f/19.55f);
            parts.Add(new Surface(marble,floor,Roof(25.55f,32.75f,3.32f,3.32f) *
                shortStrip * Matrix.CreateTranslation(0,0,-33.63f) * World,
                LectureBounds(25.55f,-33.63f,32.75f,-19.68f,3.32f,3.32f)));
            for (int row=0; row<2; ++row)
            {
                float v = -59.55f+13.82f*row;
                for (int i=0; i<4; ++i)
                {
                    float u = 13.70f+7.32f*i;
                    float y = ((row+i)&1) == 0 ? 3.34f : 3.36f;
                    parts.Add(new Surface(marble,floor,Roof(u,u+7.43f,y,y) *
                        shortStrip * Matrix.CreateTranslation(0,0,v) * World,
                        LectureBounds(u,v,u+7.43f,v+13.95f,y,y)));
                }
            }

            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[50];
            BiTreeRootNode stairs = (BiTreeRootNode)scene.Model.Trees[52];
            BiTreeRootNode pillars = (BiTreeRootNode)scene.Model.Trees[77];
            // Keep the arch openings, continuing just the right side of the
            // opposite passage up to the edge of the far room.
            Matrix side = Matrix.CreateReflection(new Plane(Vector3.UnitX,-29.12f));
            parts.Add(new Surface(wall,new int[]{18,2},Local * side * World,
                LectureBounds(32.46f,-28.65f,32.55f,-18.80f,-2.73f,3.43f)));
            parts.Add(new Surface(wall,new int[]{18,2},Local *
                Matrix.CreateTranslation(-25.75f,0,18.84f) *
                Matrix.CreateScale(-1,1,5.63f/9.80f) *
                Matrix.CreateTranslation(32.49f,0,-29.15f) * World,
                LectureBounds(32.46f,-34.80f,32.55f,-29.13f,-2.73f,3.43f)));

            // Return the pilasters and their matching wall infill together.
            // The short jamb stops at the near side of the red carpet.
            Matrix mirror = Local * Matrix.CreateReflection(new Plane(Vector3.UnitZ,6.77f)) * World;
            BoundingBox bay = LectureBounds(32.45f,-2.19f,40.94f,1.52f,-2.74f,3.43f);
            parts.Add(new Surface(wall,new int[]{76,7,85,14},mirror,bay));
            parts.Add(new Surface(pillars,new int[]{0,60},mirror,bay));
            parts.Add(new Surface(wall,new int[]{0,2},Local *
                Matrix.CreateTranslation(0,0,11.41f) * Matrix.CreateScale(1,1,-.88f) *
                Matrix.CreateTranslation(0,0,-2.10f) * World,
                LectureBounds(40.82f,-4.24f,40.90f,-2.07f,-2.73f,3.43f)));
            parts.Add(new Surface(wall,new int[]{4,4},Local *
                Matrix.CreateTranslation(-40.97f,0,9.08f) *
                Matrix.CreateScale(8.26f/6.56f,1,-.44f) *
                Matrix.CreateTranslation(40.80f,0,-4.08f) * World,
                LectureBounds(40.78f,-4.17f,49.12f,-3.92f,-2.73f,3.43f)));

            // Three turns of the original four-facet section complete the
            // outside of the spiral. Overlap one facet at the join.
            // Neither the stair treads nor the exit trigger are replaced.
            int[] arc = {78,6,89,6};
            BoundingBox spiral = LectureBounds(48.70f,-15.86f,56.00f,-3.85f,-6.58f,4.02f);
            for (int i=0; i<3; ++i)
            {
                Matrix turn = Matrix.CreateTranslation(-48.3642f,0,11.4332f) *
                    Matrix.CreateScale(.986f,1,.986f) *
                    Matrix.CreateRotationY(MathHelper.ToRadians(-160f+i*40f)) *
                    Matrix.CreateTranslation(48.3642f,0,-11.4332f);
                parts.Add(new Surface(stairs,arc,Local * turn * World,spiral));
            }
        }

    }
}
