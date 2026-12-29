using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead.Models;

namespace MagickaFirstPerson
{
    internal sealed partial class CastleDungeon
    {
        // MarshBand handles placement only. Every donor below is part of the current Ruins model.

        // Reuse portal faces in local coordinates. Preserve the native UVs
        // and leave the source effect intact.
        private static void RuinLining(GameScene scene, MarshBand band, float degrees,
            int tree, int[] spans, Vector3 center, Vector3 scale, BoundingBox box)
        {
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(degrees));
            Matrix fit = Matrix.CreateTranslation(-center) * Matrix.CreateScale(scale)
                * Matrix.CreateTranslation(center);
            BiTreeRootNode donor = (BiTreeRootNode)scene.Model.Trees[tree];
            Surface lining = new Surface(donor,spans,axis * fit * Matrix.Transpose(axis),box);
            // ru_s2 tree 16 has stone on layer 0 and snow on layer 1.
            band.Pieces.Add(tree == 16 ? lining.OpaqueLayer(false) : lining.WithoutVertexTint());
        }

        private static Surface[] RuinsPassage(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,20,
                new BoundingBox(new Vector3(70,3,-140),new Vector3(91,23,-108)));
            // The level change waits three seconds. Navigation continues to Z=-156.90, collision to -158.04.
            // Extend only the inside of the original arch, starting at its own back seam at -129.87829.
            RuinLining(scene,band,20,8,new int[]{0,2,10,2,16,2,22,2,28,2,34,2,40,2,46,2},
                new Vector3(0,0,-129.87829f), new Vector3(1,1,-1.8f),
                new BoundingBox(new Vector3(71,3,-140),new Vector3(91,23,-108)));
            // Keep the end stone beyond the collider and both trigger paths.
            band.Mirror(8,new int[]{416,7},false,-287.9883f,0);
            band.Source(0,28,new Vector3(27.77684f,3.78563f,-130.3281f),
                new Vector3(10.9949f,0,0),new Vector3(0,0,14.00253f));
            band.Deck(27.777f,-158.135f,38.772f,-130.287f,3.773f,1,2);
            return band.Pieces.ToArray();
        }

        private static Surface[] RuinsEntrance(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,10,
                new BoundingBox(new Vector3(-4,-10,-84),new Vector3(87,39,36)));
            // The upper exit continues 5.2 m past the end of the original vaulted landing.
            band.Source(16,54,new Vector3(-2.5562f,7.4759f,-41.2333f),
                new Vector3(3.7924f,0,0),new Vector3(0,0,3.8317f));
            band.Deck(-9.01f,-41.27f,-2.49f,-37.36f,7.462f,2,1);
            // The eastern collision floor under the outside troll reaches X=75.50, 11 m past the snow.
            band.Deck(63.34f,-10.35f,75.56f,13.97f,-3.113f,2,4);
            band.Source(19,12,MarshPaint.Second,new Vector3(60.5923f,-0.0518f,-25.1046f),
                new Vector3(2.8262f,0,5.0976f),new Vector3(0,17.8335f,0.0002f));
            band.Wall(-8.98f,-41.25f,-2.49f,-41.25f,7.4f,17.58f,1,1);
            band.Wall(-8.98f,-37.38f,-2.49f,-37.38f,7.4f,17.58f,1,1);
            band.Wall(-8.92f,-41.29f,-8.92f,-37.36f,7.4f,17.58f,1,1);
            band.Deck(-9.01f,-41.31f,-2.45f,-37.31f,17.49f,1,1);
            // The model ends abruptly along the arrival side. Reuse its east gate, leaving the breach and snow trolls clear.
            band.Facing = -1;
            band.Wall(0.78f,22.17f,10.48f,22.17f,-4.55f,38.39f,1,2);
            band.Wall(10.42f,22.26f,63.56f,22.26f,-4.55f,38.39f,6,2);
            band.Wall(63.47f,22.33f,78.77f,9.82f,-9.6f,38.39f,2,2);
            band.Wall(78.71f,9.89f,78.71f,-20.97f,-9.6f,38.39f,4,2);
            band.Wall(78.74f,-20.86f,63.36f,-19.98f,-9.6f,38.39f,2,2);
            // The outside troll starts behind the broken south-east opening. The snow shelf stays passable.
            band.Wall(78.72f,-20.95f,78.72f,-49.91f,-8.4f,38.41f,3,2);
            band.Wall(78.76f,-49.85f,53.79f,-50.01f,-8.4f,38.41f,3,2);
            band.Wall(53.88f,-59.28f,53.88f,-49.74f,33.96f,38.39f,1,1);
            // Keep the side wall's wall_cracked01 and matching normal map
            // overhead. The old 16:399 pair selected the exterior snow.
            band.Facing = 1;
            band.Deck(27.54f,-89.18f,38.92f,-71.88f,17.69f,1,2);
            band.Deck(3.55f,-79.75f,7.76f,-71.86f,17.34f,1,1);
            band.Deck(0.76f,-72.07f,53.94f,22.38f,38.19f,4,7);
            band.Deck(53.76f,-50.08f,78.86f,22.43f,38.14f,2,5);
            // Recover the original stone UVs where the lower tunnel and upper arrival arch fade to black.
            RuinLining(scene,band,10,16,new int[]{398,7,487,3,639,1,648,1,679,3},
                new Vector3(33.22f,7,-77.5f),new Vector3(0.995f,0.997f,0.9975f),
                new BoundingBox(new Vector3(40,-1,-84),new Vector3(54,20,-69)));
            RuinLining(scene,band,10,16,new int[]{550,2,669,1,672,2,676,1},
                new Vector3(5.68f,12,-72),new Vector3(1,1,0.996f),
                new BoundingBox(new Vector3(17,5,-78),new Vector3(22,18,-76)));
            return band.Pieces.ToArray();
        }

        private static Surface[] RuinsGallery(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,10,
                new BoundingBox(new Vector3(4,-7,-81),new Vector3(106,21,22)));
            // The return gallery stops at the parapet. Reflect its dressed stone on the other side.
            band.Mirror(18,new int[]{0,2,7,2,11,4,27,26,136,4,143,6},true,99.91f,0);
            band.Source(18,9,new Vector3(62.1096f,-6.575f,-65.3528f),
                new Vector3(8.2432f,0,-12.2637f),new Vector3(0,7.3717f,0));
            band.Facing = 1;
            band.Wall(27.54f,-47.78f,27.54f,-15.46f,14.88f,20.78f,2,1);
            band.Wall(72.38f,-47.78f,72.38f,-24.64f,14.88f,20.78f,2,1);
            band.Wall(27.54f,-47.78f,27.54f,-24.67f,-6.64f,2.61f,2,1);
            band.Wall(72.38f,-47.78f,72.38f,-24.67f,-6.64f,2.61f,2,1);
            band.Wall(72.41f,-47.75f,72.41f,-39.76f,2.48f,9.13f,1,1);
            band.Wall(27.54f,-24.76f,27.54f,-15.46f,2.41f,14.94f,1,2);
            band.Wall(27.5f,-15.52f,35.75f,-15.52f,2.41f,20.77f,1,2);
            band.Wall(35.69f,-15.48f,35.69f,-24.79f,-0.08f,20.77f,1,2);
            band.Wall(35.64f,-24.76f,41.94f,-19.81f,-0.08f,20.77f,1,2);
            band.Wall(64.16f,-24.74f,58.01f,-19.82f,-0.08f,20.77f,1,2);
            band.Wall(64.11f,-24.69f,72.42f,-24.69f,-0.08f,20.77f,1,2);
            // The arriving force continues beyond the visible end of the red runner.
            band.Wall(41.87f,-19.93f,41.87f,11.38f,-0.07f,20.77f,2,2);
            band.Wall(58.06f,-19.93f,58.06f,11.38f,-0.07f,20.77f,2,2);
            band.Wall(41.81f,11.32f,58.12f,11.32f,-0.07f,20.77f,1,2);
            band.Source(10,116,new Vector3(41.8718f,0,-0.4854f),
                new Vector3(16.1614f,0,0),new Vector3(0,0,4.3912f));
            band.Deck(41.8f,3.83f,58.16f,11.41f,-0.015f,1,2);
            band.Deck(27.47f,-24.76f,35.79f,-15.41f,2.552f,1,2);
            // Complete the outer arc along the native cliff. Keep the chasm under the bridge.
            band.Source(20,77,new Vector3(3.2551f,-6.575f,-68.4151f),
                new Vector3(5.7146f,0,-8.4405f),new Vector3(0,7.3717f,0));
            band.Facing = 1;
            band.Wall(3.69f,-56.88f,7.23f,-51.47f,14.87f,20.78f,1,1);
            band.Wall(7.16f,-51.54f,12.62f,-48.08f,14.87f,20.78f,1,1);
            band.Wall(12.54f,-48.13f,19.12f,-46.58f,14.87f,20.78f,1,1);
            band.Wall(19.05f,-46.58f,24.41f,-46.89f,14.87f,20.78f,1,1);
            band.Wall(24.34f,-46.88f,27.61f,-47.75f,14.87f,20.78f,1,1);
            band.Wall(72.28f,-47.77f,81.29f,-46.61f,-6.63f,20.83f,1,3);
            band.Wall(81.22f,-46.62f,90.13f,-51.22f,-6.63f,20.83f,1,3);
            // The last upper segment has a single triangle (root 20, face 177). Back it from outside.
            band.Wall(90.1f,-51.08f,92.17f,-56.33f,14.91f,20.78f,1,1);
            band.Deck(-3.17f,-81.26f,27.66f,-46.49f,20.55f,3,4);
            band.Deck(27.49f,-81.26f,72.49f,-24.61f,20.54f,4,6);
            band.Deck(72.28f,-81.26f,92.9f,-46.53f,20.55f,2,4);
            band.Deck(27.45f,-24.73f,64.28f,-15.39f,20.52f,3,1);
            band.Deck(41.77f,-15.5f,58.15f,11.44f,20.51f,2,3);
            // The return arch and the secret alcove. Leave both lifting gate panels and their tracks alone.
            RuinLining(scene,band,10,18,new int[]{59,6},
                new Vector3(49.95f,6,-62),new Vector3(1,1,0.996f),
                new BoundingBox(new Vector3(56,3,-61),new Vector3(66,18,-58)));
            RuinLining(scene,band,10,20,new int[]{60,2,227,2,363,2,367,6},
                new Vector3(6.11f,9,-72.64f),new Vector3(0.996f,1,0.996f),
                new BoundingBox(new Vector3(9,2,-80),new Vector3(23,18,-66)));
            return band.Pieces.ToArray();
        }

        private static Surface[] RuneVault(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,30,
                new BoundingBox(new Vector3(-23,0,-24),new Vector3(25,19,24)));
            // The six-sided vault. Reflect the two open facets and the carved intermediate moulding.
            band.Mirror(15,new int[]{12,8},false,-0.2282f,0);
            band.Mirror(5,new int[]{0,2,4,6,12,4,18,4,24,4,30,4},false,-0.2282f,0);
            band.Source(15,20,new Vector3(-15.5563f,1.2811f,-9.0388f),
                new Vector3(0,0,17.8494f),new Vector3(0,9.1535f,0));
            band.Wall(-15.6f,8.77f,-0.064f,17.8f,0.29f,1.33f,1,1);
            band.Wall(-0.14f,17.8f,15.4f,8.77f,0.29f,1.33f,1,1);
            // Use the break in the stone skirting for the carpeted entrance.
            band.Wall(15.35f,-9.08f,15.35f,-2.91f,0.31f,8.21f,1,1);
            band.Wall(15.35f,2.77f,15.35f,8.86f,0.31f,8.21f,1,1);
            band.Wall(15.35f,-9.08f,15.35f,8.86f,8.18f,18.33f,1,1);
            band.Wall(15.31f,-2.94f,26.21f,-2.94f,0.26f,8.2f,1,1);
            band.Wall(15.31f,2.787f,26.21f,2.787f,0.26f,8.2f,1,1);
            band.Wall(26.16f,-3.02f,26.16f,2.88f,0.26f,8.2f,1,1);
            band.Facing = -1;
            band.Deck(-15.64f,-18.04f,15.41f,17.81f,18.21f,2,4);
            band.Deck(15.31f,-3.1f,26.2f,2.89f,8.13f,1,1);
            band.Source(14,6,new Vector3(12.0846f,0.597f,-2.2356f),
                new Vector3(8.8382f,0,0),new Vector3(0,0,4.3398f));
            band.Deck(20.86f,-2.98f,26.22f,2.84f,0.584f,1,1);
            return band.Pieces.ToArray();
        }

        private static Surface[] MarchingHall(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,45,
                new BoundingBox(new Vector3(-87,-1,-87),new Vector3(30,22,30)));
            // Follow the surviving opposite scarps, leaving both side chambers and the gate axis open.
            band.Source(0,310,MarshPaint.Native,new Vector3(-26.148f,0.8274f,-6.4911f),
                new Vector3(14.6451f,0,0),new Vector3(0,9.2702f,0));
            band.Facing = -1;
            band.Wall(-79.76f,13.89f,-35.29f,13.89f,-0.14f,18.54f,3,2);
            band.Wall(-35.33f,13.92f,-28.63f,6.49f,-0.14f,18.54f,1,2);
            band.Wall(-28.69f,6.51f,34.41f,6.51f,-0.14f,18.54f,5,2);
            band.Wall(2.41f,-6.45f,2.41f,-8.7f,4.68f,18.54f,1,2);
            band.Wall(2.38f,-8.58f,6.17f,-8.58f,4.68f,18.54f,1,2);
            band.Wall(6.14f,-8.52f,6.14f,-10.97f,4.68f,18.54f,1,2);
            band.Wall(2.36f,-6.54f,20.07f,-6.54f,4.68f,18.54f,1,2);
            band.Wall(19.68f,-6.51f,34.41f,-6.51f,-0.14f,18.54f,1,2);
            band.Wall(34.36f,-6.53f,34.36f,6.54f,-0.14f,18.54f,1,2);
            band.Wall(-117.35f,-4.38f,-117.35f,4.75f,-0.14f,18.54f,1,2);
            // The crown and both sliding leaves rise above the main cornice. Step the ceiling over the gate.
            band.Wall(-85.72f,-13.6f,-72.85f,-13.6f,17.87f,21.39f,1,1);
            band.Wall(-85.72f,14.05f,-72.85f,14.05f,17.87f,21.39f,1,1);
            band.Wall(-85.67f,-13.65f,-85.67f,14.09f,17.87f,21.39f,2,1);
            band.Wall(-72.9f,-13.65f,-72.9f,14.09f,18.37f,21.39f,2,1);
            band.Source(0,266,MarshPaint.Native,new Vector3(-9.47823f,-0.0993f,-30.63685f),
                new Vector3(11.8666f,0,0),new Vector3(0,0,8.2792f));
            band.Deck(19.94f,-6.54f,34.43f,6.59f,-0.116f,1,2);
            band.Facing = -1;
            band.Deck(-72.98f,-13.69f,-28.61f,14.11f,18.42f,4,3);
            band.Deck(-85.76f,-13.68f,-72.82f,14.16f,21.32f,1,3);
            band.Deck(-28.68f,-6.57f,34.45f,6.58f,18.4f,5,2);
            band.Deck(-12.28f,-33.28f,6.22f,-6.41f,18.39f,2,3);
            band.Deck(-65.53f,-19.93f,-56.49f,-13.39f,18.4f,1,1);
            band.Deck(-117.47f,-4.47f,-85.61f,4.82f,17.92f,3,1);
            // Original side walls, floor and the runner beyond the army gate carry near-zero vertex RGB.
            RuinLining(scene,band,45,0,new int[]{692,22},
                new Vector3(-92.5f,7,0.18f),new Vector3(1,0.997f,0.994f),
                new BoundingBox(new Vector3(-87,-1,-87),new Vector3(-62,19,-61)));
            RuinLining(scene,band,45,15,new int[]{124,4,130,2,134,4},
                new Vector3(-92.5f,-1.6f,0.15f),new Vector3(1,1.008f,1.004f),
                new BoundingBox(new Vector3(-84,0,-84),new Vector3(-59,1,-59)));
            SmithEntrance(scene,band);
            return band.Pieces.ToArray();
        }

        // The return alcove is complete, but painted black at the far end.
        // Match the native shell a few centimetres inside its original surface.
        private static void SmithEntrance(GameScene scene, MarshBand band)
        {
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(45f));
            Vector3 center = new Vector3(-61f,4f,-13.45f);
            Matrix fit = Matrix.CreateTranslation(-center) * Matrix.CreateScale(.994f,.995f,.994f)
                * Matrix.CreateTranslation(center);
            Matrix lining = axis * fit * Matrix.Transpose(axis);
            BoundingBox room = new BoundingBox(new Vector3(-38,-1,-62),new Vector3(-25,11,-48));
            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[0];
            BiTreeRootNode skirt = (BiTreeRootNode)scene.Model.Trees[1];
            band.Pieces.Add(new Surface(wall,new int[]{317,4,347,6},lining,room).OpaqueLayer(false));
            band.Pieces.Add(new Surface(wall,new int[]{341,2},lining,room).OpaqueLayer(true));
            band.Pieces.Add(new Surface(skirt,new int[]{72,4,96,6},lining,room).OpaqueLayer(true));

            // Both UV sets collapse to a line on the right. Refit the opposite
            // jamb and its sloped shoulder to the slightly lower spring point.
            band.Source(0,351,MarshPaint.First,new Vector3(-65.4383f,.8274f,-13.4511f),
                new Vector3(-.0081f,0,-6.3656f),new Vector3(0,5.8857f,0));
            band.Facing = -1;
            band.Wall(-56.581f,-13.449f,-56.59f,-19.80f,.835f,6.54f,1,1);
            band.Source(0,349,MarshPaint.First,new Vector3(-65.4383f,6.7131f,-13.4511f),
                new Vector3(-.0163f,0,-6.3738f),new Vector3(2.1161f,3.3845f,0));
            band.Facing = -1;
            band.Span(new Vector3(-56.577f,6.514f,-13.449f),
                new Vector3(-.0163f,0,-6.351f),new Vector3(-2.321f,3.576f,0),1,1);
            Matrix opposite = Matrix.CreateScale(-1f,1f,1f);
            opposite.M41 = -121.98f;
            band.Pieces.Add(new Surface(skirt,new int[]{100,2},
                axis * opposite * fit * Matrix.Transpose(axis),room).OpaqueLayer(true));

            // The short pier has a black, untextured front and cap in tree 7.
            // Reuse its own intact left-hand face, leaving its base intact.
            band.Source(5,42,MarshPaint.First,new Vector3(-71.6454f,1.2922f,12.2709f),
                new Vector3(0,0,1.0213f),new Vector3(0,2.8966f,0));
            band.Wall(-73.138f,11.771f,-71.506f,11.771f,1.288f,4.2f,1,1);
            band.Deck(-73.524f,11.769f,-71.518f,13.8f,4.204f,1,1);
        }

        private static Surface[] ForgeRoom(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,45,
                new BoundingBox(new Vector3(-14,-1,-20),new Vector3(20,16,14)));
            // The smithy retains its whole left wall and the lower lip. Match the upper and lower courses.
            band.Mirror(6,new int[]{6,2,14,6,24,20,52,4},true,-0.58f,0);
            band.Mirror(8,new int[]{6,4,18,4,24,20,52,14,78,6},true,-0.58f,0);
            band.Source(8,80,new Vector3(-6.7736f,2.1881f,-4.8187f),
                new Vector3(0,0,4.8445f),new Vector3(-0.0028f,8.6711f,-0.0002f));
            band.Facing = 1;
            band.Wall(-6.77f,4.58f,-6.77f,12.6f,-0.15f,15.72f,2,2);
            band.Wall(6.19f,4.58f,6.19f,12.6f,-0.15f,15.72f,2,2);
            band.Wall(-6.8f,12.55f,6.25f,12.55f,-0.15f,15.72f,3,2);
            // Continue the stone floor past the exit marker. The ceiling follows the top of the original masonry.
            band.Source(9,24,new Vector3(-1.16626f,-0.0993f,-0.04125f),
                new Vector3(3.9201f,0,0),new Vector3(0,0,4.6644f));
            band.Deck(-6.85f,4.56f,6.25f,12.61f,-0.114f,3,2);
            band.Deck(5.1f,-7.68f,6.32f,4.62f,-0.116f,1,2);
            band.Deck(6.26f,-7.64f,8.94f,-4.78f,-0.118f,1,1);
            band.Facing = -1;
            band.Deck(-9.57f,-18.15f,9,-4.75f,15.54f,4,3);
            band.Deck(-6.87f,-4.82f,6.28f,12.67f,15.52f,3,3);
            return band.Pieces.ToArray();
        }

        // The lava hall has two untextured masks and a fully modelled exit
        // alcove. Keep the arch, the lava, the native door leaves and the path.
        private static Surface[] MagmaCavern(GameScene scene)
        {
            BoundingBox tunnel = new BoundingBox(new Vector3(-106,-2,-134),new Vector3(-82,33,-109));
            MarshBand band = new MarshBand(scene,45,tunnel);
            // Tree 6, faces 39-42 and 49-50. Preserve the step below the masonry.
            band.Source(0,14,MarshPaint.First,new Vector3(18.56488f,5.05635f,-90.09213f),
                new Vector3(0,0,19.91205f),new Vector3(0,13.35989f,0));
            band.Facing = -1;
            band.Wall(-146.189f,2.369f,-146.189f,24.26f,3.892f,35.04f,1,2);
            band.Wall(-147.232f,2.37f,-147.232f,24.26f,-7.99f,3.92f,1,1);
            // Reuse the inside of the exit without the baked black vertex fade.
            RuinLining(scene,band,45,10,new int[]{0,128},
                new Vector3(-146f,8f,-16.6f),new Vector3(.996f),tunnel);

            // Beside the exit, a separate rock recess has the same black
            // vertex fade. Keep its broken masonry silhouette and native UVs.
            RuinLining(scene,band,45,11,new int[]{0,80},
                new Vector3(-146f,0,-1.7f),new Vector3(.993f),
                new BoundingBox(new Vector3(-110,-7,-112),new Vector3(-99,7,-102)));
            // Cover only the exposed underside of the step (tree 6, 37-38).
            band.Source(0,79,MarshPaint.First,new Vector3(-20.32044f,.10061f,-90.09213f),
                new Vector3(1.47754f,0,0),new Vector3(0,4.95574f,0));
            band.Facing = 1;
            band.Deck(-147.235f,2.369f,-146.186f,24.26f,3.892f,1,4);

            // Return the ledge to the rock, keeping the opening recessed.
            band.Source(0,47,MarshPaint.First,new Vector3(-128.84928f,.10061f,-90.09213f),
                new Vector3(2.63067f,0,0),new Vector3(0,4.95574f,0));
            band.Facing = 1;
            band.Wall(-147.22f,2.382f,-152.44f,1.813f,-6.47f,3.932f,2,2);

            // Tree 59, five untiled inner panels of the broken parapet.
            // Retain the irregular ends and open section above the lava.
            band.Wall(66.166f,-7.135f,62.279f,-3.552f,2.188f,8.428f,1,1);
            band.Wall(62.279f,-3.552f,59.072f,-2.508f,2.188f,8.428f,1,1);
            band.Wall(59.072f,-2.508f,56.084f,-2.283f,2.188f,8.428f,1,1);
            band.Wall(56.084f,-2.283f,53.353f,-3.015f,2.188f,8.428f,1,1);
            band.Wall(53.353f,-3.015f,50.878f,-4.704f,2.188f,8.428f,1,1);

            // The same leaning pier occurs three times. Its two rear faces
            // have compressed UVs and zero RGB. Copy the intact shaft between
            // its own corners, following both components of the lean.
            band.Source(44,266,MarshPaint.First,new Vector3(14.20292f,.91355f,-33.38573f),
                new Vector3(1.19352f,.10629f,.01096f),new Vector3(-1.23203f,13.98591f,-1.47290f));
            MagmaPier(band,new Vector3(13.83587f,.68443f,-35.25434f),
                new Vector3(1.99203f,.17741f,.01829f),new Vector3(-.03663f,.20624f,1.989f),
                new Vector3(-1.50685f,17.10576f,-1.80146f));
            MagmaPier(band,new Vector3(16.32708f,.84587f,-89.80422f),
                new Vector3(1.99855f,.02368f,.07231f),new Vector3(-.07274f,.03651f,1.99834f),
                new Vector3(-.19283f,17.26215f,-.32240f));
            MagmaPier(band,new Vector3(-64.30464f,1.20264f,-89.94404f),
                new Vector3(1.99967f,.00378f,.03644f),new Vector3(-.03645f,.01149f,1.99963f),
                new Vector3(-.03079f,17.26593f,-.09981f));
            return band.Pieces.ToArray();
        }

        private static void MagmaPier(MarshBand band, Vector3 foot,
            Vector3 side, Vector3 across, Vector3 rise)
        {
            foot -= .009f * (side + across);
            band.Facing = 1;
            band.Span(foot,1.009f * across,rise,1,1);
            band.Facing = -1;
            band.Span(foot,1.009f * side,rise,1,1);
        }

        private static Surface[] TreasureRoom(GameScene scene)
        {
            MarshBand band = new MarshBand(scene,0,
                new BoundingBox(new Vector3(-23,-1,-46),new Vector3(23,56,12)));
            // Debris first appears 50 m above the target. Three repeats of the unbroken 10.5 m
            // stone course above the 23.43 m cornice keep the descending missiles in view.
            band.Mirror(6,new int[]{0,80},true,0,-21.91f);
            band.Mirror(6,new int[]{0,80},true,0,-32.397f);
            band.Mirror(6,new int[]{0,80},true,0,-42.884f);
            band.Mirror(8,new int[]{0,560},true,0,-41.54f);
            band.Source(6,2,new Vector3(22.2072f,1.5032f,-6.2599f),
                new Vector3(0,0,9.5268f),new Vector3(0,10.5014f,0));
            band.Facing = -1;
            band.Wall(-22.29f,11.46f,22.29f,11.46f,-0.38f,54.89f,5,5);
            band.Facing = 1;
            band.Deck(-22.36f,-44.97f,22.36f,11.53f,54.81f,4,5);
            return band.Pieces.ToArray();
        }
    }
}
