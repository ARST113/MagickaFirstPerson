using System.Reflection;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.CharacterStates;
using Microsoft.Xna.Framework;

namespace MagickaFirstPerson
{
    // A physical FPS hop cannot use the NPC JumpState/LandState animation
    // chain: player robes may lack move_jump_end, leaving AllowMove false.
    // This state is updated by Character itself, even if FPS is switched off
    // during flight. Only native physical touchdown finishes the hop.
    public sealed class FirstPersonJumpState : BaseState
    {
        private static readonly FirstPersonJumpState sInstance = new FirstPersonJumpState();
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly PropertyInfo sBody = typeof(Character).GetProperty("CharacterBody", Flags);
        private static readonly PropertyInfo sGround = sBody.PropertyType.GetProperty("IsTouchingGround", Flags);
        private static readonly PropertyInfo sJumping = sBody.PropertyType.GetProperty("IsJumping", Flags);
        private static readonly PropertyInfo sMovement = sBody.PropertyType.GetProperty("Movement", Flags);
        private static readonly PropertyInfo sAllowMove = sBody.PropertyType.GetProperty("AllowMove", Flags);
        private static readonly PropertyInfo sAllowRotate = sBody.PropertyType.GetProperty("AllowRotate", Flags);
        public static FirstPersonJumpState Instance { get { return sInstance; } }

        public override void OnEnter(Character owner)
        {
            object body = sBody.GetValue(owner, null);
            sAllowMove.SetValue(body, false, null);
            sAllowRotate.SetValue(body, true, null);
        }

        public override BaseState Update(Character owner, float deltaSeconds)
        {
            BaseState interrupted = UpdateBloatDeath(owner, deltaSeconds);
            if (interrupted == null) interrupted = UpdateHit(owner, deltaSeconds);
            if (interrupted != null) return interrupted;
            object body = sBody.GetValue(owner, null);
            if ((bool)sGround.GetValue(body, null) && !(bool)sJumping.GetValue(body, null))
            {
                Vector3 movement = (Vector3)sMovement.GetValue(body, null);
                if (movement.X * movement.X + movement.Z * movement.Z > 0.0001f)
                    return MoveState.Instance;
                return IdleState.Instance;
            }
            // In particular, do not call BaseState.UpdateActions here: its
            // IsJumping branch would route straight back into native JumpState.
            return null;
        }
    }
}
