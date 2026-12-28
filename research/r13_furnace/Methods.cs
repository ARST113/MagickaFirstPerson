using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
        private static readonly int[] FurnaceSide = {244,4,550,2};
        private static Surface BackFace(BiTreeRootNode wall, int[] spans,
            float sourceU, float sourceV, float u, float v, float length)
        {
            Matrix transform = Local * Matrix.CreateTranslation(-sourceU,0,-sourceV)
                * Matrix.CreateScale(-1,1,1+.06f/length)
                * Matrix.CreateTranslation(u,0,v-.03f) * World;
            Vector3 a = Vector3.Transform(new Vector3(u,0,v),World);
            Vector3 b = Vector3.Transform(new Vector3(u,5,v+length),World);
            Vector3 pad = new Vector3(.12f);
            return new Surface(wall,spans,transform,
                new BoundingBox(Vector3.Min(a,b)-pad,Vector3.Max(a,b)+pad));
        }

        private static Surface[] ReadFurnaceSide(BiTreeRootNode wall) {
            return new Surface[]{
                // Room 6. Leave all three furnace mouths open. Root 20
                // has two black reveals at the ends of the grated floor.
                // Mirror the opposite side up to the edge of each opening.
                BackFace(wall,FurnaceSide,-75.26184f,-17.10993f,-72.038f,-35.824f,1.318f),
                BackFace(wall,FurnaceSide,-75.26184f,-17.10993f,-72.038f,-17.11f,1.318f),
                // Extend the lip of the first jamb by 27 mm to meet its side.
                // Keep its own UVs and the full-height stone courses.
                new Surface(wall,new int[]{276,2,280,2,522,2},Local *
                    Matrix.CreateTranslation(72.01343f,0,0) *
                    Matrix.CreateScale(1.022f,1,1) *
                    Matrix.CreateTranslation(-72.041f,0,.022f) * World,
                    new BoundingBox(new Vector3(-26.8f,-.1f,-75.5f),new Vector3(-25.5f,5.1f,-74.2f))),
                // The final reveal also has a black face towards the grate.
                // Reflect the jamb at V=-20.728 onto that return.
                new Surface(wall,new int[]{292,2,300,2,532,2},Local *
                    Matrix.CreateTranslation(72.01343f,0,20.72814f) *
                    Matrix.CreateScale(1.022f,1,-1) *
                    Matrix.CreateTranslation(-72.041f,0,-17.135f) * World,
                    new BoundingBox(new Vector3(-39,-.1f,-63.2f),new Vector3(-37.7f,5.1f,-61.9f))),
            };
        }
    }
}
