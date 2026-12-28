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
    private static bool RenderActive, sDrawActive, sRemapped, sCaptureMouse, sHaveYaw; private static float sYaw, sPitch;
    private static void LogError(Exception e) {}        internal static bool DreamHeading(Vector3 eye, Vector3[] possible, float yaw,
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

        public static void DreamArrival(Avatar player, int venue, Array possible,
            Magicka.Network.NetworkState mode)
        {
            if (mode != Magicka.Network.NetworkState.Offline || player == null ||
                !Object.ReferenceEquals(player, sAvatar) || !sRemapped || !sDrawActive ||
                !RenderActive || !sCaptureMouse || !sHaveYaw || player.Dead || !Game.Instance.Focused)
                return;
            try
            {
                PlayState state = player.PlayState;
                int[,] ids = possible as int[,];
                if (state == null || !state.Initialized || state.IsPaused || state.IsInCutscene ||
                    state.Level == null || state.Level.CurrentScene == null ||
                    !String.Equals(state.Level.CurrentScene.Name, "ew_s4", StringComparison.OrdinalIgnoreCase) ||
                    ids == null || ids.GetLength(1) != 4 || venue < 1 || venue >= ids.GetLength(0)) return;
                int active = 0;
                foreach (Player p in Game.Instance.Players)
                    if (p != null && p.Playing) ++active;
                if (active != 1) return;
                Vector3[] points = new Vector3[4];
                for (int i = 0; i < 4; ++i)
                {
                    Matrix pose;
                    if (!state.Level.CurrentScene.TryGetLocator(ids[venue,i], out pose)) return;
                    points[i] = pose.Translation;
                }
                float heading;
                if (!DreamHeading(player.Position, points, sYaw, sPitch, out heading)) return;
                sYaw = heading;
                sPitch = -.08f;
            }
            catch (Exception error) { LogError(error); }
        }

}}
