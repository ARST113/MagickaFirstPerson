using System; using Microsoft.Xna.Framework; using System.Reflection; using PolygonHead.ParticleEffects; internal static class BeamScale { private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;            internal static bool Matches(ContinuousEmitter emitter, int index)
            {
                Type type = typeof(ContinuousEmitter);
                if ((bool)type.GetField("mAlphaBlended", Hidden).GetValue(emitter) ||
                    (bool)type.GetField("mHSV", Hidden).GetValue(emitter) ||
                    (byte)type.GetField("mParticle", Hidden).GetValue(emitter) !=
                    (index == 0 ? 139 : index == 1 ? 201 : 128)) return false;
                foreach (string key in new string[] { "mColorAMin", "mColorAMax" })
                {
                    KeyedValue[] keys = type.GetField(key, Hidden).GetValue(emitter) as KeyedValue[];
                    if (keys == null || keys.Length != 1 || keys[0].Value != 1f) return false;
                }
                return true;
            }

            internal static float Gain(float distance)
            {
                return MathHelper.SmoothStep(.14f, 1f, MathHelper.Clamp((distance - .85f) / 1.15f, 0f, 1f));
            }

}
