using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
        // md_s5s. Follow the axis of trigger_goback from the fridge to
        // the passage. The low bank of rock ends well below the high wall.
        // Fold the high wall's cliff03 / stone01 strip over the two banks.
        // Both wings extend through the ridge so their open edges stay buried.
        private static Surface[] MountainVault(GameScene scene)
        {
            BiTreeRootNode cliff = (BiTreeRootNode)scene.Model.Trees[1];
            int[] rock = {92,77,211,62};
            Matrix axis = Matrix.CreateRotationY(.5378122f);
            Matrix into = Matrix.CreateTranslation(-2.2545f,0,23.4698f) * axis;
            Matrix back = Matrix.Transpose(axis) * Matrix.CreateTranslation(2.2545f,0,-23.4698f);
            // Remove the long diagonal drift of the donor, keeping its relief.
            Matrix align = Matrix.Identity;
            align.M13 = -.145f;
            align.M43 = 3.33f;
            Matrix stone = into * align;
            Matrix span = stone * Matrix.CreateScale(2.35f,1,1) * Matrix.CreateTranslation(33.5f,0,0);
            return new Surface[]{
                new Surface(cliff,rock,span * new Matrix(
                    1,0,0,0, 0,.22f,1.56f,0, 0,-1.10f,0,0, 0,8.85f,-16.5f,1) * back,
                    new BoundingBox(new Vector3(-48,7,-59),new Vector3(22,15,-6))).WithoutVertexTint(),
                new Surface(cliff,rock,span * new Matrix(
                    1,0,-.12f,0, 0,-.55f,1.29f,0, 0,-1.04f,-.32f,0, 0,16.95f,-4.1f,1) * back,
                    new BoundingBox(new Vector3(-55,7,-44),new Vector3(17,17,-1))).WithoutVertexTint(),
                // Follow the receding low ledge until it meets the vault.
                new Surface(cliff,rock,span * new Matrix(
                    1,0,-.323f,0, 0,.88f,-.227f,0, 0,0,-.78f,0, 0,1.7f,9.40f,1) * back,
                    new BoundingBox(new Vector3(-56,2,-30),new Vector3(15,17,-12))).WithoutVertexTint(),
                // The native tunnel stops just beyond the shafts of light.
                // Turn the rock there, past both trigger_goback and exit.
                new Surface(cliff,rock,stone * new Matrix(
                    -.094f,0,1.17f,0, 0,1.15f,0,0, -.68f,0,0,0, 5.96f,-2.85f,24.57f,1) * back,
                    new BoundingBox(new Vector3(-1,-2,-35),new Vector3(21,17,-5))).WithoutVertexTint()
            };
        }

    }
}
