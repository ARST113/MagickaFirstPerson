using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FirstPersonMod.Research.Hands
{
    // Camera-only outer sleeve. Its upper lip sits over the glove's wrist.
    // The lower edge hangs free, independently of weapon roll and finger curl.
    internal sealed class RobeSleeve : ArmMesh
    {
        internal const int Sides = 64;
        internal sealed class Shape
        {
            internal readonly List<VertexPositionColor> V = new List<VertexPositionColor>();
            internal readonly List<short> I = new List<short>();
            private readonly float side;

            // Sweep from the recessed lining, around the rolled hem, then
            // back to the elbow. Keeping a continuous face at the opening
            // lets it show its inside even at the end of a reaching cast.
            private void Ring(float along, float radius, float fall, float fold,
                Vector3 tint, float edge, float chevron)
            {
                int start = V.Count;
                for (int k = 0; k < Sides; ++k)
                {
                    float a = k*MathHelper.TwoPi/Sides;
                    float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                    float low = (1f-s)*.5f;
                    float ridge = (float)Math.Sin(7*a+.8f+along*6);
                    float valley = (float)Math.Cos(4*a-.6f-along*4);
                    float drape = .55f*ridge+.45f*valley;
                    float r = radius+fold*drape;
                    float z = along + chevron*(1f-Math.Abs((k%8)-4)*.5f)
                        + .006f*ridge + .019f*low*(1f-along);
                    float elbow = Math.Max(0f,along-.54f);
                    Vector3 p = new Vector3(c*r*side, s*r-fall*low*low-.16f*elbow*elbow,z);
                    float lit = MathHelper.Clamp(.62f+.33f*s-.12f*c*side
                        + .17f*drape + .045f*valley*ridge, .23f,1.08f);
                    Vector3 color = tint*(lit*edge);
                    V.Add(new VertexPositionColor(p,new Color(Vector3.Clamp(color,Vector3.Zero,Vector3.One))));
                    if (start == 0) continue;
                    short v = (short)(start+k), w = (short)(start+(k+1)%Sides);
                    I.Add((short)(v-Sides)); I.Add(v); I.Add(w);
                    I.Add((short)(v-Sides)); I.Add(w); I.Add((short)(w-Sides));
                }
            }

            internal Shape(bool left, Vector3 dye)
            {
                side = left ? -1f : 1f;
                // Leave headroom for the game's bright, saturated robe dyes.
                Vector3 cloth = new Vector3(.087f,.077f,.105f)+.63f*dye;
                Vector3 lining = .34f*cloth+new Vector3(.045f,.017f,.028f);
                Vector3 gold = new Vector3(.92f,.60f,.235f);
                Vector3 braid = new Vector3(.37f,.155f,.078f)+cloth*.17f;
                Ring(.055f,.036f,.013f,.001f,lining,.55f,0);
                Ring(.043f,.078f,.044f,.004f,lining,.74f,0);
                Ring(.013f,.108f,.096f,.007f,lining,.95f,0);
                Ring(.010f,.115f,.098f,.007f,braid,.86f,0);
                Ring(.013f,.120f,.100f,.007f,gold,1.18f,0);
                Ring(.021f,.121f,.100f,.007f,gold,.90f,0);
                Ring(.024f,.119f,.100f,.007f,braid,.78f,0);
                Ring(.032f,.117f,.098f,.007f,braid,1f,0);
                Ring(.045f,.117f,.096f,.008f,braid,.9f,.009f);
                Ring(.049f,.119f,.096f,.008f,gold,1.12f,.009f);
                Ring(.053f,.118f,.095f,.008f,gold,.95f,.009f);
                Ring(.057f,.115f,.095f,.008f,braid,.85f,.009f);
                Ring(.071f,.114f,.092f,.009f,braid,.86f,0);
                Ring(.075f,.116f,.091f,.009f,gold,1.15f,0);
                Ring(.081f,.115f,.091f,.009f,gold,.87f,0);
                Ring(.084f,.112f,.090f,.009f,lining,1f,0);
                Ring(.096f,.112f,.089f,.010f,cloth,.86f,0);
                Ring(.14f,.108f,.079f,.012f,cloth,1.05f,0);
                Ring(.205f,.098f,.061f,.015f,cloth,1f,0);
                Ring(.27f,.094f,.052f,.015f,cloth,.82f,0);
                Ring(.31f,.101f,.049f,.013f,cloth,1f,0);
                Ring(.36f,.096f,.041f,.011f,cloth,.83f,0);
                Ring(.45f,.100f,.033f,.009f,cloth,1f,0);
                Ring(.62f,.108f,.022f,.008f,cloth,.95f,0);
                Ring(1f,.119f,.018f,.006f,cloth,.8f,0);
                // At the high backhand the elbow can point away from the
                // eye. Continue beyond the frustum without stretching the
                // embroidery or pulling the opening off the wrist.
                Ring(1.46f,.129f,.015f,.005f,cloth,.76f,0);
                Ring(3.82f,.141f,.014f,.004f,cloth,.72f,0);
            }
        }

        internal RobeSleeve(GraphicsDevice device, bool left, Vector3 tint)
        {
            Shape mesh = new Shape(left,tint);
            Upload(device,mesh.V,mesh.I);
        }

        // The elbow can extend beyond the viewport during reach. Keep the
        // fingers rigid and the wrist inside the lining at every arm length.
        internal static Matrix OpenHandFrame(Matrix cuff, Vector3 wrist, bool left)
        {
            cuff.Backward = Vector3.Normalize(cuff.Backward);
            cuff.Translation = wrist;
            return Matrix.CreateRotationZ(left ? -.72f : .72f) *
                Matrix.CreateRotationX(-.34f) * cuff;
        }

        // FitSleeve already positions the elbow below the viewport. Only
        // stretch length, preserving the width and gravity of the folds.
        internal static Matrix Frame(Matrix fabric, Vector3 wrist, Vector3 shoulder)
        {
            return Frame(fabric,wrist,shoulder,false);
        }

        internal static Matrix Frame(Matrix fabric, Vector3 wrist, Vector3 shoulder, bool pistol)
        {
            Vector3 p = Vector3.Transform(wrist,fabric);
            Vector3 axis = Vector3.TransformNormal(shoulder-wrist,fabric);
            float length = axis.Length();
            if (!(length > .001f)) return Matrix.CreateTranslation(p);
            axis /= length;
            Vector3 lateral = Vector3.Cross(Vector3.Up,axis);
            if (lateral.LengthSquared() < .0001f) lateral = Vector3.Right;
            else lateral.Normalize();
            Matrix frame = Matrix.Identity;
            frame.Right = lateral;
            frame.Up = Vector3.Cross(axis,lateral);
            frame.Backward = axis*Math.Max(.75f,length+.12f);
            frame.Translation = p + axis*(pistol ? .037f : .018f);
            return frame;
        }
    }
}
