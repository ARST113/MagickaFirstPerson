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
    public static void AimMissile(ISpellCaster caster, Magicka.GameLogic.Spells.CastType type, Vector3 source, ref Vector3 velocity, ref Magicka.GameLogic.Spells.Spell spell, float splash, Magicka.Network.NetworkState mode) {}        public static void NearArcaneVisual(ISpellCaster caster, int hash,
            Magicka.Graphics.VisualEffectReference id, Magicka.Network.NetworkState mode)
        {
            if (mode != Magicka.Network.NetworkState.Offline || !(caster is Magicka.GameLogic.Entities.Character) ||
                caster is Avatar || id.ID < 0 || id.Hash == 0 || !RenderActive ||
                !sRemapped || !sDrawActive || sAvatar == null || sSavedCamera == null) return;
            try
            {
                int local = 0;
                foreach (Player player in Game.Instance.Players)
                {
                    if (player == null || !player.Playing) continue;
                    if (!Object.ReferenceEquals(player.Avatar, sAvatar)) return;
                    ++local;
                }
                if (local != 1) return;
                Magicka.Graphics.EffectManager manager = Magicka.Graphics.EffectManager.Instance;
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                VisualEffect[] pool = (VisualEffect[])manager.GetType().GetField("mEffects", hidden).GetValue(manager);
                VisualEffect template;
                if (id.ID >= pool.Length || !manager.IsActive(ref id) ||
                    !manager.TryGetEffect(hash, out template) || template.Emitters == null ||
                    template.Emitters.Count != 3 || !Object.ReferenceEquals(template.Emitters, pool[id.ID].Emitters)) return;
                ParticleEmitterCollection localHit = new ParticleEmitterCollection();
                for (int i = 0; i < 3; ++i)
                {
                    ContinuousEmitter normal = template.Emitters[i] as ContinuousEmitter;
                    if (normal == null || !ArcaneImpact.Matches(normal, i)) return;
                    localHit.Add(new ArcaneImpact(normal, sAvatar));
                }
                object copy = pool[id.ID];
                typeof(VisualEffect).GetField("mEmitters", hidden).SetValue(copy, localHit);
                if (manager.IsActive(ref id)) pool[id.ID] = (VisualEffect)copy;
            }
            catch (Exception error) { LogError(error); }
        }

        private sealed class ArcaneImpact : IParticleEmitter
        {
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            private readonly WeakReference viewer;
            private readonly ContinuousEmitter normal, close;
            private readonly KeyedValue[] min, max;

            internal static bool Matches(ContinuousEmitter emitter, int index)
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

            internal ArcaneImpact(ContinuousEmitter emitter, Avatar player)
            {
                viewer = new WeakReference(player);
                normal = emitter;
                close = (ContinuousEmitter)typeof(object).GetMethod("MemberwiseClone", Hidden).Invoke(normal, null);
                min = Copy("mColorAMin");
                max = Copy("mColorAMax");
            }

            private KeyedValue[] Copy(string key)
            {
                FieldInfo field = typeof(ContinuousEmitter).GetField(key, Hidden);
                KeyedValue[] keys = (KeyedValue[])((KeyedValue[])field.GetValue(normal)).Clone();
                field.SetValue(close, keys);
                return keys;
            }

            internal static float Gain(float distance)
            {
                return MathHelper.SmoothStep(.14f, 1f, MathHelper.Clamp((distance - .85f) / 1.15f, 0f, 1f));
            }

            public void Update(float dt, float prev, float now, float time, float last, ref Matrix pose, ref Matrix oldPose)
            {
                ContinuousEmitter emitter = normal;
                if (RenderActive && sRemapped && sDrawActive && sSavedCamera != null &&
                    sAvatar != null && !sAvatar.Dead && Object.ReferenceEquals(viewer.Target, sAvatar) &&
                    sAvatar.PlayState != null && !sAvatar.PlayState.IsInCutscene && !sAvatar.PlayState.IsPaused)
                {
                    float d = Vector3.Distance(pose.Translation, sSavedCamera.Position);
                    if (d < 2f)
                    {
                        min[0].Value = max[0].Value = Gain(d);
                        emitter = close;
                    }
                }
                emitter.Update(dt, prev, now, time, last, ref pose, ref oldPose);
            }
        }

}}
