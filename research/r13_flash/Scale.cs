using System; using System.Reflection; using PolygonHead.ParticleEffects;        internal static class IceTrail
        {
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;



            private static readonly MethodInfo clone = typeof(object).GetMethod("MemberwiseClone", Hidden);
            private static ParticleEmitterCollection original, scaled;
            private static int volley;

            // V1 emitters read AlphaMin/Max into Color.W, including the
            // non-HSV pulse. Never edit shared keyed arrays or the template.
            internal static ParticleEmitterCollection Scale(ParticleEmitterCollection source, int count)
            {
                if (source == null || source.Count != 3 || count < 3 || count > 15 || count % 3 != 0)
                    return null;
                if (Object.ReferenceEquals(original, source) && volley == count) return scaled;
                ParticleEmitterCollection result = new ParticleEmitterCollection();
                float gain = 1.5f / count;
                for (int i = 0; i < 3; ++i)
                {
                    Type type = i == 0 ? typeof(ContinuousEmitter) : typeof(PulseEmitter);
                    if (source[i] == null || source[i].GetType() != type ||
                        (bool)type.GetField("mAlphaBlended", Hidden).GetValue(source[i]) ||
                        (byte)type.GetField("mParticle", Hidden).GetValue(source[i]) != (i == 0 ? 194 : i == 1 ? 26 : 25) ||
                        (i == 0 && !(bool)type.GetField("mHSV", Hidden).GetValue(source[i]))) return null;
                    object copy = clone.Invoke(source[i], null);
                    foreach (string key in new string[] { "mAlphaMin", "mAlphaMax" })
                    {
                        FieldInfo field = type.GetField(key, Hidden);
                        if (i == 0)
                        {
                            KeyedValue[] keys = (KeyedValue[])((KeyedValue[])field.GetValue(copy)).Clone();
                            for (int j = 0; j < keys.Length; ++j) keys[j].Value *= gain;
                            field.SetValue(copy, keys);
                        }
                        else field.SetValue(copy, (float)field.GetValue(copy) * gain);
                    }
                    result.Add((IParticleEmitter)copy);
                }
                original = source;
                volley = count;
                return scaled = result;
            }

}
