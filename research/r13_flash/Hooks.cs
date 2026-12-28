// Magicka 1.10.4.2, .NET Framework 2.0 / XNA 3.1.
// This file contains only original mod code. The user's own Magicka.exe is
// instrumented by the separate installer; no game code is redistributed.
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using JigLibX.Geometry;
using Magicka;
using Magicka.GameLogic;
using Magicka.GameLogic.Controls;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.GameStates;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using PolygonHead;
using PolygonHead.ParticleEffects;
using Game = Magicka.Game;
using GameItem = Magicka.GameLogic.Entities.Items.Item;

namespace MagickaFirstPerson
{
public static class RuntimeHooks {
    private static Avatar sAvatar;
    private static PolygonHead.Camera sSavedCamera;
    private static bool RenderActive, sDrawActive, sRemapped;
    private static void LogError(Exception e) {}
    public static void AimMissile(ISpellCaster caster, Magicka.GameLogic.Spells.CastType type, Vector3 source, ref Vector3 velocity, ref Magicka.GameLogic.Spells.Spell spell, float splash, Magicka.Network.NetworkState mode) {}        public static void IceVolleyVisual(MissileEntity missile, int count,
            Magicka.Network.NetworkState mode)
        {
            if (missile == null || count < 3 || count > 15 || count % 3 != 0 ||
                mode != Magicka.Network.NetworkState.Offline || !RenderActive ||
                !sRemapped || !sDrawActive || sSavedCamera == null || sAvatar == null ||
                !Object.ReferenceEquals(missile.Owner, sAvatar) || sAvatar.Dead ||
                sAvatar.CastType != Magicka.GameLogic.Spells.CastType.Force) return;
            try
            {
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                if (state == null || !state.Initialized || state.IsPaused || state.IsInCutscene ||
                    !Object.ReferenceEquals(state, sAvatar.PlayState)) return;
                int local = 0;
                foreach (Player p in Game.Instance.Players)
                {
                    if (p == null || !p.Playing) continue;
                    if (!Object.ReferenceEquals(p.Avatar, sAvatar)) return;
                    ++local;
                }
                if (local == 1) IceTrail.Bind(missile, count);
            }
            catch (Exception error) { LogError(error); }
        }

        private static class IceTrail
        {
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            private static readonly FieldInfo refs = typeof(MissileEntity).GetField("mEffectReferences", Hidden);
            private static readonly FieldInfo effects = typeof(Magicka.Graphics.EffectManager).GetField("mEffects", Hidden);
            private static readonly FieldInfo emitters = typeof(VisualEffect).GetField("mEmitters", Hidden);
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

            internal static void Bind(MissileEntity missile, int count)
            {
                if (refs == null || effects == null || emitters == null) return;
                int hash = Defines.PROJECTILE_TRAIL_SMALL[8]; // ice
                var ids = refs.GetValue(missile) as System.Collections.Generic.Dictionary<int, Magicka.Graphics.VisualEffectReference>;
                Magicka.Graphics.VisualEffectReference id;
                if (ids == null || !ids.TryGetValue(hash, out id) || id.ID < 0 || id.Hash == 0) return;
                Magicka.Graphics.EffectManager manager = Magicka.Graphics.EffectManager.Instance;
                VisualEffect[] pool = effects.GetValue(manager) as VisualEffect[];
                VisualEffect template;
                if (pool == null || id.ID >= pool.Length || !manager.IsActive(ref id) ||
                    !manager.TryGetEffect(hash, out template) ||
                    !Object.ReferenceEquals(template.Emitters, pool[id.ID].Emitters)) return;
                ParticleEmitterCollection local = Scale(template.Emitters, count);
                if (local == null) return;
                object copy = pool[id.ID];
                emitters.SetValue(copy, local);
                if (manager.IsActive(ref id)) pool[id.ID] = (VisualEffect)copy;
            }
        }

}}
