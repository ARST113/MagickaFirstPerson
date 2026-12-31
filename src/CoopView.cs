using System;
using System.Reflection;
using Magicka.GameLogic;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.CharacterStates;
using Magicka.GameLogic.GameStates;
using Magicka.GameLogic.Spells;
using Magicka.Network;
using Microsoft.Xna.Framework;
using Game = Magicka.Game;

namespace MagickaFirstPerson
{
    // One keyboard view per process. A lobby slot, player colour, or Player.Local
    // can all refer to somebody else when joining a host or changing controllers.
    public static partial class RuntimeHooks
    {
        private static readonly PropertyInfo ViewController = typeof(Player).GetProperty(
            "Controller", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        private static bool OwnsView(Avatar actor)
        {
            if (actor == null || !Object.ReferenceEquals(actor,sAvatar)) return false;
            Player player = actor.Player;
            return player != null && !player.IsNetworkGamer && player.Playing &&
                Object.ReferenceEquals(player.Avatar,actor);
        }

        // All generated keystrokes still go through KeyboardMouseController and
        // the game's normal cast/queue checks. Never drive a pad or a network gamer.
        private static bool LocalRecipes(Avatar actor)
        {
            if (!OwnsView(actor) || actor.Dead || actor.PlayState == null) return false;
            return SpireView.Local() || Cooperative(actor.PlayState);
        }

        private static bool Cooperative(PlayState state)
        {
            if (state == null || state.GameType == GameType.Versus) return false;
            NetworkState mode = SpireView.Mode();
            return mode == NetworkState.Client || mode == NetworkState.Server ||
                (mode == NetworkState.Offline && Game.Instance.PlayerCount > 1);
        }

        // The stock update carries one heading and a movement magnitude.
        // A receiving copy reconstructs a walking vector from those two values.
        // Use the navmesh-adjusted heading while travelling, then return to the
        // reticle for actions. The camera and spell input always retain look yaw.
        private static Vector3 BodyFacing(Avatar actor, Vector3 movement, Vector3 forward)
        {
            if (!OwnsView(actor) || !Cooperative(actor.PlayState)) return forward;
            bool walking = actor.CurrentState is IdleState || actor.CurrentState is MoveState;
            // A held button outlives the animation, e.g. after a single slash.
            // Restore the walk heading as soon as the game resumes walking.
            bool aiming = actor.Attacking || actor.CastType != CastType.None ||
                actor.CurrentSpell != null || actor.IsBlocking || actor.IsFocused;
            return CoopPose.Facing(movement,forward,walking,aiming);
        }
    }

    internal static class CoopPose
    {
        internal static Vector3 Facing(Vector3 movement, Vector3 look, bool walking, bool aiming)
        {
            float length2 = movement.X * movement.X + movement.Z * movement.Z;
            if (!walking || aiming || !(length2 > .0001f)) return look;
            float inverse = 1f / (float)Math.Sqrt(length2);
            return new Vector3(movement.X * inverse,0f,movement.Z * inverse);
        }
    }
}
