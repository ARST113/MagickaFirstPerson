using System;
using JigLibX.Geometry;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.GameStates;
using Magicka.Levels;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Game = Magicka.Game;

namespace MagickaFirstPerson
{
    internal enum ViewMode { Classic, FirstPerson, Shoulder }

    // One observer, one camera preference. Classic returns all input and
    // projection decisions to Magicka. The other two share a single aim ray.
    internal static class CameraRig
    {
        internal const float AimDepth = 6.25f;
        internal const float CameraGap = .34f;
        internal const float MinimumArm = 1.28f;

        internal static ViewMode Next(ViewMode current)
        {
            if (current == ViewMode.FirstPerson) return ViewMode.Shoulder;
            if (current == ViewMode.Shoulder) return ViewMode.Classic;
            return ViewMode.FirstPerson;
        }

        internal static bool SwitchDown(KeyboardState keys)
        {
            return keys.IsKeyDown(Keys.V) || keys.IsKeyDown(Keys.F8);
        }

        internal static bool Change(KeyboardState keys, bool allowed, ref bool held)
        {
            bool pressed = SwitchDown(keys);
            bool change = allowed && pressed && !held;
            held = pressed;
            return change;
        }

        internal static Keys Use(bool secondaryLayout)
        {
            // B was already assigned to a favourite in fps_dial and a card in fps_v2.
            return secondaryLayout ? Keys.D5 : Keys.B;
        }

        // Position relative to the avatar's eye rather than the world origin.
        // Pull the arm up as the player aims down. The aim point stays on the
        // original game pick ray, so rotation never changes spell or hit data.
        internal static Vector3 Arm(Vector3 look, out Vector3 right, out Vector3 up)
        {
            right = Vector3.Normalize(Vector3.Cross(look, Vector3.Up));
            up = Vector3.Cross(right,look);
            return -3.60f * look + .83f * right + 1.10f * up;
        }

        internal static Vector3 Converge(Vector3 look, Vector3 offset)
        {
            return Vector3.Normalize(look * AimDepth - offset);
        }

        internal static float ClearArm(float desired, float fraction, float previous)
        {
            // Snap in immediately at a wall. Move back out by at most 6 m/s
            // on Magicka's fixed input tick, with hysteresis at eye level.
            if (!(fraction > 0f) || !(desired > 0f)) return 0f;
            float clear = fraction >= 1f ? desired : desired * fraction - CameraGap;
            if (clear < MinimumArm + (previous <= 0f ? .24f : 0f)) return 0f;
            return previous < 0f ? clear : Math.Min(clear, Math.Max(MinimumArm, previous + .10f));
        }

        private static float Sweep(GameScene scene, Vector3 from, Vector3 delta)
        {
            float fraction;
            Vector3 position, normal;
            if (!scene.SegmentIntersect(out fraction,out position,out normal,new Segment(from,delta))) return 1f;
            return MathHelper.Clamp(fraction,0f,.99999f);
        }

        internal static Vector3 Offset(GameScene scene, Vector3 eye, Vector3 look, ref float length)
        {
            Vector3 right, up;
            Vector3 arm = Arm(look,out right,out up);
            return Shorten(scene,eye,arm,right,up,ref length);
        }

        private static Vector3 Shorten(GameScene scene, Vector3 eye, Vector3 arm,
            Vector3 right, Vector3 up, ref float length)
        {
            // Probe the near plane corners as well as the centre of the boom.
            // GameScene tests static walls and moving level pieces, never actors.
            Vector3 side = right * .23f;
            Vector3 head = up * .16f;
            float nearest = Sweep(scene,eye,arm);
            nearest = Math.Min(nearest, Sweep(scene,eye,arm + side + head));
            nearest = Math.Min(nearest, Sweep(scene,eye,arm + side - head));
            nearest = Math.Min(nearest, Sweep(scene,eye,arm - side + head));
            nearest = Math.Min(nearest, Sweep(scene,eye,arm - side - head));
            float desired = arm.Length();
            length = ClearArm(desired,nearest,length);
            return arm * (length / desired);
        }

        // A rider's socket can be behind the eyes of the wizard. Keep both
        // characters in one shot without changing the saved aim or controls.
        // Use the last clear side until an actual obstacle forces a switch.
        internal static Vector3 GrabArm(float yaw, int side)
        {
            Vector3 forward = new Vector3((float)Math.Sin(yaw),0f,(float)Math.Cos(yaw));
            Vector3 right = Vector3.Cross(forward,Vector3.Up);
            switch(side)
            {
                case 1: return -2.80f*forward - 1.65f*right + 1.62f*Vector3.Up;
                case 2: return  2.45f*forward + 1.85f*right + 1.55f*Vector3.Up;
                case 3: return  2.45f*forward - 1.85f*right + 1.55f*Vector3.Up;
                case 4: return  -.85f*forward + 2.95f*Vector3.Up;
                default: return -2.80f*forward + 1.65f*right + 1.62f*Vector3.Up;
            }
        }

        internal static Vector3 GrabLook(Vector3 arm)
        {
            return Vector3.Normalize(.22f * Vector3.Up - arm);
        }

        internal static Vector3 GrabOffset(GameScene scene, Vector3 eye, float yaw,
            ref int side, ref float length)
        {
            int previous = side, chosen = side;
            Vector3 best = Vector3.Zero;
            float longest = 0f;
            for(int i=0;i<5;++i)
            {
                int candidate = (i+previous)%5;
                Vector3 arm = GrabArm(yaw,candidate);
                Vector3 look = GrabLook(arm);
                Vector3 right = Vector3.Normalize(Vector3.Cross(look,Vector3.Up));
                float clear = i==0 ? length : -1f;
                Vector3 offset = Shorten(scene,eye,arm,right,Vector3.Cross(right,look),ref clear);
                if(clear > longest+.02f)
                {
                    longest = clear;
                    chosen = candidate;
                    best = offset;
                }
                if(longest >= 2.0f) break;
            }
            side = chosen;
            length = longest;
            return best;
        }
    }

    public static partial class RuntimeHooks
    {
        private static bool sShoulderRequested;
        private static volatile bool sShoulderVisible;
        private static volatile bool sGrabView;
        private static int sGrabSide;
        private static volatile bool sBackgroundView;
        private static float sArmLength = -1f;
        private static Vector3 sArmOffset;

        internal static ViewMode SelectedView
        {
            get { return !sEnabled ? ViewMode.Classic :
                sShoulderRequested ? ViewMode.Shoulder : ViewMode.FirstPerson; }
        }

        internal static string CameraName
        {
            get { return !sEnabled ? "classic" : sShoulderRequested ? "shoulder" : "first_person"; }
        }

        internal static bool ShoulderVisible { get { return sShoulderVisible; } }
        internal static Keys InteractionKey
        {
            get { return V3Profile && V3HintKeys.InteractOnF ? Keys.F : CameraRig.Use(V2Profile || DialProfile); }
        }
        internal static Keys V3FireKey { get { return V3HintKeys.InteractOnF ? Keys.B : Keys.F; } }
        internal static string InteractionLabel { get { return InteractionKey == Keys.F ? "F" : InteractionKey == Keys.B ? "B" : "5"; } }

        private static void ResetViewArm()
        {
            sGrabView = false;
            sGrabSide = 0;
            sArmLength = -1f;
            sArmOffset = Vector3.Zero;
            sShoulderVisible = false;
        }

        internal static void SelectView(ViewMode next)
        {
            if (!sEnabled || next == ViewMode.Classic)
            {
                sCaptureMouse = false;
                sRelativeMouse.Sample(0,0,0,0,false);
            }
            // Never change a hand visibility preference or spell layout with V.
            sEnabled = next != ViewMode.Classic;
            sShoulderRequested = next == ViewMode.Shoulder;
            ResetViewArm();
            sBackgroundView = false;
        }

        private static void InitializeViewHeading(Avatar avatar)
        {
            if (sHaveYaw) return;
            Vector3 look = avatar.Direction;
            if (look.X * look.X + look.Z * look.Z < .0001f) look = Vector3.Forward;
            sYaw = (float)Math.Atan2(look.X,look.Z);
            if (sPausedAvatar != null && Object.ReferenceEquals(sPausedAvatar.Target,avatar))
            {
                sYaw = sPausedYaw;
                sPitch = sPausedPitch;
            }
            sPausedAvatar = null;
            sHaveYaw = true;
        }

        // Input precedes Avatar.Update and item submission. Decide mesh ownership
        // here, before either draw path can hide the body for this frame.
        private static void PrepareArm(Avatar actor)
        {
            bool grabbed = actor != null && !actor.Dead && actor.IsGripped;
            if ((!sShoulderRequested && !grabbed) || actor == null || actor.PlayState == null ||
                actor.PlayState.IsInCutscene || !sHaveYaw)
            {
                if (sShoulderVisible || sGrabView) ResetViewArm();
                return;
            }
            try
            {
                GameScene scene = actor.PlayState.Level.CurrentScene;
                float cp = (float)Math.Cos(sPitch);
                Vector3 look = new Vector3((float)Math.Sin(sYaw)*cp,
                    (float)Math.Sin(sPitch),(float)Math.Cos(sYaw)*cp);
                Vector3 eye = actor.Position;
                eye.Y += MathHelper.Clamp(actor.Capsule.Length*.5f + actor.Capsule.Radius +
                    sEyeOffsetFromHead,actor.Capsule.Radius*.35f,2.5f);
                if (sGrabView != grabbed) ResetViewArm();
                sGrabView = grabbed;
                sArmOffset = grabbed
                    ? CameraRig.GrabOffset(scene,eye,sYaw,ref sGrabSide,ref sArmLength)
                    : CameraRig.Offset(scene,eye,look,ref sArmLength);
                sShoulderVisible = sArmLength > 0f;
            }
            catch(Exception e)
            {
                ResetViewArm();
                LogError(e);
            }
        }
    }
}
