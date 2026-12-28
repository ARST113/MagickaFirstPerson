using Microsoft.Xna.Framework;namespace MagickaFirstPerson { internal class SkyBackground {internal static bool ShouldDraw(bool fps, bool indoors, bool authoredSky)
        {
            return fps && !indoors && !authoredSky;
        }

        internal static Vector3 ScreenRay(float u, float v, Matrix view, Matrix projection)
        {
            Matrix inverse = Matrix.Invert(view * projection);
            Vector4 far = Vector4.Transform(new Vector4(u*2-1,1-v*2,1,1), inverse);
            Matrix world = Matrix.Invert(view);
            return Vector3.Normalize(new Vector3(far.X/far.W,far.Y/far.W,far.Z/far.W)-world.Translation);
        }

        }}
