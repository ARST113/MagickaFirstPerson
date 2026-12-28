using System; using Magicka.Levels; using Microsoft.Xna.Framework; using PolygonHead; using PolygonHead.Models; namespace MagickaFirstPerson { internal sealed partial class CastleDungeon {
        // havindr_s6 uses the same houses as the riverside market with
        // different index ranges. Node 9 retains a complete far gable.
        private static void SiegeEnd(GameScene scene, System.Collections.Generic.List<Surface> pieces,
            float yaw, float x, float y, float z, float extra, bool keepRails)
        {
            Matrix source = Matrix.CreateRotationY(MathHelper.ToRadians(-35.3351f)) *
                Matrix.CreateTranslation(-83.35678f,-2.05288f,-14.79108f);
            Matrix place = Matrix.CreateRotationY(MathHelper.ToRadians(yaw)) *
                Matrix.CreateTranslation(x,y,z);
            Vector3 p = Vector3.Transform(new Vector3(0,4,-6.12f-extra),place);
            Vector3 half = new Vector3(4.65f,7.35f,4.0f);
            // Keep the existing corner posts, roof, snow and crest ornaments.
            int[] face = keepRails
                ? new int[]{2329,8,2144,18,2168,12,1789,42,1841,42,1894,42,1946,42}
                : new int[]{2329,8,2144,18,2168,12,2467,12,2481,4,2577,4,
                    1789,42,1841,42,1894,42,1946,42};
            pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[9],face,
                source * Matrix.CreateScale(1,1,-1) * Matrix.CreateTranslation(0,0,-extra) *
                place,new BoundingBox(p-half,p+half),true));
        }

        // Mirror the original three bays of node 22. At the two T junctions
        // omit the middle bay or use it alone as a short return.
        private static void SiegeSide(GameScene scene, System.Collections.Generic.List<Surface> pieces,
            float yaw, float x, float y, float z, float shift, float turn, float rise, bool wings)
        {
            BiTreeRootNode timber = (BiTreeRootNode)scene.Model.Trees[22];
            Matrix source = Matrix.CreateRotationY(MathHelper.ToRadians(-33.7001f)) *
                Matrix.CreateTranslation(-95.94150f,-1.62268f,-8.72424f);
            Matrix place = Matrix.CreateRotationY(MathHelper.ToRadians(turn)) *
                // The two overhanging beams meet at the corner. Step the short
                // return down 16 mm to keep their horizontal faces distinct.
                Matrix.CreateTranslation(turn==0 ? shift : 0,turn!=0 && rise>0 ? -.016f : 0,
                    turn==0 ? 0 : shift) * Matrix.CreateRotationY(MathHelper.ToRadians(yaw)) *
                Matrix.CreateTranslation(x,y,z);
            Vector3 p = Vector3.Transform(new Vector3(0,1.90f,-3.65f),place);
            bool corner = turn != 0;
            Vector3 half = corner ? new Vector3(2.6f,5.1f,2.6f) : new Vector3(6.6f,5.1f,5.2f);
            BoundingBox box = new BoundingBox(p-half,p+half);
            int[] ground = corner ? new int[]{2905,4}
                : wings ? new int[]{2899,4,2909,4,2933,6,3011,6}
                : new int[]{2899,4,2905,8,2933,6,2981,6,3011,6,3119,126};
            pieces.Add(new Surface(timber,ground,source * Matrix.CreateScale(1.005f,1,-1) *
                place,box,true));
            if (rise==0) return;
            int[] high = corner ? new int[]{2903,2,2975,6,2987,12}
                : wings ? new int[]{2897,2,2913,2,2927,6,2939,12,2999,12}
                : new int[]{2897,2,2903,2,2913,2,2927,6,2939,12,2975,6,2987,24};
            pieces.Add(new Surface(timber,high,source * Matrix.CreateTranslation(.02f,-3,0) *
                Matrix.CreateScale(1.006f,rise/3,-1) * Matrix.CreateTranslation(0,2.994f,0) *
                place,box,true));
            // Return the underside of the overhanging floor to the stone base.
            int[] soffit = corner ? new int[]{2977,2} : wings ? new int[]{2929,2,3007,2}
                : new int[]{2929,2,2977,2,3007,2};
            pieces.Add(new Surface(timber,soffit,source * Matrix.CreateTranslation(.02f,-3,-4.11f) *
                Matrix.CreateScale(1.01f,1,-2.62f) * Matrix.CreateTranslation(0,2.987f,-4.07f) *
                place,box,true));
        }

        private static Surface[] SiegeShell(GameScene scene)
        {
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            SiegeEnd(scene,pieces,33.1974f,68.04412f,1.69188f,-29.40640f,0,false);
            SiegeEnd(scene,pieces,35.3162f,58.40478f,1.68832f,-17.10528f,4,false);
            SiegeEnd(scene,pieces,33.0478f,91.04631f,1.50610f,-65.17254f,4,false);
            SiegeEnd(scene,pieces,36.5789f,111.14102f,1.77866f,-75.51772f,0,false);
            SiegeEnd(scene,pieces,32.6185f,157.75956f,1.89202f,-97.40063f,0,true);
            SiegeSide(scene,pieces,37.0518f,32.66487f,1.69074f,-6.74103f,0,0,3.7f,false);
            SiegeSide(scene,pieces,33.7001f,84.65944f,1.62268f,-45.97459f,0,0,3.1f,false);
            SiegeSide(scene,pieces,33.0283f,89.03471f,1.50610f,-69.40648f,0,0,3.7f,true);
            SiegeSide(scene,pieces,36.5271f,115.23759f,1.77866f,-77.79148f,4,0,3.7f,false);
            SiegeSide(scene,pieces,33.0478f,91.04631f,1.50610f,-65.17254f,-8,-90,0,false);
            SiegeSide(scene,pieces,36.5789f,111.14102f,1.77866f,-75.51772f,-4,-90,3.7f,false);
            return pieces.ToArray();
        }


}}
