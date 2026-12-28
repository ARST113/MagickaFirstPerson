using System;
using System.Collections.Generic;
using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead.Models;

namespace MagickaFirstPerson
{
    internal sealed partial class CastleDungeon
    {
        // The hall and its exit use the 10 degree frame of the native trigger
        // boxes. These coordinates are independent of wc_s3's 45 degree grid.
        private static readonly Matrix HallWallLocal = Matrix.CreateRotationY(MathHelper.ToRadians(10f));
        private static readonly Matrix HallWallWorld = Matrix.Transpose(HallWallLocal);

        private static BoundingBox HallWallBounds(Vector2 start, Vector2 end, float low, float high)
        {
            Vector3 a = Vector3.Transform(new Vector3(start.X,low,start.Y),HallWallWorld);
            Vector3 b = Vector3.Transform(new Vector3(end.X,high,end.Y),HallWallWorld);
            Vector3 c = Vector3.Transform(new Vector3(start.X,low,end.Y),HallWallWorld);
            Vector3 d = Vector3.Transform(new Vector3(end.X,high,start.Y),HallWallWorld);
            Vector3 pad = new Vector3(.65f);
            return new BoundingBox(Vector3.Min(Vector3.Min(a,b),Vector3.Min(c,d))-pad,
                Vector3.Max(Vector3.Max(a,b),Vector3.Max(c,d))+pad);
        }

        private static void AddHallWalls(GameScene scene, List<Surface> hall)
        {
            // Follow collision slot 5, faces 153..164. End the panel behind
            // the table against the existing round tower, clear of the arch.
            Vector2 tower = new Vector2(20.19f,-4.65f);
            Vector2 corner = new Vector2(20.19f,18.31f);
            Vector2 right = new Vector2(9.435f,18.31f);
            Vector2 left = new Vector2(3.85f,18.335f);
            AddHallWall(scene,hall,tower,corner);
            AddHallWall(scene,hall,corner,right);
            AddHallWall(scene,hall,left,new Vector2(-4.72f,18.335f));

            // The passage stays open through trigger_exit (20.936..29.749)
            // and the last navmesh vertices (28.058), up to the native end.
            Vector2 farRight = new Vector2(right.X,31.42f);
            Vector2 farLeft = new Vector2(left.X,31.42f);
            AddHallWall(scene,hall,right,farRight);
            AddHallWall(scene,hall,farRight,farLeft);
            AddHallWall(scene,hall,farLeft,left);

            // Reflect the last marble flagstones across their far edge.
            // Lift only this copy above the untextured cutaway at y=0.
            Matrix floor = Matrix.CreateScale(1f,1f,-1f) *
                Matrix.CreateTranslation(0f,.009f,50.68f);
            hall.Add(new Surface((BiTreeRootNode)scene.Model.Trees[27],new int[]{10,2},
                HallWallLocal * floor * HallWallWorld,
                HallWallBounds(new Vector2(3.83f,25.33f),new Vector2(9.45f,32.35f),0f,.01f)));

            // Raise the curved outside wall of the cellar stairs to the
            // sloping ceiling, continuing its native top edge at y=2.69.
            Matrix upper = Matrix.CreateTranslation(0f,4.34f,0f) *
                Matrix.CreateScale(1f,.29f,1f) * Matrix.CreateTranslation(0f,2.69f,0f);
            hall.Add(new Surface((BiTreeRootNode)scene.Model.Trees[11],new int[]{0,18},upper,
                HallWallBounds(new Vector2(-3.96f,-15.34f),new Vector2(2.91f,-7.23f),2.68f,4.74f)));
            AddCellarReturn(scene,hall);
        }

        private static void AddCellarReturn(GameScene scene, List<Surface> hall)
        {
            // The first eight facets of the outer curve fit the inner ends
            // of the steps after scaling the radius. Stop at B=-6.99, just
            // inside the masonry beside the animated door, clear of its jamb.
            Matrix inner = HallWallLocal * Matrix.CreateTranslation(3.95377f,4.34f,15.33657f) *
                Matrix.CreateScale(.315f,1f,.331f) *
                Matrix.CreateTranslation(-4.023f,-2.31f,-9.244f) * HallWallWorld;
            hall.Add(new Surface((BiTreeRootNode)scene.Model.Trees[11],new int[]{0,16},inner,
                HallWallBounds(new Vector2(-4.03f,-9.25f),new Vector2(-1.85f,-6.98f),-2.32f,4.74f)));

            // Continue both curves beyond back0..back3 and the final navmesh
            // point (A=-6.305). The native collision ends at A=-6.76.
            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[9];
            int[] masonry = {0,2,6,2,14,2,28,2};
            Matrix donor = HallWallLocal * Matrix.CreateTranslation(-3.50648f,0f,7.02097f);
            BoundingBox box = HallWallBounds(new Vector2(-6.87f,-15.36f),
                new Vector2(-3.92f,-9.21f),-4.34f,4.74f);
            Matrix near = Matrix.CreateScale(2.86f/6.25055f,1.2f,-1f) *
                Matrix.CreateTranslation(-6.86f,-4.34f,-9.24f);
            Matrix far = Matrix.CreateScale(2.93f/6.25055f,1.2f,1f) *
                Matrix.CreateTranslation(-6.86f,-4.34f,-15.335f);
            Matrix end = Matrix.CreateScale(6.14f/6.25055f,1.2f,1f) *
                Matrix.CreateRotationY(MathHelper.PiOver2) *
                Matrix.CreateTranslation(-6.85f,-4.34f,-9.22f);
            hall.Add(new Surface(wall,masonry,donor * near * HallWallWorld,box));
            hall.Add(new Surface(wall,masonry,donor * far * HallWallWorld,box));
            hall.Add(new Surface(wall,masonry,donor * end * HallWallWorld,box));
        }

        private static void AddHallWall(GameScene scene, List<Surface> hall, Vector2 start, Vector2 end)
        {
            Vector2 delta = end-start;
            float length = delta.Length();
            Vector2 direction = delta/length;
            Matrix frame = Matrix.Identity;
            frame.Right = new Vector3(-direction.Y,0f,direction.X);
            frame.Backward = new Vector3(direction.X,0f,direction.Y);
            frame.Translation = new Vector3(start.X,0f,start.Y);
            frame *= HallWallWorld;
            BoundingBox bounds = HallWallBounds(start,end,-.06f,8.27f);
            BiTreeRootNode wood = (BiTreeRootNode)scene.Model.Trees[43];
            BiTreeRootNode stone = (BiTreeRootNode)scene.Model.Trees[9];

            if (length > 20f)
            {
                // Mirror the full west wall with its original material split.
                Matrix side = HallWallLocal * Matrix.CreateTranslation(4.6938f,0f,6.0041f) *
                    Matrix.CreateScale(1f,1f,length/24.3944f) * frame;
                hall.Add(new Surface(wood,new int[]{0,2,10,2},side,bounds));
                hall.Add(new Surface(stone,new int[]{10,2,36,2},side,bounds));
            }
            else
            {
                // On short returns use the smaller panels next to the cellar
                // and fireplace. Alternating the copies keeps their UV seams
                // continuous without squeezing the entire long wall to fit.
                AddHallPanels(hall,wood,new int[]{20,4},-4.00681f,3.55163f,length,frame,bounds);
                AddHallPanels(hall,stone,new int[]{6,2,28,2},3.50648f,6.25055f,length,frame,bounds);
            }

            // Reuse the stone foot, chair rail and cornice. The cornice is
            // bevelled at its first end, so extend that end by the bevel too.
            float lift = direction.X == 0f ? 0f : .003f;
            Matrix foot = HallWallLocal * Matrix.CreateTranslation(4.6938f,lift,7.0382f) *
                Matrix.CreateScale(1f,1f,(length+.145f)/18.22645f) *
                Matrix.CreateTranslation(0f,0f,-.0725f) * frame;
            Matrix rail = HallWallLocal * Matrix.CreateTranslation(4.6938f,lift,10.88537f) *
                Matrix.CreateScale(1f,1f,(length+.19f)/29.27679f) *
                Matrix.CreateTranslation(0f,0f,-.095f) * frame;
            Matrix crown = HallWallLocal * Matrix.CreateTranslation(4.6938f,0f,6.0041f) *
                Matrix.CreateScale(1f,1f,(length+.89f)/24.3944f) *
                Matrix.CreateTranslation(0f,0f,-.59f) * frame;
            hall.Add(new Surface((BiTreeRootNode)scene.Model.Trees[6],new int[]{20,2,28,2},foot,bounds));
            hall.Add(new Surface((BiTreeRootNode)scene.Model.Trees[5],new int[]{62,2,68,4},rail,bounds));
            hall.Add(new Surface((BiTreeRootNode)scene.Model.Trees[14],new int[]{2,4},crown,bounds));
        }

        private static void AddHallPanels(List<Surface> hall, BiTreeRootNode root, int[] spans,
            float sourceA, float width, float length, Matrix frame, BoundingBox bounds)
        {
            int count = Math.Max(1,(int)Math.Round(length/width));
            float span = length/count;
            for (int i=0; i<count; i++)
            {
                bool flip = (i&1)!=0;
                Matrix fit = Matrix.Identity;
                fit.Right = new Vector3(0f,0f,(flip ? -span : span)/width);
                fit.Backward = Vector3.UnitX;
                fit.Translation = new Vector3(0f,0f,(flip ? i+1 : i)*span);
                Matrix panel = HallWallLocal * Matrix.CreateTranslation(-sourceA,0f,7.02097f) * fit * frame;
                hall.Add(new Surface(root,spans,panel,bounds));
            }
        }
    }
}
