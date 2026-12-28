using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
        // Houses on the riverfront and behind the market share a missing rear elevation.
        // The opposite facade of the first one has intact windows and braces.
        private static void SquareHouse(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode house, float yaw, float x, float y, float z)
        {
            SquareHouse(pieces,house,Matrix.CreateTranslation(x,y,z) *
                Matrix.CreateRotationY(MathHelper.ToRadians(yaw)));
        }

        private static void SquareHouse(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode house, Matrix place)
        {
            Matrix local = Matrix.CreateRotationY(MathHelper.ToRadians(-30f));
            Vector3 p = Vector3.Transform(new Vector3(111.894f,3.06f,-72.30f),place);
            Vector3 half = new Vector3(6.43f,4.95f,3.85f);
            BoundingBox box = new BoundingBox(p-half,p+half);
            // The rear corner posts, roof, gables and upper cornice are
            // already present. Reflect only the missing bays between them.
            int[] face = {1891,48,2177,105,2307,51,2424,15,2623,21,2655,9,2682,3};
            pieces.Add(new Surface(house,face,local * Matrix.CreateScale(1,1,-1) *
                Matrix.CreateTranslation(0,0,-137.361f) * place,box,true));
            // The upper storey projects 64 cm over the ground floor. Return
            // the underside of its own beam to the lower wall at eye level.
            int[] underside = {2311,1,2315,2,2333,2,2659,1};
            pieces.Add(new Surface(house,underside,local * Matrix.CreateTranslation(0,-.013f,64.5587f) *
                Matrix.CreateScale(1,1,-2) * Matrix.CreateTranslation(0,0,-72.635f) * place,box,true));
        }

        private static Surface[] SquareShell(GameScene scene)
        {
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            BiTreeRootNode house = (BiTreeRootNode)scene.Model.Trees[27];
            // From the hidden stair one sees two open rear bays in line.
            // Node 33 is handed the other way and its eaves are shallower.
            Matrix foot = Matrix.CreateTranslation(-111.89381f,1.43732f,68.6804f);
            SquareHouse(pieces,house,foot * Matrix.CreateScale(-1,1,.95f) *
                Matrix.CreateTranslation(164.82129f,-1.29546f,-154.18445f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(9.0164f)));
            // Node 13 is 0.69 m taller. Keep its front door and fire exposed.
            SquareHouse(pieces,house,foot * Matrix.CreateScale(1,1.077f,1) *
                Matrix.CreateTranslation(156.92755f,-1.32189f,-150.75252f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(6.2102f)));
            SquareHouse(pieces,house,30f,0,0,0);
            SquareHouse(pieces,house,15f,6.60977f,0,-32.76328f);
            SquareHouse(pieces,house,15f,85.02153f,0,-8.07952f);
            SquareHouse(pieces,house,-.6773f,27.62982f,-.24825f,-70.29708f);
            return pieces.ToArray();
        }

    }
}
