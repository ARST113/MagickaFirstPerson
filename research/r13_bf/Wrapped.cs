using System; using Magicka.Levels; using Microsoft.Xna.Framework; using PolygonHead; using PolygonHead.Models; namespace MagickaFirstPerson { internal sealed partial class CastleDungeon {
        // bf_s4BF. Keep the two scripted approaches open. The ten capitals,
        // back gable and floor edges survive the original overhead cutaway.
        private sealed class WarlordHall
        {
            private readonly GameScene scene;
            private readonly System.Collections.Generic.List<Surface> pieces =
                new System.Collections.Generic.List<Surface>();
            internal WarlordHall(GameScene scene) { this.scene = scene; }

            private void Add(int node, int first, int count, Matrix transform,
                Vector3 center, Vector3 half)
            {
                half += new Vector3(.045f);
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[node],
                    new int[]{first,count},transform,new BoundingBox(center-half,center+half),true));
            }

            // stonetile00, the same material as the inner face of the gate.
            // Two untinted triangles immediately in front of the wooden floor.
            private void Tile(Vector3 p, Vector3 u, Vector3 v, bool roof, bool reverse)
            {
                Matrix fit = Matrix.Identity;
                fit.Right = u / 11.17101f;
                fit.Backward = ((reverse ? -v : v) + fit.Right*.01030f) / 2.94622f;
                Vector3 normal = Vector3.Normalize(Vector3.Cross(v,u));
                fit.Up = (normal.Y > 0) == roof ? -normal : normal;
                fit.Translation = reverse ? p+v : p;
                Vector3 half = Vector3.Max(u,-u)*.5f + Vector3.Max(v,-v)*.5f;
                Add(1,60,2,Matrix.CreateTranslation(10.97677f,0,23.31920f)*fit,
                    p+(u+v)*.5f,half);
            }

            // wall_cracked01 beside the throne gate. Keep its slight UV skew,
            // mirror adjacent bays and give each copy an inward normal.
            private void Stone(Vector3 p, Vector3 length, Vector3 rise, Vector3 normal,
                bool flip, bool invert, bool half)
            {
                Matrix fit = Matrix.Identity;
                fit.Up = (invert ? -rise : rise) / 5.87151f;
                fit.Right = ((flip ? -length : length)-fit.Up*.00210f) / 9.49730f;
                fit.Backward = normal;
                fit.Translation = p + (flip ? length : Vector3.Zero) + (invert ? rise : Vector3.Zero);
                Vector3 extent = Vector3.Max(length,-length)*.5f + Vector3.Max(rise,-rise)*.5f;
                Add(23,18,half ? 1 : 2,Matrix.CreateTranslation(-2.17879f,-.68708f,51.15479f)*fit,
                    p+(length+rise)*.5f,extent);
            }

            private void Bays(float x, float z, float endX, float endZ,
                float bottom, float top, int across, int high)
            {
                Vector3 side = new Vector3(endX-x,0,endZ-z);
                Vector3 edge = Vector3.Normalize(side)*.006f;
                Vector3 along = (side+edge*2) / across;
                Vector3 up = new Vector3(0,(top-bottom)/high,0);
                Vector3 normal = Vector3.Normalize(Vector3.Cross(up,along));
                for (int i=0; i<across; ++i)
                    for (int j=0; j<high; ++j)
                        Stone(new Vector3(x,bottom,z)-edge+along*i+up*j,along,up,normal,
                            (i&1)!=0,(j&1)!=0,false);
            }

            private void Shoulder(float x, float z, float endX, float endZ)
            {
                Vector3 along = new Vector3(endX-x,0,endZ-z);
                Vector3 normal = Vector3.Normalize(Vector3.Cross(Vector3.Up,along));
                if (normal.Z < 0) normal = -normal;
                Stone(new Vector3(x,12.925f,z),along,new Vector3(0,-6.415f,0),normal,
                    false,false,true);
            }

            internal Surface[] Build()
            {
                // Node 23 has a 2.38 m ridge at Y=14.77, falling to 12.94
                // at X=+/-11.81. Continue its pitch over the two rows of
                // columns (highest outer capital at Y=11.59).
                const float rear = -51.23f, far = 43.62f, bay = (far-rear)/22;
                for (int i=0; i<22; ++i)
                {
                    float z = rear+bay*i;
                    Vector3 run = new Vector3(0,0,bay);
                    bool flip = (i&1)!=0;
                    Tile(new Vector3(-1.19f,14.70f,z),new Vector3(-16.8f,-2.90f,0),run,true,flip);
                    Tile(new Vector3(1.19f,14.70f,z),new Vector3(16.8f,-2.90f,0),run,true,flip);
                    if (!flip) Tile(new Vector3(-1.20f,14.70f,z),run*2,new Vector3(2.40f,0,0),true,false);
                }
                // Restore just the missing upper triangle at each chamfer.
                Shoulder(-12.51893f,-28.35331f,-17.57020f,-23.31805f);
                Shoulder(12.49107f,-28.25435f,16.91847f,-23.37428f);
                Bays(-17.57020f,-23.31805f,-17.62679f,5.996f,6.50f,12.25f,3,1);
                Bays(16.95274f,5.996f,16.91847f,-23.37428f,6.50f,12.25f,3,1);

                // The bases at the change in width stop up to 13 mm above
                // the floor. Turn down their own bottom faces behind the lip.
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[4],
                    new int[]{4,4,26,2,30,2},Matrix.CreateScale(1.0001f,-.05f,1) *
                    Matrix.CreateTranslation(0,.019f,0),new BoundingBox(
                    new Vector3(-17.4f,-.04f,-44.1f),new Vector3(16.75f,.04f,-23.25f)),true));

                // Follow the floor of node 1. The king continues past the
                // navmesh and original floor to Z=41.2875 during the cutscene.
                Bays(-17.80f,5.51f,-6.78f,13.18f,-.04f,14f,1,2);
                Bays(-6.80f,13.12f,-6.80f,43.57f,-.04f,14f,3,2);
                Bays(-6.84f,43.52f,6.84f,43.52f,-.04f,14.82f,1,2);
                Bays(6.80f,43.57f,6.80f,13.12f,-.04f,14f,3,2);
                Bays(6.78f,13.18f,16.97f,5.59f,-.04f,14f,1,2);
                for (int i=0; i<3; ++i)
                    Tile(new Vector3(-6.85f,-.009f,32.72f+i*3.65f),
                        new Vector3(13.70f,0,0),new Vector3(0,0,3.65f),false,(i&1)!=0);

                // move_end is at Z=-59.2102. Reflect the original pitched
                // tunnel and continue it once more beyond the -59.68 nav edge.
                for (int i=0; i<2; ++i)
                {
                    Matrix m = i==0 ? Matrix.CreateScale(1,1,-1) *
                        Matrix.CreateTranslation(0,0,-110.26948f) :
                        Matrix.CreateTranslation(0,0,-8.70324f);
                    Add(2,14,8,m,new Vector3(.12f,4.46f,-57.31055f-4.35162f*i),
                        new Vector3(1.79f,3.78f,2.18f));
                }
                Tile(new Vector3(-1.72f,1.067f,-63.84f),new Vector3(0,0,8.48f),
                    new Vector3(3.67f,0,0),false,false);
                Bays(1.95f,-63.76f,-1.72f,-63.76f,.65f,8.30f,1,1);
                return pieces.ToArray();
            }
        }


}}
