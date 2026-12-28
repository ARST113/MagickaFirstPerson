using System; using Microsoft.Xna.Framework; internal static class Dream {        internal static bool DreamHeading(Vector3 eye, Vector3[] possible, float yaw,
            float pitch, out float heading)
        {
            heading = yaw;
            if (possible == null || possible.Length != 4) return false;
            Vector3 center = Vector3.Zero;
            for (int i = 0; i < 4; ++i) center += possible[i] - eye;
            center.Y = 0f;
            if (!(center.LengthSquared() > 16f)) return false;
            center.Normalize();
            for (int i = 0; i < 4; ++i)
            {
                Vector3 v = possible[i] - eye;
                v.Y = 0f;
                if (!(v.LengthSquared() > 4f && Vector3.Dot(v, center) > .9063f * v.Length()))
                    return false; // every possible spawn must be within 25 degrees
            }
            float target = (float)Math.Atan2(center.X, center.Z);
            if (Math.Abs(MathHelper.WrapAngle(target - yaw)) <= MathHelper.ToRadians(30f) &&
                Math.Abs(pitch) <= MathHelper.ToRadians(20f)) return false;
            heading = target;
            return true;
        }

        }
