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
using Magicka.GameLogic.Spells;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using PolygonHead;
using PolygonHead.ParticleEffects;
using Game = Magicka.Game;
using GameItem = Magicka.GameLogic.Entities.Items.Item;

namespace MagickaFirstPerson
{
    // Pure binding transaction used by RuntimeHooks and by the offline QA
    // harness. It never polls input, invokes Conjure*, or touches SaveManager.
    internal static class SpellProfileBindings
    {
        internal const int NativeBindingCount = 17;

        internal static bool TryNormalizeProfile(string value, out string profile)
        {
            profile = "default";
            if (value == null) return true; // Missing INI option means default.
            string normalized = value.Trim().ToLowerInvariant();
            if (normalized == "default" || normalized == "fps_5button" ||
                normalized == "fps" || normalized == "fps_dial" ||
                normalized == "fps_v2" || normalized == "fps_v3")
            {
                profile = normalized;
                return true;
            }
            return false;
        }

        private static int IndexOf(Type actions, string name)
        {
            if (actions == null || !actions.IsEnum)
                throw new ArgumentException("KeyboardBindings enum is unavailable", "actions");
            int index = Convert.ToInt32(Enum.Parse(actions, name, false),
                System.Globalization.CultureInfo.InvariantCulture);
            if (index < 0 || index >= NativeBindingCount)
                throw new InvalidOperationException("Unexpected KeyboardBindings index for " + name);
            return index;
        }

        private static string ActionName(Type actions, int index)
        {
            string name = Enum.GetName(actions, index);
            return name == null ? index.ToString(System.Globalization.CultureInfo.InvariantCulture) : name;
        }

        // Native IsValidKey(MouseButton, ...) deliberately clears duplicates.
        // Check the complete user snapshot first so X1/X2 cannot silently take
        // an action away. A button already on its own target is not a conflict.
        internal static string FindSideButtonConflict(Array bindings, Type actions,
            int lifeIndex, int lightningIndex, byte x1Button, byte x2Button)
        {
            if (bindings == null || bindings.Length != NativeBindingCount)
                throw new InvalidOperationException("Unexpected binding layout");
            Type element = bindings.GetType().GetElementType();
            FieldInfo isMouse = element.GetField("IsMouse",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            FieldInfo button = element.GetField("Button",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (isMouse == null || isMouse.FieldType != typeof(bool) ||
                button == null || button.FieldType != typeof(byte))
                throw new InvalidOperationException("Unexpected native Binding layout");
            System.Text.StringBuilder conflicts = new System.Text.StringBuilder();
            for (int i = 0; i < bindings.Length; i++)
            {
                object binding = bindings.GetValue(i);
                if (!(bool)isMouse.GetValue(binding)) continue;
                byte code = (byte)button.GetValue(binding);
                if (code == x1Button && i != lifeIndex)
                    conflicts.Append("MouseButton.X1 is assigned to ").Append(ActionName(actions, i)).Append("; ");
                if (code == x2Button && i != lightningIndex)
                    conflicts.Append("MouseButton.X2 is assigned to ").Append(ActionName(actions, i)).Append("; ");
            }
            return conflicts.Length == 0 ? null : conflicts.ToString();
        }

        private static void SetKey(object controller, Array bindings, Type actions,
            MethodInfo setKey, string action, Keys key)
        {
            if (setKey == null) throw new MissingMethodException("KeyboardMouseController.SetKey");
            setKey.Invoke(controller, new object[] { Enum.Parse(actions, action, false), key });
        }

        private static void SetMouseKey(Type actions, MethodInfo isValidMouseKey,
            Type mouseButtons, string action, string mouseButton)
        {
            if (isValidMouseKey == null || mouseButtons == null)
                throw new MissingMethodException("KeyboardMouseController.IsValidKey(MouseButton, KeyboardBindings)");
            object accepted = isValidMouseKey.Invoke(null, new object[] {
                Enum.Parse(mouseButtons, mouseButton, false), Enum.Parse(actions, action, false) });
            if (!(accepted is bool) || !(bool)accepted)
                throw new InvalidOperationException("Native IsValidKey rejected " + mouseButton + " for " + action);
        }

        internal static Array Apply(object controller, Array bindings, string profile,
            bool swapCastMoveButtons, Type actions, MethodInfo setKey,
            MethodInfo isValidMouseKey, Type mouseButtons)
        {
            if (bindings == null || bindings.Length != NativeBindingCount)
                throw new InvalidOperationException("Unexpected binding layout");
            string normalized;
            if (!TryNormalizeProfile(profile, out normalized))
                throw new InvalidOperationException("Invalid spell_profile: " + profile);
            Array original = (Array)bindings.Clone();
            try
            {
                int life = IndexOf(actions, "Life");
                int lightning = IndexOf(actions, "Lightning");
                if (normalized == "fps_5button")
                {
                    Type mouseElement = mouseButtons;
                    if (mouseElement == null || !mouseElement.IsEnum)
                        throw new InvalidOperationException("Native MouseButton enum is unavailable");
                    byte x1 = Convert.ToByte(Enum.Parse(mouseButtons, "X1", false),
                        System.Globalization.CultureInfo.InvariantCulture);
                    byte x2 = Convert.ToByte(Enum.Parse(mouseButtons, "X2", false),
                        System.Globalization.CultureInfo.InvariantCulture);
                    string conflict = FindSideButtonConflict(bindings, actions, life, lightning, x1, x2);
                    if (conflict != null)
                        throw new InvalidOperationException("spell_profile=fps_5button conflict: " + conflict +
                            "Profile not applied; native bindings restored.");
                }

                if (normalized == "fps" || normalized == "fps_dial" ||
                    normalized == "fps_v2" || normalized == "fps_v3")
                {
                    // Set all 17 temporary bindings. A user's custom native
                    // Move/Shift/Block can otherwise overlap WASD or a spell.
                    string[] names = { "Water", "Life", "Shield", "Cold",
                        "Lightning", "Arcane", "Earth", "Fire", "Boost",
                        "Shift", "Block", "Inventory" };
                    Keys[] keys = { Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.Q,
                        Keys.E, Keys.R, normalized == "fps_v3" ? RuntimeHooks.V3FireKey : Keys.F,
                        Keys.G, Keys.LeftShift,
                        Keys.LeftControl, Keys.Tab };
                    for (int i = 0; i < names.Length; ++i)
                        SetKey(controller, bindings, actions, setKey, names[i], keys[i]);
                    SetMouseKey(actions, isValidMouseKey, mouseButtons, "Move",
                        swapCastMoveButtons ? "Right" : "Left");
                    SetMouseKey(actions, isValidMouseKey, mouseButtons, "Cast",
                        swapCastMoveButtons ? "Left" : "Right");
                    SetMouseKey(actions, isValidMouseKey, mouseButtons, "CastSelf", "Middle");
                    SetMouseKey(actions, isValidMouseKey, mouseButtons, "PrevMagick", "ScrollUp");
                    SetMouseKey(actions, isValidMouseKey, mouseButtons, "NextMagick", "ScrollDown");
                    return original;
                }
                SetKey(controller, bindings, actions, setKey, "Water", Keys.Q);
                SetKey(controller, bindings, actions, setKey, "Shield", Keys.E);
                SetKey(controller, bindings, actions, setKey, "Cold", Keys.R);
                SetKey(controller, bindings, actions, setKey, "Arcane", Keys.C);
                SetKey(controller, bindings, actions, setKey, "Earth", Keys.B);
                SetKey(controller, bindings, actions, setKey, "Fire", Keys.F);
                SetKey(controller, bindings, actions, setKey, "Boost", Keys.G);
                if (normalized == "fps_5button")
                {
                    SetMouseKey(actions, isValidMouseKey, mouseButtons, "Life", "X1");
                    SetMouseKey(actions, isValidMouseKey, mouseButtons, "Lightning", "X2");
                }
                else
                {
                    SetKey(controller, bindings, actions, setKey, "Life", Keys.Z);
                    SetKey(controller, bindings, actions, setKey, "Lightning", Keys.X);
                }

                if (swapCastMoveButtons)
                {
                    int cast = IndexOf(actions, "Cast");
                    int move = IndexOf(actions, "Move");
                    object previousCast = bindings.GetValue(cast);
                    bindings.SetValue(bindings.GetValue(move), cast);
                    bindings.SetValue(previousCast, move);
                }
                return original;
            }
            catch
            {
                Array.Copy(original, bindings, NativeBindingCount);
                throw;
            }
        }

        internal static void Restore(Array active, Array original)
        {
            if (active == null || original == null ||
                active.Length != NativeBindingCount || original.Length != NativeBindingCount)
                throw new InvalidOperationException("Cannot restore an incomplete 17-binding snapshot");
            Array.Copy(original, active, NativeBindingCount);
        }

        internal static bool Equal(Array left, Array right)
        {
            if (left == null || right == null || left.Length != NativeBindingCount ||
                right.Length != NativeBindingCount) return false;
            for (int i = 0; i < left.Length; i++)
                if (!Object.Equals(left.GetValue(i), right.GetValue(i))) return false;
            return true;
        }
    }

    public static partial class RuntimeHooks
    {
        private static bool sEnabled = true;
        private static bool sTogglePressed;
        private static bool sHandsTogglePressed;
        private static readonly SpaceJumpBridge sJump = new SpaceJumpBridge();
        private static readonly RelativeMouseInput sRelativeMouse = new RelativeMouseInput();
        private static volatile bool sCaptureMouse;
        private static MouseState sRenderMouse;
        private static readonly FieldInfo sDesiredInputDirection = typeof(Avatar).GetField(
            "mDesiredInputDirection", BindingFlags.Instance | BindingFlags.NonPublic);
        private static int sMouseCenterX;
        private static int sMouseCenterY;
        private static bool sHaveYaw;
        private static float sYaw;
        private static float sPitch;
        private static float sSensitivity = 0.0026f;
        private static float sFov = MathHelper.PiOver4 * 1.65f;
        // Eye offset relative to the character's physical head/capsule top.
        // The previous fixed +1.55 from center put the camera into ceilings.
        private static float sEyeOffsetFromHead = -0.24f;
        private static object sController;
        private static Avatar sAvatar;
        private static Type sBindingType;
        private static MethodInfo sSetKey;
        private static FieldInfo sBindingsField;
        private static Array sOriginalBindings;
        private static Array sAppliedBindings;
        private static bool sRemapped;
        private static bool sRestorePending;
        private static string sSpellProfile = "default";
        private static readonly FpsButtons sButtons = new FpsButtons();
        private static readonly SpellDial sDial = new SpellDial();
        private static bool sDialTick;
        private static bool sButtonRoute, sInputAllowedAtStart;
        private static bool sHelpKey;
        private static volatile bool sControlHelp;
        private static volatile int sAimCursor;
        private static readonly FieldInfo sCursor = typeof(Game).GetField("mCursor",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo sCursorActive = typeof(Game).GetField("mCursorActive",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static WeakReference sPausedAvatar;
        private static float sPausedYaw, sPausedPitch;

        internal static int AimCursor { get { return sAimCursor; } }
        private static bool sCombatHud = true;
        // Immutable hit-time bearing. Keep no entity, origin, distance or target.
        private static bool sDamageDirection = true;
        private sealed class DamageCue
        {
            internal readonly int Tick;
            internal readonly float Bearing;
            internal DamageCue(int tick, float bearing) { Tick = tick; Bearing = bearing; }
        }
        private static DamageCue sDamageCue;

        private static bool OutsideView(float angle, float fov, float aspect)
        {
            // Horizontal sector only. Looking down at a sword must not turn a
            // frontal attack into a warning about someone behind the player.
            return fov > 0f && fov < MathHelper.Pi && aspect > 0f &&
                Math.Abs(angle) > Math.Atan(Math.Tan(fov * .5f) * aspect);
        }

        // Character.SegmentIntersect returns a point on the victim's capsule,
        // not an incoming direction. Scope the actual final segment to this
        // Helper.Damage call, including its five separate InternalDamage calls.
        public struct RailContact
        {
            internal Entity Target, Source;
            internal Vector3 Point, Start, Direction;
        }
        [ThreadStatic] private static RailContact sRailContact;

        public static RailContact BeginRailContact(Entity target, Entity source,
            Vector3 point, Vector3 start, Vector3 direction)
        {
            RailContact previous = sRailContact;
            sRailContact = new RailContact();
            if (sDamageDirection && sCombatHud && target != null && Object.ReferenceEquals(target,sAvatar))
            {
                sRailContact.Target = target;
                sRailContact.Source = source;
                sRailContact.Point = point;
                sRailContact.Start = start;
                sRailContact.Direction = direction;
            }
            return previous;
        }

        public static void EndRailContact(RailContact previous)
        {
            sRailContact = previous;
        }

        public static void DamageTaken(Avatar victim, Entity source, Vector3 origin,
            float before, DamageResult result, Magicka.Network.NetworkState mode)
        {
            if (!sDamageDirection || !sCombatHud || victim == null ||
                !Object.ReferenceEquals(victim,sAvatar) ||
                (result & DamageResult.Damaged) == 0 || !(victim.HitPoints < before)) return;
            // A confirmed new hit replaces the last one even if it is in view.
            Interlocked.Exchange(ref sDamageCue,null);
            try
            {
                Camera camera = sSavedCamera;
                PlayState state = victim.PlayState;
                if (mode != Magicka.Network.NetworkState.Offline || Game.Instance.PlayerCount != 1 ||
                    !RenderActive || !sRemapped || !sDrawActive || !sHaveYaw || camera == null ||
                    state == null || !state.Initialized || state.IsPaused || state.IsInCutscene ||
                    victim.Dead || !(victim.HitPoints > 0f) ||
                    !(source is Magicka.GameLogic.Entities.Character) || Object.ReferenceEquals(source,victim)) return;
                Vector3 offset;
                if (Object.ReferenceEquals(sRailContact.Target,victim) &&
                    Object.ReferenceEquals(sRailContact.Source,source) &&
                    sRailContact.Point.X.Equals(origin.X) && sRailContact.Point.Y.Equals(origin.Y) &&
                    sRailContact.Point.Z.Equals(origin.Z))
                {
                    // The segment can start at a reflection, portal or junction.
                    // Test visibility there, but use reverse travel for bearing.
                    origin = sRailContact.Start;
                    offset = -sRailContact.Direction;
                    if (!(origin.LengthSquared() < float.PositiveInfinity) ||
                        !(offset.LengthSquared() < float.PositiveInfinity)) return;
                }
                else
                {
                    if (origin == Vector3.Zero) return;
                    offset = origin - victim.Position;
                }
                float flat = offset.X*offset.X + offset.Z*offset.Z;
                if (!(flat > .01f) || float.IsInfinity(flat) ||
                    float.IsNaN(origin.Y) || float.IsInfinity(origin.Y)) return;
                float bearing = (float)Math.Atan2(offset.X,offset.Z);
                if (!OutsideView(MathHelper.WrapAngle(sYaw-bearing),camera.Fov,camera.AspectRation)) return;
                // At high pitch, even an impact at the player's feet may be visible.
                Vector3 eye = origin-camera.Position;
                float z = Vector3.Dot(eye,camera.Direction);
                if (z > 0f)
                {
                    Vector3 right = Vector3.Normalize(Vector3.Cross(camera.Direction,Vector3.Up));
                    float half = z*(float)Math.Tan(camera.Fov*.5f);
                    if (Math.Abs(Vector3.Dot(eye,right)) <= half*camera.AspectRation &&
                        Math.Abs(Vector3.Dot(eye,Vector3.Cross(right,camera.Direction))) <= half) return;
                }
                Interlocked.Exchange(ref sDamageCue,new DamageCue(Environment.TickCount,bearing));
            }
            catch (Exception error) { LogError(error); }
        }

        internal static bool DamageArrow(out float angle, out byte opacity)
        {
            angle=0f;
            opacity=0;
            DamageCue cue = sDamageCue;
            if (cue == null) return false;
            uint age = unchecked((uint)(Environment.TickCount-cue.Tick));
            Camera camera = sSavedCamera;
            Avatar actor = sAvatar;
            PlayState state = actor == null ? null : actor.PlayState;
            angle = MathHelper.WrapAngle(sYaw-cue.Bearing);
            if (age >= 950u || camera == null || !RenderActive || !sRemapped || !sDrawActive ||
                state == null || state.IsPaused || state.IsInCutscene ||
                !OutsideView(angle,camera.Fov,camera.AspectRation))
            {
                Interlocked.CompareExchange(ref sDamageCue,null,cue);
                return false;
            }
            opacity=(byte)Math.Ceiling(MathHelper.SmoothStep(222f,0f,(age-100f)/850f));
            return true;
        }

        internal static Avatar HudAvatar
        {
            get { return sCombatHud && HudEnabled && sAvatar != null && !sAvatar.Dead ? sAvatar : null; }
        }

        public static void CaptureSpellSlots(Avatar avatar)
        {
            if (!sEnabled || !sRemapped || !sCombatHud || avatar == null ||
                !Object.ReferenceEquals(avatar, sAvatar)) return;
            SpellQueueView.Capture(avatar);
        }
        // A point at the local wizard's feet can project above the reticle
        // from behind the FPS camera. The replacement combat HUD owns it.
        public static bool HideLocalWorldHud(object owner)
        {
            return sRenderActive && sRemapped && owner != null &&
                Object.ReferenceEquals(owner, HudAvatar) && OwnsView(sAvatar);
        }

        // A self-owned speech bubble projects the wizard's head from inside
        // the FPS camera. Anchor only its render copy, keeping the native box,
        // font, typing, growth and lifetime. NPCs and CutsceneText stay native.
        public static void PositionLocalDialog(Magicka.Graphics.TextBox box, Vector2 size,
            ref Vector3 position, ref bool screen, ref bool force)
        {
            if (!RenderActive || !sRemapped || screen || !force || sAvatar == null ||
                box.GetType() != typeof(Magicka.Graphics.TextBox) ||
                !Object.ReferenceEquals(box.Owner, sAvatar)) return;
            Point view = RenderManager.Instance.ScreenSize;
            if (view.X <= 0 || view.Y <= 0) return;

            // Native KeyboardHUD ends at x=265, starts at h-152. Include
            // the 16px dialog edge and a gap. Use full size during growth.
            float halfW = size.X * .5f + 16f, halfH = size.Y * .5f + 16f;
            float x = Math.Max(view.X * .5f, 278f + halfW);
            float bottom = view.Y - Math.Min((float)Math.Floor(view.Y * .05f),
                Math.Max(6f, view.Y * .18f - 2f * halfH - 6f));
            if (x + halfW > view.X - 6f)
            {
                x = view.X * .5f;
                bottom = view.Y - 164f;
            }
            // The pickup label (book or item) is another self-owned TextBox.
            // Keep it in its existing slot and lift only the overlapping line.
            Magicka.Graphics.TextBox pickup = sAvatar.Player == null ? null :
                sAvatar.Player.ObtainedTextBox;
            if (pickup != null && !Object.ReferenceEquals(box, pickup) &&
                Object.ReferenceEquals(pickup.Owner, sAvatar) && pickup.Visible)
            {
                // Both boxes use the same keyboard clearance. The native
                // five-percent inset is the lowest safe bound on its bottom.
                float pickupBottom = 278f + pickup.Width + 32f > view.X - 6f
                    ? view.Y - 164f : view.Y - (float)Math.Floor(view.Y * .05f);
                float limit = pickupBottom - pickup.Height - 32f - 12f;
                if (bottom > limit)
                {
                    bottom = limit;
                    if (sCombatHud && sAvatar.SpellQueue != null && sAvatar.SpellQueue.Count > 0 &&
                        bottom - 2f * halfH < view.Y * .82f)
                        bottom = Math.Min(bottom, view.Y * .737f - 8f);
                    if (bottom - 2f * halfH < view.Y * .5f + 12f)
                        bottom = Math.Min(bottom, view.Y * .5f - 12f);
                }
            }
            float y = Math.Max(halfH, bottom - halfH);
            // PreRenderUpdate floors normalized screen coordinates. Avoid
            // its extra 5% clamp pushing a wide line back over the keys.
            position = new Vector3((x + .25f) * 2f / view.X - 1f,
                (y + .25f) * 2f / view.Y - 1f, 0f);
            screen = true;
            force = false;
        }

        // World-space NPC dialog is projected later than the local wizard's
        // TextBox. Check its actual projected position after the native inset.
        // Screen panels, unnamed labels and off-screen text are left alone.
        public static void AvoidSpellIcons(ref Vector2 position, Vector2 size,
            bool screen, bool named)
        {
            if (screen || !named || !RenderActive || !sRemapped) return;
            KeepSpeechClear(RenderManager.Instance.ScreenSize, size, ref position);
        }

        internal static void KeepSpeechClear(Point view, Vector2 size, ref Vector2 position)
        {
            // KeyboardHUD is in pixels, including the atlas and the glyph caps.
            // Reserve the entire box during its typing/growth animation.
            if (view.X <= 0 || view.Y <= 0 || size.X <= 0 || size.Y <= 0) return;
            float halfW = size.X * .5f + 16f, halfH = size.Y * .5f + 16f;
            float above = view.Y - 164f - halfH;
            float right = 278f + halfW;
            if (!(position.Y > above && position.X < right)) return;
            if (right + halfW <= view.X - (float)Math.Floor(view.X * .05f))
                position.X = right;
            else
                position.Y = Math.Max(halfH, above);
        }

        // Snapshot once for the eight native draws so a Shift edge cannot
        // change labels half way through a frame on another render channel.
        public static bool ShowUpperElementKeys()
        {
            return HudEnabled && sRemapped && LayeredSpells && SecondSpellLayer;
        }

        public static Vector4 ElementKeyColor(Vector4 color, int icon, bool upper, out int glyph)
        {
            glyph = icon;
            if (!upper) return color;
            // HUD atlas indices differ from KeyboardBindings. Borrow the
            // existing Q E R F texts below, leaving both rows of icons intact.
            switch (icon)
            {
                case 1: glyph = 4; break; // Water     <- Lightning
                case 6: glyph = 5; break; // Life      <- Arcane
                case 7: glyph = 0; break; // Shield    <- Earth
                case 2: glyph = 3; break; // Cold      <- Fire
                case 4: case 5: case 0: case 3: break;
                default: return color;
            }
            float gain = glyph == icon ? .50f : 1.12f;
            color.X *= gain;
            color.Y *= gain;
            color.Z *= gain;
            return color;
        }

        // Native bars and floating numbers project their anchors even when W is
        // negative. Filter only this draw's scratch batch. Retain the source
        // channel so turning around or leaving FPS can reveal it immediately.
        public static int VisibleWorldIndicators(ref Matrix viewProjection, int requested,
            int first, int total, Vector3[] world, Vector3[] scales, Vector4[] colors,
            Vector2[] details, Vector3[] bars, Vector2[] numbers)
        {
            if (!RenderActive || !sRemapped || (viewProjection.M14 == 0f &&
                viewProjection.M24 == 0f && viewProjection.M34 == 0f)) return requested;

            // The native last batch can copy inactive slots past the live count.
            int count = Math.Min(requested, total - first);
            int visible = 0;
            for (int i = 0; i < count; ++i)
            {
                Vector4 clip;
                Vector4.Transform(ref world[first + i], ref viewProjection, out clip);
                // XNA depth is [0, W]. Keep labels that straddle a screen edge.
                if (!(clip.W > 0f && clip.Z >= 0f && clip.Z <= clip.W)) continue;
                if (visible != i)
                {
                    if (bars != null) bars[visible] = bars[i];
                    else numbers[visible] = numbers[i];
                    scales[visible] = scales[i];
                    colors[visible] = colors[i];
                    details[visible] = details[i];
                }
                ++visible;
            }
            return visible;
        }

        private static volatile bool sGripped, sChantingMagick;
        internal static bool EscapePrompt { get { return sGrabView || sGripped; } }
        internal static bool MagickPrompt { get { return sChantingMagick; } }

        // The native atlas only has a space bar and gamepad icons. The FPS
        // card supplies the actual keyboard prompt for these two actions.
        public static int BoostButtonIcon(int original, int none)
        {
            return sEnabled && sRemapped && sDrawActive ? none : original;
        }
        internal static bool ControlHelp { get { return sControlHelp; } }
        internal static bool FpsLayout { get { return sSpellProfile == "fps" || DialProfile || V2Profile || V3Profile; } }
        internal static bool DialProfile { get { return sSpellProfile == "fps_dial"; } }
        internal static bool V2Profile { get { return sSpellProfile == "fps_v2"; } }
        internal static bool V3Profile { get { return sSpellProfile == "fps_v3"; } }
        internal static bool LayeredSpells { get { return DialProfile && sRemapped && RenderActive; } }
        internal static bool SecondSpellLayer { get { return LayeredSpells && sDial.Upper; } }
        internal static int SpellWheelView { get { return LayeredSpells ? sDial.View : 0; } }
        internal static bool V2Side { get { return sV2SideButtons; } }
        internal static bool Swapped { get { return sSwapCastMoveButtons; } }

        public static bool RouteElement(bool native, int action)
        {
            if (!sRemapped || !(DialProfile || V2Profile || V3Profile)) return native;
            if (!sInputAllowedAtStart) return false;
            // Keep normal elemental input when under native control e.g. panic.
            bool pressed = sButtonRoute ? (sDial.Pressed & (1 << action)) != 0 : native;
            if (!pressed || !Game.Instance.Focused) return false;
            PlayState state = GameStateManager.Instance.CurrentState as PlayState;
            return state != null && !state.IsPaused && !state.IsInCutscene;
        }

        public static bool RouteShortcut(bool native, int action)
        {
            if (!native || !sRemapped || !FpsLayout) return native;
            if ((V2Profile || V3Profile) && (sControlHelp ||
                Game.Instance.KeyboardState.IsKeyDown(Keys.Tab) ||
                Game.Instance.KeyboardState.IsKeyDown(Keys.Escape))) return false;
            if (V3Profile)
            {
                if (!sInputAllowedAtStart || !Game.Instance.Focused) return false;
                PlayState v3State = GameStateManager.Instance.CurrentState as PlayState;
                if (v3State == null || v3State.IsPaused || v3State.IsInCutscene) return false;
                if (action == 15 || action == 16) return false;
                if (action == 10)
                {
                    sV3NQueued = false;
                    sV3NForward = false;
                    if (sV3FeedActive) CancelV3Feed();
                    if (sV3Op >= 2) CancelV3Plan();
                }
                return native;
            }
            if (V2Profile)
            {
                if (!sInputAllowedAtStart || !Game.Instance.Focused) return false;
                PlayState v2State = GameStateManager.Instance.CurrentState as PlayState;
                if (v2State == null || v2State.IsPaused || v2State.IsInCutscene) return false;
                if (action == 15 || action == 16)
                {
                    sV2DeckIndex = (sV2DeckIndex + (action == 16 ? 1 : 4)) % 5;
                    Notice(V2DeckLabel());
                    return false;
                }
                if (action == 10 && (sV2Plan.Active || sV2Plan.Awaiting || sV2Plan.Complete))
                {
                    CancelV2Plan();
                    return native;
                }
                return native;
            }
            if (DialProfile)
            {
                if (!sInputAllowedAtStart || !Game.Instance.Focused) return false;
                if (sBuilding && action==10 && !sGripped) return false;
                // G still works on the release tick of a cancelled dial.
                if (sDialTick && !(action == 10 && (sGripped || sChantingMagick))) return false;
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                if (state == null || state.IsPaused || state.IsInCutscene) return false;
            }
            if (sButtonRoute && sInputAllowedAtStart && (action == 15 || action == 16)) sRecipeTurn = true;
            if (action == 10) { Recipe = null; sRecipeTurn = false; }
            return true;
        }

        public static bool RouteButton(bool native, int action, int edge)
        {
            if (!sRemapped || !FpsLayout) return native;
            if ((DialProfile || V2Profile || V3Profile) && action == 13) native = false;
            if (V3Profile) return sButtonRoute && sV3Buttons.Query(native, action, edge);
            if (V2Profile) return sButtonRoute && sV2Buttons.Query(native, action, edge);
            return sButtonRoute && sButtons.Query(native, action, edge);
        }

        public static bool RouteUse(bool movePressed, bool canUse)
        {
            if (!sButtonRoute || !sRemapped || !FpsLayout) return movePressed;
            if (V3Profile) return sV3Buttons.RouteUse(movePressed, canUse);
            if (V2Profile) return sV2Buttons.RouteUse(movePressed, canUse);
            return sButtons.RouteUse(movePressed, canUse);
        }

        // sw_s4: poi_locked1 lies .767 m behind the solid diagonal door
        // face. Project the local reach sample only. The ray, locator, two
        // native radius checks, interaction priority and actions are unchanged.
        public static Vector3 DoorReachPoint(Vector3 point, Avatar source, bool facing,
            Magicka.Levels.Triggers.Interactable target)
        {
            if (facing || !sButtonRoute || !sRemapped || !sCaptureMouse || !RenderActive ||
                source == null || !Object.ReferenceEquals(source, sAvatar) ||
                target == null || target.ID != -1929426305 || target.InteractType != InteractType.Examine)
                return point;
            return DoorSurface(point,source);
        }

        private static Vector3 DoorSurface(Vector3 point, Avatar source)
        {
            if (Vector3.DistanceSquared(point, new Vector3(55.9402f, .7521f, 3.0022f)) > .000001f)
                return point;
            PlayState state = source.PlayState;
            if (source.Dead || state == null || !state.Initialized || state.IsPaused || state.IsInCutscene ||
                state.Level == null || state.Level.Busy || state.Level.CurrentScene == null ||
                !String.Equals(state.Level.CurrentScene.Name, "sw_s4", StringComparison.OrdinalIgnoreCase) ||
                !SpireView.Local()) return point;

            // Stock collision mesh 6, triangles 2368-2369. Exterior side only.
            Vector3 plane = new Vector3(55.92835f, 0f, 4.13141f);
            Vector3 outward = new Vector3(-.74125f, 0f, .67123f);
            if (Vector3.Dot(source.Position - plane, outward) <= 0f) return point;
            return point + outward * Vector3.Dot(plane - point, outward);
        }

        // A trigger sphere can enclose the eye even after a 180 degree turn.
        // Filter candidates before the picker ranks them, not the HUD strings.
        // Avatar.FindInteractable(false) accepts the avatar capsule or the
        // locator radius in XZ. The long aiming ray alone must not highlight
        // an unreachable object, or let it mask a closer usable target.
        internal static bool TriggerInReach(Vector3 origin, Vector3 point, float body, float radius)
        {
            float x = point.X-origin.X, z = point.Z-origin.Z;
            float d = x*x+z*z;
            return d <= body*body || d <= radius*radius;
        }

        private static bool sRearTrigger;
        public static float TriggerDistance(Vector3 point, Segment ray, object controller, float radius)
        {
            bool local = sButtonRoute && sRemapped && Object.ReferenceEquals(controller, sController);
            if (local && sAvatar != null && sCaptureMouse && RenderActive &&
                !TriggerInReach(sAvatar.Position, DoorSurface(point,sAvatar), sAvatar.Capsule.Radius, radius))
                return float.PositiveInfinity;
            float d = JigLibX.Geometry.Distance.PointSegmentDistanceSq(point, ray);
            if (local &&
                !(V3Profile ? sV3Buttons.UsePressed : V2Profile ? sV2Buttons.UsePressed : sButtons.UsePressed) &&
                d <= radius * radius &&
                (point.X - ray.Origin.X) * ray.Delta.X +
                (point.Z - ray.Origin.Z) * ray.Delta.Z < 0f)
            {
                sRearTrigger = true;
                return float.PositiveInfinity;
            }
            // sw_s1 separates the skull from its Talk locator by five metres.
            // This changes only ray selection. Avatar still tests the original
            // locator in XZ and the controller still checks its enabled state.
            if (d > radius * radius && radius == 1.25f && ray.Delta.Y > 0f &&
                sButtonRoute && sRemapped && sCaptureMouse && RenderActive &&
                Object.ReferenceEquals(controller, sController))
                return MurrayDistance(point, ray, d);
            return d;
        }

        private static float MurrayDistance(Vector3 point, Segment ray, float miss)
        {
            PlayState state = sAvatar == null ? null : sAvatar.PlayState;
            if (state == null || state.Level == null || !state.Initialized ||
                state.IsPaused || state.IsInCutscene || sAvatar.Dead) return miss;
            Magicka.Levels.GameScene scene = state.Level.CurrentScene;
            Matrix anchor;
            if (scene == null || !String.Equals(scene.Name,"sw_s1",StringComparison.OrdinalIgnoreCase) ||
                !scene.TryGetLocator(-1806088518, out anchor) || point != anchor.Translation) // poi_murray
                return miss;

            // Action.Read lowercases the spawn id "#Her_Murray".
            Magicka.GameLogic.Entities.Character skull = Entity.GetByID(329925930) as Magicka.GameLogic.Entities.Character;
            if (skull == null || skull.Dead || skull.PlayState != state ||
                skull.Template == null || skull.Template.Name != "murray" ||
                skull.Model == null || skull.Model.Model == null || skull.Model.Model.Meshes.Count == 0)
                return miss;
            BoundingSphere target = skull.Model.Model.Meshes[0].BoundingSphere.Transform(skull.GetOrientation());
            float d = JigLibX.Geometry.Distance.PointSegmentDistanceSq(target.Center, ray);
            return d <= target.Radius * target.Radius ? d : miss;
        }

        // PollActions used the previous cursor. If this very press lost
        // its target on a turn, take the native weapon branch immediately.
        public static bool ResolveRearPress(bool shifted, bool usable)
        {
            return shifted || (sButtonRoute && sRemapped && sRearTrigger &&
                !usable && sButtons.TryMeleePress());
        }

        // Native hint backgrounds use half the current fade alpha. Keep the
        // same curve, with a denser neutral tint against the FPS sky. The
        // text and key glyphs use their own, untouched color.
        public static Vector4 HintBackground(Vector4 original)
        {
            if (!RenderActive) return original;
            return new Vector4(.30f, .29f, .27f, Math.Min(1f, 1.94f * original.W));
        }

        // Center the long native spell-book messages below both health bars.
        // Narrow boxes that fit between the HUD and the right edge can stay high.
        public static float TopHintY(float original, Vector2 size, Point screen)
        {
            if (!RenderActive) return original;
            return HintCenter(original, size, screen, (screen.X-size.X)*.5f);
        }

        public static float TutorialHintY(float original, Vector2 size, Point screen)
        {
            if (!RenderActive) return original;
            return HintCenter(original, size, screen, screen.X*.95f-size.X);
        }

        internal static float HintCenter(float original, Vector2 size, Point screen, float left)
        {
            float half = Math.Max(40f, size.Y * .5f);
            float s = Math.Min(screen.X/1120f, screen.Y/720f);
            float top = Math.Max(64f, screen.Y * .075f);
            // CombatHud draws its shield at y=53..85 and one status to 112.
            if (sCombatHud && left < 240f*s + 20f)
            {
                // Round the HUD boundary to a screen pixel first. CLR2 x86
                // may otherwise retain extra precision until the next store.
                double scale = Math.Min(screen.X/1120.0, screen.Y/720.0);
                top = Math.Max(top, (float)Math.Ceiling(112.0*scale) + 19f);
            }
            float y = (float)Math.Ceiling(top + half);
            return y + half + 12f <= screen.Y ? y : original;
        }

        private static class HallEntry
        {
            internal static readonly Magicka.Levels.SpawnPoint Back =
                new Magicka.Levels.SpawnPoint("wc_s2","back",true);
            internal static readonly Magicka.Levels.SpawnPoint Start =
                new Magicka.Levels.SpawnPoint("wc_s2","start",true);
        }

        // A dungeon checkpoint can re-run wc_s2's Init action, which sets
        // tutorial_complete back to zero. The normal exit uses "back0..3",
        // whereas entry from Vlad uses "start0..3". Only change the result
        // of the condition check on that return, never the level or save.
        internal static bool IsCastleReturn(string scene, string counter,
            Magicka.Levels.SpawnPoint point, Magicka.Network.NetworkState mode)
        {
            return mode == Magicka.Network.NetworkState.Offline &&
                String.Equals(scene,"wc_s2",StringComparison.OrdinalIgnoreCase) &&
                String.Equals(counter,"tutorial_complete",StringComparison.Ordinal) &&
                point.Equals(HallEntry.Back);
        }

        public static int TutorialProgress(int value,
            Magicka.Levels.Triggers.Conditions.Counter condition, Magicka.Network.NetworkState mode)
        {
            if (!sEnabled || value != 0 || condition == null || condition.Name != "tutorial_complete")
                return value;
            Magicka.Levels.GameScene scene = condition.Scene;
            if (scene == null || scene.Level == null || scene.Level.CurrentScene != scene)
                return value;
            return IsCastleReturn(scene.Name,condition.Name,scene.Level.NextSceneSpawnPoint,mode) ? 1 : value;
        }

        // md_s2 permits leaving before its own EndCutscene and EnableInput.
        // Leave the native exit unconsumed so it can be evaluated next frame.
        public static bool DeferVillageExit(string trigger, Magicka.Levels.GameScene scene,
            bool forced, Magicka.Network.NetworkState mode)
        {
            if (!sEnabled || forced || mode != Magicka.Network.NetworkState.Offline ||
                trigger != "nextscene" || scene == null ||
                !String.Equals(scene.Name, "md_s2", StringComparison.OrdinalIgnoreCase) ||
                scene.Level == null || scene.Level.CurrentScene != scene) return false;
            PlayState state = scene.PlayState;
            if (state == null || state.Level != scene.Level) return false;
            if (state.IsInCutscene) return true;
            try
            {
                Assembly game = typeof(PlayState).Assembly;
                const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
                const BindingFlags singleton = BindingFlags.Static | BindingFlags.NonPublic;
                // DisableInput uses the Level as its lock owner. EndCutscene
                // precedes EnableInput by 0.5 seconds, or 1 second after skip.
                Type controls = game.GetType("Magicka.GameLogic.Controls.ControlManager");
                object manager = controls.GetField("mSingelton", singleton).GetValue(null);
                if (manager != null && ((System.Collections.IList)controls.GetField(
                    "mLimitInput", instance).GetValue(manager)).Contains(scene.Level)) return true;

                // HideAll leaves persistent hints intact. Only retire this
                // encounter's reminder, never a new hint queued in its place.
                Type tutorial = game.GetType("Magicka.Graphics.TutorialManager");
                object hud = tutorial.GetField("mSingelton", singleton).GetValue(null);
                const int bombers = -967865222; // native hash of #tu_text_hint_bombers
                if (hud != null && (int)tutorial.GetField("mNewHint", instance).GetValue(hud) == bombers)
                    tutorial.GetMethod("RemoveHint").Invoke(hud, null);
            }
            catch (Exception error) { LogError(error); }
            return false;
        }

        // The tutorial atlas has fixed shift+click, space and primary mouse
        // sprites. Retain the native element sequence, wheel and gamepad hints.
        // Only omit the conflicting icons when their labels carry the new key.
        public static int TutorialIcons(int animation, string text)
        {
            if (!sEnabled || !sRemapped || String.IsNullOrEmpty(text)) return animation;
            if (text.IndexOf(" G") >= 0) animation &= ~0x4000;
            if (!FpsLayout) return animation;
            if (animation == 1 && text.IndexOf(" " + InteractionLabel) >= 0) return 0;
            if (animation == 0x10000 && (text.IndexOf("ЛКМ") >= 0 || text.IndexOf("ПКМ") >= 0 ||
                text.IndexOf("LMB") >= 0 || text.IndexOf("RMB") >= 0)) return 0;
            if (Swapped) animation &= ~(0x0800 | 0x1000);
            return animation;
        }

        public static string TutorialText(string text, int animation)
        {
            if (!sEnabled || !sRemapped || String.IsNullOrEmpty(text)) return text;
            if ((animation & 0x4000) != 0 || (animation & 0x20) != 0)
                text = text.Replace("пробел", "G").Replace("Пробел", "G")
                    .Replace("the Spacebar", "G").Replace("tapping Space", "tapping G");
            if (!FpsLayout) return text;
            // Force and Area hints can include an element flag in the same animation.
            if (Swapped && (animation & (0x0800 | 0x1000)) != 0)
                text = text.Replace("правую кнопку мыши", "левую кнопку мыши")
                    .Replace("Right Mouse Button", "Left Mouse Button");
            if (animation == 16)
                return text.Replace("клавиши W", "клавиши 2").Replace("pressing W", "pressing 2");
            if (animation == 0x10000 && text.IndexOf("веревку") >= 0)
                return "Подойдите к верёвке и перерубите её мечом. Нажмите " +
                    (Swapped ? "ПКМ" : "ЛКМ") + ".";
            if (animation == 0x10000 && text.IndexOf("rope") >= 0)
                return "Stand close to the rope and cut it with your sword using " +
                    (Swapped ? "RMB" : "LMB") + ".";
            if (animation == 1 && text.IndexOf("стойку") >= 0)
                return "Подойдите к оружейной стойке и нажмите " + InteractionLabel + ", чтобы взять посох и меч.";
            if (animation == 1 && text.IndexOf("rack", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Walk up to the weapon rack and press " + InteractionLabel + " to take your staff and sword.";
            if (V2Profile && animation == (0x400 | 0x2000) && text.IndexOf("промокла") >= 0)
                return "Промокли? Нажмите F, затем СКМ. На сухой мантии огонь опасен.";
            if (animation == (0x400 | 0x2000) && text.IndexOf("промокла") >= 0)
                return "Мантия промокла. Нажмите " + (V3Profile ? V3HintKeys.FireLabel + ", затем СКМ" : "F, затем C") + ", чтобы высохнуть перед разрядом молнии. Если уже высохли, огонь подожжёт мантию.";
            if (animation == 0x2000)
            {
                if (V2Profile || V3Profile) return text;
                return text.Replace("средняя кнопка мыши", "C или средняя кнопка мыши")
                    .Replace("Middle Mouse Button", "C or Middle Mouse Button");
            }
            return text;
        }

        // The Russian stock table repeats the English fairy lines. Localize
        // only at display time, after the cached dialogue has been resolved.
        public static string FairyCaption(string text, int owner)
        {
            const int fairy = -796855018; // Helper.GetHashCodeCustom("#ent_fairy")
            if (owner != fairy || String.IsNullOrEmpty(text) || !RenderActive ||
                !sRemapped || !DialProfile ||
                Magicka.Localization.LanguageManager.Instance.CurrentLanguage != Magicka.Localization.Language.rus)
                return text;
            switch (text.Trim())
            {
                case "Fairy": return "Фея";
                case "Hey!": return "Эй!";
                case "Heya!": return "Привет!";
                case "Listn'!": return "Слушай!";
                case "Hey! Listn'!": return "Эй, послушай!";
                case "Maybe you can cast spells on enemies?": return "Может, колданёшь по врагам?";
                case "If you die, I will hate you!": return "Если умрёшь, я тебя возненавижу!";
                case "I think there's something going on!": return "Кажется, что-то происходит!";
                case "You should look for ways to complete this level!": return "Поищи способ пройти этот уровень!";
                case "Explore the level! You never know what you might find!": return "Осмотрись! Вдруг найдёшь что-нибудь?";
                default: return text;
            }
        }

        // The game thread publishes a caption only after the native wheel has
        // picked an allowed entry. Never read or edit the player's spell queue.
        // Only untranslated labels in the Russian stock tables. Preserve
        // existing community translations and all other language packs.
        private static string RussianMagickName(string name)
        {
            switch (name)
            {
                case "Napalm": return "Напалм";
                case "Portal": return "Портал";
                case "Tractor Pull": return "Притяжение";
                case "Propp's Party Plasma": return "Праздничная плазма Проппа";
                case "Levitation": return "Левитация";
                case "Chain Lightning": return "Цепная молния";
                case "Confuse": return "Замешательство";
                case "The Wave": return "Волна";
                case "Performance Enchantment": return "Чары усиления";
                case "Spray of Judgment": return "Струя возмездия";
                case "Amalgameddon": return "Амальгамеддон";
                default: return name;
            }
        }

        private static int sReadyName;
        public static string ReadyMagickName(Magicka.Localization.LanguageManager language, int key)
        {
            string name = language.GetString(key);
            if (!sEnabled || !sRemapped || !FpsLayout || !sButtonRoute ||
                language.CurrentLanguage != Magicka.Localization.Language.rus) return name;
            sReadyName = key;
            return RussianMagickName(name);
        }

        private static bool sRecipeTurn;
        internal static volatile WheelRecipe Recipe;
        internal static volatile string ThawNotice;

        internal sealed class WheelRecipe
        {
            internal readonly string Text;
            internal readonly int Started;
            private readonly MagickType type;
            private readonly Elements needs;
            private static readonly PropertyInfo Shape = typeof(Avatar)
                .GetProperty("Polymorphed", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            private static FieldInfo tutorial, enabledElements, enabledCasts;

            internal volatile bool Ready;
            internal bool MatchesPrompt(Avatar avatar)
            {
                // The native prompt runs before this tick's element input.
                // Recheck the resolved slots, including Ice and Steam.
                if (!sChantingMagick || sReadyName == 0 ||
                    sReadyName != Magicka.GameLogic.Spells.Magick.NAME_LOCALIZATION[(int)type]) return false;
                Elements[] combo = SpellManager.Instance.GetMagickCombo(type);
                Magicka.StaticList<Spell> queue = avatar.SpellQueue;
                if (combo == null || queue == null || queue.Count != combo.Length) return false;
                for (int i = 0; i < combo.Length; ++i)
                    if (queue[i].Element != combo[i]) return false;
                return true;
            }

            private WheelRecipe(MagickType choice, string text, Elements required, int now)
            {
                type = choice;
                Text = text;
                needs = required;
                Started = now;
            }

            // In both FPS layouts 1..4 are unconditional aliases for the
            // upper row. Use them to keep even an eight-press sequence short.
            internal static string KeysFor(Elements[] combo, out Elements required)
            {
                required = Elements.None;
                if (combo == null || combo.Length < 1 || combo.Length > 5) return null;
                string keys = "";
                foreach (Elements e in combo)
                {
                    switch (e)
                    {
                        case Elements.Water: keys += "1"; break;
                        case Elements.Life: keys += "2"; break;
                        case Elements.Shield: keys += "3"; break;
                        case Elements.Cold: keys += "4"; break;
                        case Elements.Lightning: keys += "Q"; break;
                        case Elements.Arcane: keys += "E"; break;
                        case Elements.Earth: keys += "R"; break;
                        case Elements.Fire: keys += "F"; break;
                        case Elements.Steam: keys += "T"; required |= Elements.Water | Elements.Fire; continue;
                        case Elements.Ice: keys += "I"; required |= Elements.Water | Elements.Cold; continue;
                        default: return null;
                    }
                    required |= e;
                }
                // Amalgameddon needs water beside lightning. Freeze it first,
                // add lightning and thaw it back to water on the last press.
                if (keys == "E1Q")
                {
                    required |= Elements.Cold | Elements.Fire;
                    return V3Profile ? "E14Q" + V3HintKeys.FireLabel : "E14QF";
                }
                // The newest matching slot wins. Place another fire/cold
                // before water to preserve the earlier standalone element.
                keys = keys.Replace("T", keys.IndexOf('F') >= 0 ? "F1" : "1F")
                           .Replace("I", keys.IndexOf('4') >= 0 ? "41" : "14");
                return V3Profile && V3HintKeys.InteractOnF ? keys.Replace('F','B') : keys;
            }

            internal static bool MayPrepare(Avatar avatar, Elements required)
            {
                return Shape != null && !(bool)Shape.GetValue(avatar,null) &&
                    TutorialAllows(required,false);
            }

            private static bool TutorialAllows(Elements required) { return TutorialAllows(required,true); }
            private static bool TutorialAllows(Elements required, bool needMagick)
            {
                if (tutorial == null)
                {
                    Type t = typeof(Game).Assembly.GetType("Magicka.Graphics.TutorialManager");
                    if (t == null) return false;
                    const BindingFlags field = BindingFlags.NonPublic | BindingFlags.Instance;
                    enabledElements = t.GetField("mEnabledElements", field);
                    enabledCasts = t.GetField("mEnabledCastTypes", field);
                    tutorial = t.GetField("mSingelton", BindingFlags.NonPublic | BindingFlags.Static);
                }
                if (tutorial == null || enabledElements == null || enabledCasts == null) return false;
                object manager = tutorial.GetValue(null);
                if (manager == null) return false;
                bool[] casts = enabledCasts.GetValue(manager) as bool[];
                if ((needMagick && (casts == null || casts.Length <= (int)CastType.Magick || !casts[(int)CastType.Magick])) ||
                    ((Elements)enabledElements.GetValue(manager) & required) != required) return false;
                // Check availability, not the short cooldown between repeated keys.
                Magicka.CoreFramework.CoreGame.ElementManager elements =
                    Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance;
                for (int bit = 1; bit <= 128; bit <<= 1)
                    if (((int)required & bit) != 0 && !elements.GetElement((Elements)bit).Enabled) return false;
                return true;
            }

            internal static bool MayCast(CastType type)
            {
                if (!TutorialAllows(Elements.None,false)) return false;
                bool[] casts = enabledCasts.GetValue(tutorial.GetValue(null)) as bool[];
                return casts != null && (int)type < casts.Length && casts[(int)type];
            }

            // Read only, after native input. Special runs before ConjureFire
            // in the same tick, so show C separately once the slot exists.
            internal static string Thaw(Avatar a)
            {
                if (!sButtonRoute || !sInputAllowedAtStart || !sRemapped || !FpsLayout ||
                    sControlHelp || sDialTick || sBuilding || sGripped || a == null ||
                    !a.HasStatus(StatusEffects.Frozen) || a.StatusMagnitude(StatusEffects.Frozen) <= .125f ||
                    a.Dead || a.IsImmortal || a.IsEthereal || a.IsStunned || a.IsGripped || a.IsEntangled ||
                    a.IsInAEvent || a.IsFocused || a.IsBlocking || a.CurrentSpell != null ||
                    a.CastType != CastType.None || a.CurrentState is Magicka.GameLogic.Entities.CharacterStates.ChargeState ||
                    a.HasStatus(StatusEffects.Greased) || a.HasStatus(StatusEffects.Wet) ||
                    (a.IsSelfShielded && !a.IsSolidSelfShielded) || a.HitPoints <= 2f*Defines.SPELL_DAMAGE_SELF_FIRE ||
                    a.Player == null || a.Player.InputQueue.Count != 0 || !MayPrepare(a,Elements.Fire)) return null;
                bool[] casts = enabledCasts.GetValue(tutorial.GetValue(null)) as bool[];
                if (casts == null || casts.Length <= (int)CastType.Self || !casts[(int)CastType.Self]) return null;
                Magicka.StaticList<Spell> q = a.SpellQueue;
                if (q.Count == 0)
                {
                    if (SecondSpellLayer || (V2Profile && sDial.Upper) || !Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>
                        .Instance.CanCast(Elements.Fire)) return null;
                    if (V2Profile) return "Оттаять   F, затем СКМ   ·   Возможен урон";
                    return "Оттаять   F, затем C   ·   Возможен урон";
                }
                return q.Count == 1 && q[0].Element == Elements.Fire && q[0].FireMagnitude == 1f
                    ? (V2Profile ? "Оттаять   СКМ   ·   Возможен урон" : "Оттаять   C   ·   Возможен урон") : null;
            }

            internal static WheelRecipe Read(Avatar avatar, WheelRecipe old, bool turned, int now)
            {
                if (!turned && (old == null || unchecked((uint)(now-old.Started)) >= 3600u)) return null;
                if (!sEnabled || !sRemapped || !sButtonRoute || !sInputAllowedAtStart || !FpsLayout ||
                    sDialTick || sControlHelp || sGripped || avatar == null || avatar.Dead ||
                    Shape == null || (bool)Shape.GetValue(avatar, null) ||
                    !Game.Instance.Focused || avatar.PlayState == null || avatar.PlayState.IsPaused ||
                    avatar.PlayState.IsInCutscene) return null;
                Player player = avatar.Player;
                if (player == null || !player.Playing || player.IsNetworkGamer ||
                    !Object.ReferenceEquals(player.Avatar, avatar) || player.IconRenderer == null) return null;
                MagickType choice = player.IconRenderer.TomeMagick;
                if (choice <= MagickType.None || choice >= MagickType.NrOfMagicks ||
                    (!turned && old.type != choice) || (player.UnlockedMagicks & (1UL << (int)choice)) == 0 ||
                    !SpellManager.Instance.IsMagickAllowed(player, avatar.PlayState.GameType, choice)) return null;
                if (!turned) return TutorialAllows(old.needs) ? old : null;
                Elements required;
                string keys = KeysFor(SpellManager.Instance.GetMagickCombo(choice), out required);
                if (keys == null || !TutorialAllows(required)) return null;
                string name = Magicka.Localization.LanguageManager.Instance.GetString(
                    Magicka.GameLogic.Spells.Magick.NAME_LOCALIZATION[(int)choice]);
                if (String.IsNullOrEmpty(name)) return null;
                if (Magicka.Localization.LanguageManager.Instance.CurrentLanguage == Magicka.Localization.Language.rus)
                    name = RussianMagickName(name);
                string line = name + "    ";
                foreach (char key in keys) line += key + " ";
                return new WheelRecipe(choice, line + "  → G", required, now);
            }
        }

        // Keep only an interrupted, confirmed Z across the native root pause.
        // Never reconstruct a plan from a hand which merely looks like armor.
        private sealed class ArmorPause
        {
            private static ArmorPause saved;
            private readonly SpellPreset plan = sV3Plan;
            private readonly Avatar owner = sV3Owner;
            private readonly Player player = sV3ArmorPlayer;
            private readonly object room = sV3Scene, controller = sController;
            private readonly object hand = sV3Owner.SpellQueue, state = sV3Owner.PlayState;
            private readonly bool swapped = Swapped;
            private bool confirmed, closing;
            private int unpausedAt;
            private static object watched;
            private static volatile bool lost;

            // Also catch focus loss between two updates (e.g. suspended window).
            private static void Lost(object sender, EventArgs args) { lost = true; }

            private static bool WatchFocus()
            {
                object form = typeof(Game).GetProperty("Form").GetValue(Game.Instance, null);
                if (form == null) return false;
                if (!Object.ReferenceEquals(watched,form))
                {
                    form.GetType().GetEvent("LostFocus").AddEventHandler(form, new EventHandler(Lost));
                    watched = form;
                }
                return true;
            }

            private bool Valid(object source, PlayState ps)
            {
                return !lost && Game.Instance.Focused && sEnabled && V3Profile && Swapped == swapped &&
                    !sRestorePending && source != null && Object.ReferenceEquals(source,controller) &&
                    !IsBindingCaptureActive(source) && !CameraRig.SwitchDown(Game.Instance.KeyboardState) &&
                    ps != null && ps.Initialized && !ps.IsInCutscene && ps.Level != null && !ps.Level.Busy &&
                    Object.ReferenceEquals(state,ps) && Object.ReferenceEquals(owner.PlayState,ps) &&
                    room != null && Object.ReferenceEquals(room,ps.Level.CurrentScene) &&
                    player != null && Object.ReferenceEquals(owner.Player,player) &&
                    Object.ReferenceEquals(player.Avatar,owner) && player.Playing &&
                    !player.IsNetworkGamer && SpireView.Local() && !owner.Dead &&
                    !owner.IsInAEvent && !owner.IsGripped && !owner.IsFocused && player.InputQueue.Count == 0 &&
                    Object.ReferenceEquals(hand,owner.SpellQueue) &&
                    SpellQueueView.Snapshot(owner.SpellQueue) == plan.Expected;
            }

            private static class Menu
            {
                const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                static readonly Type Root = typeof(Game).Assembly.GetType(
                    "Magicka.GameLogic.GameStates.InGameMenus.InGameMenu", true);
                static readonly FieldInfo Stack = Root.GetField("sMenuStack",Flags),
                    Next = Root.GetField("sNextMenu",Flags), Source = Root.GetField("sController",Flags);
                static readonly PropertyInfo Current = Root.GetProperty("CurrentMenu",Flags);

                internal static bool Main(object source)
                {
                    System.Collections.ICollection stack = Stack.GetValue(null) as System.Collections.ICollection;
                    object top = Current.GetValue(null,null);
                    return stack != null && stack.Count == 1 && Next.GetValue(null) == null &&
                        Object.ReferenceEquals(Source.GetValue(null),source) && top != null &&
                        top.GetType().FullName == "Magicka.GameLogic.GameStates.InGameMenus.InGameMenuMain";
                }
            }

            internal static void Observe(object source, PlayState ps, bool before)
            {
                if (saved == null && !sV3ArmorPaused) return;
                try
                {
                    if (saved == null)
                    {
                        // Esc reaches PollV3Actions before native TogglePause.
                        // A tentative handoff must be confirmed by this tick's AfterInput.
                        if (ps == null || (!ps.IsPaused && (!before ||
                            !Game.Instance.KeyboardState.IsKeyDown(Keys.Escape)))) return;
                        if (sChainFlight || sV3Op != 3 || sV3Pending != 0 || sV3Plan.Target != 0x41118 ||
                            sV3Plan.Step == 0 || sV3Plan.Awaiting || sV3Owner == null ||
                            !Object.ReferenceEquals(sAvatar,sV3Owner) || sControlHelp || sGripped) return;
                        lost = false;
                        if (!WatchFocus()) return;
                        saved = new ArmorPause();
                        sV3Plan = new SpellPreset();
                        CancelV3Plan(); // ResetButtons may now clear everything else as usual.
                    }
                    if (!saved.Valid(source,ps)) { saved = null; return; }
                    if (ps.IsPaused)
                    {
                        if (saved.closing || !Menu.Main(source)) { saved = null; return; }
                        saved.confirmed = true;
                    }
                    else if (!saved.confirmed)
                    {
                        if (!before) saved = null;
                    }
                    else
                    {
                        // UnlimitInput imposes another 0.1 s of blocked input.
                        if (!saved.closing) { saved.closing = true; saved.unpausedAt = Environment.TickCount; }
                        if (unchecked((uint)(Environment.TickCount - saved.unpausedAt)) > 500u ||
                            !Menu.Main(source)) saved = null;
                    }
                }
                catch (Exception) { saved = null; }
            }

            // Only called on a valid gameplay input tick. ResetV3's neutral
            // latch and PollV3Armor still require a fresh Z and all cast guards.
            internal static void ReturnToPlay(Avatar avatar, KeyboardState keys)
            {
                ArmorPause p = saved;
                if (p == null || !p.closing || keys.IsKeyDown(Keys.Escape)) return;
                saved = null;
                if (lost || !Object.ReferenceEquals(p.owner,avatar) || sV3Op != 0 ||
                    !Object.ReferenceEquals(p.controller,sController) || sControlHelp || sGripped ||
                    keys.IsKeyDown(Keys.Tab) || SpellQueueView.Snapshot(avatar.SpellQueue) != p.plan.Expected) return;
                sV3Plan = p.plan;
                sV3Op = 3;
                sV3ArmorPaused = true;
                sV3Owner = p.owner;
                sV3ArmorPlayer = p.player;
                sV3Scene = p.room;
            }
        }

        private static void ResetButtons()
        {
            Recipe = null;
            sRecipeTurn = false;
            sButtons.Reset();
            sDial.Reset();
            ResetV2();
            ResetV3();
            ResetFavorites();
            sDialTick = false;
            sButtonRoute = false;
            sAimCursor = 0;
            sGripped = sChantingMagick = false;
            ThawNotice = null;
            sControlHelp = false;
        }

        private static void PollActions(KeyboardState keys, Avatar avatar, ref int dx, ref int dy)
        {
            if (!FpsLayout || NativeOwnsLocomotion(avatar) || avatar.IsFocused)
            {
                ResetButtons();
                return;
            }
            MouseState mouse = Game.Instance.MouseState;
            bool left = mouse.LeftButton == ButtonState.Pressed;
            bool right = mouse.RightButton == ButtonState.Pressed;
            sRearTrigger = false;
            if (keys.IsKeyDown(Keys.F1) && !sHelpKey) sControlHelp = !sControlHelp;
            sHelpKey = keys.IsKeyDown(Keys.F1);
            if (V3Profile)
            {
                ArmorPause.ReturnToPlay(avatar,keys);
                PollV3Actions(keys, avatar, mouse, ref dx, ref dy);
                return;
            }
            if (V2Profile)
            {
                PollV2Actions(keys, avatar, mouse, ref dx, ref dy);
                return;
            }
            bool primary = sSwapCastMoveButtons ? right : left;
            bool secondary = sSwapCastMoveButtons ? left : right;
            bool self = mouse.MiddleButton == ButtonState.Pressed || keys.IsKeyDown(Keys.C);
            bool use = keys.IsKeyDown(InteractionKey);
            bool shift = keys.IsKeyDown(Keys.LeftShift);
            bool area = DialProfile && (keys.IsKeyDown(Keys.Z) ||
                mouse.XButton2 == ButtonState.Pressed);
            if (DialProfile)
            {
                int physical = (keys.IsKeyDown(Keys.D1) ? 1 : 0) | (keys.IsKeyDown(Keys.D2) ? 2 : 0) |
                    (keys.IsKeyDown(Keys.D3) ? 4 : 0) | (keys.IsKeyDown(Keys.D4) ? 8 : 0) |
                    (keys.IsKeyDown(Keys.Q) ? 16 : 0) | (keys.IsKeyDown(Keys.E) ? 32 : 0) |
                    (keys.IsKeyDown(Keys.R) ? 64 : 0) | (keys.IsKeyDown(Keys.F) ? 128 : 0);
                bool trigger = keys.IsKeyDown(Keys.X) || mouse.XButton1 == ButtonState.Pressed;
                bool blocked = sControlHelp || keys.IsKeyDown(Keys.Escape) ||
                    keys.IsKeyDown(Keys.Tab) || sGripped;
                bool busy = self || use || area || sButtons.Casting || sButtons.Attacking;
                bool favorite = PollFavorites(keys, trigger, shift, blocked || sDial.View!=0,
                    busy || left || right || physical!=0, avatar.SpellQueue.Count!=0, dx,dy);
                sDialTick = sDial.Poll(physical, shift, trigger && !favorite,
                    left, right, busy || blocked || sChantingMagick || favorite, dx, dy) || favorite;
                PrepareFavorite(avatar, blocked || use || keys.IsKeyDown(Keys.LeftControl) ||
                    sDial.Pressed!=0 || (sDialTick && sFavorites.Request<0),
                    busy || left || right || keys.IsKeyDown(Keys.G));
                if (sBuilding) sButtons.Reset();
                if (sDialTick)
                {
                    dx = dy = 0;
                    // Re-arm only on a neutral sample. No strike after a held
                    // selection click, no cast on an RMB cancellation.
                    sButtons.Reset();
                }
            }
            sButtons.Update(primary, secondary || area, self, use, shift || area,
                !DialProfile && sAimCursor > 0 && !avatar.Chanting);
            sButtonRoute = true;
        }
        private static MethodInfo sIsValidMouseKey;
        private static Type sMouseButtonType;
        private static FieldInfo sInvertedField;
        private static bool sAppliedInverted;
        // Tutorial prompts refer to vanilla RMB casting. Keep native mouse
        // bindings unless the user explicitly opts into the old FPS swap.
        private static bool sSwapCastMoveButtons;
        // Wait for a verified native arm model. The provisional flat black
        // sleeve/staff drawing is opt-in (F9) so it cannot obscure the game.
        private static bool sShowHands = false;
        private static bool sTwoSidedGeometry = true;
        private static bool sReconstructedCeilings;
        private static bool sMirrorDungeonWalls = true;
        private static float sIndoorFill = .21f;
        private static bool sLocalLightPass;
        private static volatile bool sDrawActive;
        // Render bridges (sky, two-sided culling) must survive interaction,
        // dialogue and cutscenes even when locomotion input is suspended.
        private static volatile bool sRenderActive;
        private static volatile bool sMineFallView;
        private static volatile bool sHandsCasting;
        private static volatile bool sHandsAttacking;
        private static volatile float sHandsMovementAmount;
        // Pack the two axes into one render-thread snapshot. The weapon
        // animation samples it once, even if the player changes direction.
        internal static volatile int SwordDirection;
        private static Camera sSavedCamera;
        private static Vector3 sOriginalCameraDirection;
        private static Vector3 sOriginalCameraUp;
        private static float sOriginalNear;
        private static float sOriginalFar;
        private static bool sOriginalCameraCollision = true;
        private static int sLastErrorTick;
        private static int sRenderDrawAttempts;
        private static int sRenderDrawResumptions;
        private static int sRenderPresentAttempts;
        private static int sRenderPresentSuccesses;
        private static int sRenderPresentFailures;
        private static int sRenderPresentInvalidOperationFailures;
        private static int sRenderPresentDeviceLostFailures;
        private static int sRenderPresentDeviceNotResetFailures;
        private static int sRenderPresentDriverInternalFailures;
        private static int sLogicUpdateCompletions;
        private static int sRenderLastLogicTick;
        private static int sRenderDrawSerial;
        private static int sRenderCompletedSerial;
        private static int sRenderLastDrawTick;
        private static int sRenderLastPresentTick;
        private static int sRenderDeviceResetCount;
        private static int sRenderLastResetTick = -1;
        private static string sRenderLastPresentDeviceStatus;
        private static string sRenderLastPresentFailure;
        private static bool sRenderLastPresentDeviceDisposed;
        private static int sRenderLastPresentWidth;
        private static int sRenderLastPresentHeight;
        private static int sRenderProbeRequestedId;
        private static int sRenderProbeCompletedId;
        private static bool sRenderProbePending;
        private static bool sRenderProbeOk;
        private static string sRenderProbeError;
        private static string sRenderProbeUtc;
        private static int sRenderProbePixelCount;
        private static int sRenderProbeNonblackCount;
        private static System.Collections.ArrayList sRenderProbeRegions;
        private static bool sConfigLoaded;
        private static bool sInputDiagnostics;
        private static readonly bool sTestBridge = Environment.GetEnvironmentVariable("MAGICKA_FPS_TEST_BRIDGE") == "1";
        private static int sLastInputDiagnosticTick;

        private static float sEnclosureEmissive = 0.3f;
        private static bool sSkipLegalNotice;
        private static bool sSuppressAnimationPush;
        internal static float EnclosureEmissive { get { return sEnclosureEmissive; } }
        public static bool HandsEnabled { get { return HudEnabled && sShowHands && !sShoulderVisible; } }
        internal static bool HandsRenderAllowed { get { return sEnabled && sShowHands && sRenderActive && !sShoulderVisible; } }

        // SemanticBridge owns the CLR2-safe protocol and pipe implementation.
        // RuntimeHooks supplies only private FPS state and native input points.

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private static volatile int sGameMouseWindow;
        private static bool OwnsMouseWindow()
        {
            // Focused is a cached WinForms value. Recheck the live HWND on
            // both threads at the point where a warp or a delta is used.
            int window = sGameMouseWindow;
            return window != 0 && Game.Instance.Focused && GetForegroundWindow().ToInt32()==window;
        }

        // Game.Draw owns XNA's mouse polling. The logic thread must never poll
        // or warp the same cursor concurrently with that snapshot. Draw's
        // wait-for-channel loop reuses this snapshot instead of replaying look.
        public static void BeginMouseFrame()
        {
            RenderFrameStarted();
            try
            {
                // Magicka is x86. Read the XNA Form handle on its owning thread.
                sGameMouseWindow = Game.Instance.Window.Handle.ToInt32();
                sRenderMouse = Mouse.GetState();
                Microsoft.Xna.Framework.Rectangle client = Game.Instance.Window.ClientBounds;
                // Game.Focused is cached by the last Update. The other Magicka
                // window may already be in front before the next Draw runs.
                bool active = sCaptureMouse && client.Width >= 200 && client.Height >= 200 &&
                    OwnsMouseWindow();
                sMouseCenterX = client.Width / 2;
                sMouseCenterY = client.Height / 2;
                bool acquire = sRelativeMouse.SampleFrame(sRenderMouse.X, sRenderMouse.Y,
                    sMouseCenterX, sMouseCenterY, client.X, client.Y, active, Environment.TickCount);
                if (!active) return;
                if (!sCaptureMouse || !OwnsMouseWindow())
                {
                    sRelativeMouse.Sample(0,0,0,0,false);
                    return;
                }
                Mouse.SetPosition(sMouseCenterX, sMouseCenterY);
                // Confirm the new monitor's effective centre during acquisition.
                if (acquire)
                {
                    MouseState centered = Mouse.GetState();
                    if (sCaptureMouse && OwnsMouseWindow())
                        sRelativeMouse.SetRecenterResult(centered.X, centered.Y);
                    else sRelativeMouse.Sample(0,0,0,0,false);
                }
            }
            catch (Exception error)
            {
                sRelativeMouse.Sample(0,0,0,0,false);
                LogError(error);
            }
        }

        public static MouseState RenderMouseState() { return sRenderMouse; }

        // Keep vanilla button handling (spells, melee, interactions) but stop
        // its overhead mouse-to-ground movement and target-lock pointer warp
        // from fighting FPS WASD and relative look.
        public static void NativeMouseDirection(Avatar avatar, Vector2 value, bool inverted)
        {
            if (sEnabled && sRemapped && Object.ReferenceEquals(avatar, sAvatar))
            {
                if (!NativeOwnsLocomotion(avatar))
                {
                    // Input lock sends an explicit zero. This also stops a ride
                    // that ended inside a cutscene, after FPS gave up the body.
                    if (!sInputAllowedAtStart && value == Vector2.Zero)
                        avatar.UpdateMouseDirection(Vector2.Zero, false);
                    return;
                }
                if (avatar.IsStumbling && !avatar.IsInAEvent && !avatar.IsHypnotized &&
                    !avatar.IsPanicing && !avatar.IsFeared && !avatar.IsCharmed)
                {
                    // The FPS pick ray always points ahead. During a goblin
                    // ride vanilla interprets it as movement even with Move up.
                    // Use the native stick response so a neutral keyboard leaves
                    // PanicState's forced movement intact. G/Boost stays native.
                    Vector2 stick = Vector2.Zero;
                    if (sInputAllowedAtStart)
                    {
                        KeyboardState k = Game.Instance.KeyboardState;
                        float f = (k.IsKeyDown(Keys.W) ? 1f : 0f) - (k.IsKeyDown(Keys.S) ? 1f : 0f);
                        float r = (k.IsKeyDown(Keys.D) ? 1f : 0f) - (k.IsKeyDown(Keys.A) ? 1f : 0f);
                        float sin = (float)Math.Sin(sYaw), cos = (float)Math.Cos(sYaw);
                        // UpdatePadDirection maps stick Y to negative world Z.
                        stick = new Vector2(sin * f - cos * r, -cos * f - sin * r);
                        if (stick.LengthSquared() > 1f) stick.Normalize();
                    }
                    avatar.UpdatePadDirection(stick, inverted);
                    return;
                }
            }
            avatar.UpdateMouseDirection(value, inverted);
        }

        public static void NativeMouseMove(Avatar avatar)
        {
            if (sEnabled && sRemapped && Object.ReferenceEquals(avatar, sAvatar) && !NativeOwnsLocomotion(avatar)) return;
            avatar.MouseMove();
        }

        // FPS movement authority. Injected at CharacterBody.set_Movement entry:
        // while first-person owns the local avatar, only the WASD command may
        // drive its body. Any other writer is replaced and logged once with
        // its call stack (drift diagnostics).
        private static volatile object sAuthorityBody;
        private static Vector3 sAuthorityMovement;
        private static readonly System.Collections.Generic.Dictionary<string, bool> sForeignWriters =
            new System.Collections.Generic.Dictionary<string, bool>();

        public static Vector3 FilterBodyMovement(object body, Vector3 value)
        {
            object owner = sAuthorityBody;
            if (owner == null || !Object.ReferenceEquals(owner, body)) return value;
            Vector3 wanted = sAuthorityMovement;
            Vector3 diff = value - wanted;
            if (diff.X * diff.X + diff.Z * diff.Z > 0.0001f && sInputDiagnostics)
            {
                try
                {
                    string stack = Environment.StackTrace;
                    string key = stack.Length > 600 ? stack.Substring(0, 600) : stack;
                    bool seen;
                    lock (sForeignWriters)
                    {
                        seen = sForeignWriters.ContainsKey(key);
                        if (!seen && sForeignWriters.Count < 50) sForeignWriters[key] = true;
                    }
                    if (!seen)
                        File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                            "MagickaFirstPerson.drift.log"), DateTime.Now.ToString("HH:mm:ss.fff") +
                            " FOREIGN Movement write " + value + " replaced by " + wanted +
                            Environment.NewLine + stack + Environment.NewLine);
                }
                catch { }
            }
            return wanted;
        }

        // Animation "Move" actions push the body along its facing with
        // CharacterBody.AdditionalForce (lunges on casts/attacks). In FPS the
        // facing follows the camera, so the avatar ran by itself wherever the
        // player looked and off ledges. Injected in place of that setter call.
        private static PropertyInfo sAdditionalForce;
        public static void AnimationMoveForce(object body, Vector3 force)
        {
            if (body == null) return;
            object owner = sAuthorityBody;
            // In a party both copies play the same native attack action,
            // including the short step attached to the third-person clip.
            if (sSuppressAnimationPush && owner != null && Object.ReferenceEquals(owner, body) &&
                SpireView.Local()) return;
            if (sAdditionalForce == null)
                sAdditionalForce = body.GetType().GetProperty("AdditionalForce",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            sAdditionalForce.SetValue(body, force, null);
        }

        // AI navigation polygons exclude dynamic passages, even after the
        // tutorial rope breaks. Respect the level's own ForceNavMesh flag.
        private static PropertyInfo sNavMeshProperty;
        private static PropertyInfo sIndoorsProperty;
        private static MethodInfo sNearest;
        private static Vector3 ClampToNavMesh(Avatar avatar, Vector3 movement)
        {
            if (movement.LengthSquared() < 0.0001f) return movement;
            try
            {
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                Magicka.Levels.GameScene scene = state == null || state.Level == null ?
                    null : state.Level.CurrentScene;
                if (scene == null || !scene.ForceNavMesh) return movement;
                // Open outdoor terrain (water fords, shores) is often outside the
                // navmesh; clamping there builds invisible walls. Only seal indoors.
                if (sIndoorsProperty == null)
                    sIndoorsProperty = scene.GetType().GetProperty("Indoors",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (sIndoorsProperty != null && !(bool)sIndoorsProperty.GetValue(scene, null))
                    return movement;
                if (sNavMeshProperty == null)
                    sNavMeshProperty = scene.GetType().GetProperty("NavMesh",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object nav = sNavMeshProperty == null ? null : sNavMeshProperty.GetValue(scene, null);
                if (nav == null) return movement;
                if (sNearest == null)
                    foreach (MethodInfo m in nav.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        if (m.Name == "GetNearestPosition" && m.GetParameters().Length == 3) { sNearest = m; break; }
                if (sNearest == null) return movement;
                Type props = sNearest.GetParameters()[2].ParameterType;
                object defaults = Enum.ToObject(props, 0);
                Vector3 position = avatar.Position;
                object[] here = new object[] { position, null, defaults };
                sNearest.Invoke(nav, here);
                Vector3 onMesh = (Vector3)here[1];
                // Already off the mesh (jump, knockback): never trap the player.
                if ((onMesh.X - position.X) * (onMesh.X - position.X) +
                    (onMesh.Z - position.Z) * (onMesh.Z - position.Z) > 0.5f * 0.5f)
                    return movement;
                Vector3[] candidates = new Vector3[] { movement,
                    new Vector3(movement.X, 0f, 0f), new Vector3(0f, 0f, movement.Z) };
                foreach (Vector3 candidate in candidates)
                {
                    if (candidate.LengthSquared() < 0.0001f) continue;
                    Vector3 direction = Vector3.Normalize(candidate);
                    Vector3 probe = position + direction * 0.6f;
                    object[] args = new object[] { probe, null, defaults };
                    sNearest.Invoke(nav, args);
                    Vector3 nearest = (Vector3)args[1];
                    float dx = nearest.X - probe.X, dz = nearest.Z - probe.Z;
                    if (dx * dx + dz * dz <= 0.35f * 0.35f) return candidate;
                }
                return Vector3.Zero;
            }
            catch (Exception error) { LogError(error); return movement; }
        }

        // Injected before CharacterBody.AddExternalForces applies gravity, i.e.
        // at the end of the body's own movement integration each physics step.
        // Movement commands own only CharacterBody.Movement/DesiredDirection.
        // Native physics remains authoritative for Position/Velocity; this hook
        // is read-only diagnostics, never a second physics integrator.
        private static FieldInfo fGround, fPushed, fJumping, fLeaving, fMaxSpeed, fSpeedMul;
        private static PropertyInfo pBodyVelocity;
        private static int sVelocityLogTick;
        private static int sPhysCalls, sPhysMatched, sPhysLogTick;
        public static void AfterCharacterForces(object body)
        {
            object owner = sAuthorityBody;
            sPhysCalls++;
            if (sInputDiagnostics && unchecked(Environment.TickCount - sPhysLogTick) > 1000)
            {
                sPhysLogTick = Environment.TickCount;
                try
                {
                    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                        "MagickaFirstPerson.drift.log"), DateTime.Now.ToString("HH:mm:ss.fff") +
                        " PHYS calls=" + sPhysCalls + " matched=" + sPhysMatched + " authority=" +
                        (owner == null ? "null" : owner.GetHashCode().ToString()) + " body=" +
                        body.GetHashCode() + Environment.NewLine);
                }
                catch { }
            }
            if (owner == null || !Object.ReferenceEquals(owner, body)) return;
            sPhysMatched++;
            try
            {
                if (fGround == null)
                {
                    Type t = body.GetType();
                    BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                    fGround = t.GetField("mIsTouchingGround", f); fPushed = t.GetField("mIsPushed", f);
                    fJumping = t.GetField("mIsJumping", f); fLeaving = t.GetField("mIsLeavingGround", f);
                    fMaxSpeed = t.GetField("mMaxSpeed", f); fSpeedMul = t.GetField("mSpeedmultiplier", f);
                    pBodyVelocity = t.GetProperty("Velocity", f);
                }
                if (!(bool)fGround.GetValue(body) || (bool)fPushed.GetValue(body) ||
                    (bool)fJumping.GetValue(body) || (bool)fLeaving.GetValue(body)) return;
                Vector3 velocity = (Vector3)pBodyVelocity.GetValue(body, null);
                float speed = (float)fMaxSpeed.GetValue(body) * (float)fSpeedMul.GetValue(body);
                Vector3 wanted = sAuthorityMovement * speed;
                float dx = velocity.X - wanted.X, dz = velocity.Z - wanted.Z;
                if (dx * dx + dz * dz < 0.01f) return;
                if (sInputDiagnostics && unchecked(Environment.TickCount - sVelocityLogTick) > 500)
                {
                    sVelocityLogTick = Environment.TickCount;
                    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                        "MagickaFirstPerson.drift.log"), DateTime.Now.ToString("HH:mm:ss.fff") +
                        " NATIVE grounded velocity " + velocity + " command=" + wanted +
                        " (left to CharacterBody physics)" + Environment.NewLine);
                }
            }
            catch (Exception error) { LogError(error); }
        }

        // Startup Paradox legal-notice queue (Tome): empty it so the preview
        // copy does not stop on the "please read the notice" popup.
        public static System.Collections.Generic.List<string> SkipLegalDocuments(
            System.Collections.Generic.List<string> documents)
        {
            LoadConfig();
            return sSkipLegalNotice ? new System.Collections.Generic.List<string>() : documents;
        }

        private static void SetAuthority(Avatar avatar, Vector3 movement)
        {
            object body = null;
            if (avatar != null)
                body = typeof(Magicka.GameLogic.Entities.Character).GetProperty("CharacterBody",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(avatar, null);
            sAuthorityMovement = movement;
            sAuthorityBody = body;
        }

        // The native controller shows the cursor every tick; while FPS mouse
        // look owns the pointer it must stay hidden (no cursor stuck at the
        // screen centre). Menus/dialogs clear sCaptureMouse and get it back.
        public static void NativeMouseVisible(Microsoft.Xna.Framework.Game game, bool visible)
        {
            if (visible && sEnabled && sRemapped && sCaptureMouse) visible = false;
            game.IsMouseVisible = visible;
        }

        public static void NativeMouseWarp(int x, int y, object controller)
        {
            if (sEnabled && sRemapped && Object.ReferenceEquals(controller, sController)) return;
            if (OwnsMouseWindow()) Mouse.SetPosition(x, y);
        }
        public static void BeforeSceneRender(Scene scene, DataChannel channel)
        {
            try
            {
                LoadConfig();
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                bool liveRender = state != null && state.Initialized && !state.IsPaused && sRenderActive;
#if LIGHTING_LAB
                sMirrorDungeonWalls = LightingLab.RoomEnabled;
                sIndoorFill = LightingLab.Fill;
#endif
                LevelGeometryOverlay.BeforeRender(scene, channel,
                    sEnabled && sRemapped && sAvatar != null && liveRender,
                    sReconstructedCeilings, sMirrorDungeonWalls);
            }
            catch (Exception error) { LogError(error); }
        }
        public static bool HudEnabled { get { return sEnabled && (sDrawActive || sBackgroundView); } }
        // True while the FPS camera pose is applied, including cutscenes and
        // object interaction; render bridges key off this, not locomotion.
        public static bool RenderActive { get { return sEnabled && sRenderActive; } }
        public static float ViewYaw { get { return sYaw; } }
        public static float ViewPitch { get { return sPitch; } }
        public static float HandsMovementAmount { get { return sHandsMovementAmount; } }
        public static bool HandsCasting { get { return sHandsCasting; } }
        internal static bool HandsSelfCasting
        {
            get { return sHandsCasting && V3Profile && sV3Buttons.Query(false, 9, 0); }
        }
        public static bool HandsAttacking { get { return sHandsAttacking; } }

        private static void RenderFrameStarted()
        {
            Interlocked.Increment(ref sRenderDrawAttempts);
            Interlocked.Increment(ref sRenderDrawSerial);
            sRenderLastDrawTick = Environment.TickCount;
        }

        public static void RenderFrameCompleted(object source)
        {
            try
            {
                if (!(source is Game)) return;
                Interlocked.Increment(ref sRenderDrawResumptions);
                Interlocked.Exchange(ref sRenderCompletedSerial, sRenderDrawSerial);
            }
            catch (Exception error) { LogError(error); }
        }

        public static void LogicUpdateCompleted()
        {
            Interlocked.Increment(ref sLogicUpdateCompletions);
            sRenderLastLogicTick = Environment.TickCount;
        }

        public static void PresentFrame(Game game)
        {
            Interlocked.Increment(ref sRenderPresentAttempts);
            try
            {
                GraphicsDevice graphics = game.GraphicsDevice;
                graphics.Present();
                Interlocked.Increment(ref sRenderPresentSuccesses);
                sRenderLastPresentTick = Environment.TickCount;
                sRenderLastPresentFailure = null;
                if (graphics != null)
                {
                    sRenderLastPresentDeviceDisposed = graphics.IsDisposed;
                    sRenderLastPresentDeviceStatus = graphics.GraphicsDeviceStatus.ToString();
                    sRenderLastPresentWidth = graphics.PresentationParameters.BackBufferWidth;
                    sRenderLastPresentHeight = graphics.PresentationParameters.BackBufferHeight;
                }
            }
            catch (InvalidOperationException error) { PresentFailed("InvalidOperationException", error); }
            catch (DeviceLostException error) { PresentFailed("DeviceLostException", error); }
            catch (DeviceNotResetException error) { PresentFailed("DeviceNotResetException", error); }
            catch (DriverInternalErrorException error) { PresentFailed("DriverInternalErrorException", error); }
        }

        private static void PresentFailed(string type, Exception error)
        {
            Interlocked.Increment(ref sRenderPresentFailures);
            if (type == "InvalidOperationException") Interlocked.Increment(ref sRenderPresentInvalidOperationFailures);
            else if (type == "DeviceLostException") Interlocked.Increment(ref sRenderPresentDeviceLostFailures);
            else if (type == "DeviceNotResetException") Interlocked.Increment(ref sRenderPresentDeviceNotResetFailures);
            else if (type == "DriverInternalErrorException") Interlocked.Increment(ref sRenderPresentDriverInternalFailures);
            sRenderLastPresentFailure = type + ": " + error.Message;
            if (sLastErrorTick == 0 || unchecked(Environment.TickCount - sLastErrorTick) > 5000)
            {
                sLastErrorTick = Environment.TickCount;
                LogError(error);
            }
        }

        public static void RenderDeviceResetting()
        {
            sRenderDeviceResetCount++;
            sRenderLastResetTick = Environment.TickCount;
        }

        internal static bool SemanticRenderProbePending { get { return sRenderProbePending; } }

        internal static int RequestSemanticRenderProbe()
        {
            if (!sRenderProbePending)
            {
                sRenderProbeRequestedId++;
                sRenderProbePending = true;
            }
            return sRenderProbeRequestedId;
        }

        public static void ProbeRenderFrame(object source)
        {
            if (!sRenderProbePending) return;
            int probeId = sRenderProbeRequestedId;
            sRenderProbePending = false;
            sRenderProbeCompletedId = probeId;
            sRenderProbeOk = false;
            sRenderProbeError = null;
            sRenderProbeUtc = DateTime.UtcNow.ToString("o");
            sRenderProbePixelCount = 0;
            sRenderProbeNonblackCount = 0;
            sRenderProbeRegions = new System.Collections.ArrayList();
            ResolveTexture2D resolved = null;
            try
            {
                Game game = source as Game;
                GraphicsDevice graphics = game == null ? null : game.GraphicsDevice;
                if (graphics == null || graphics.IsDisposed)
                    throw new InvalidOperationException("GraphicsDevice is unavailable or disposed");
                if (graphics.GraphicsDeviceStatus != GraphicsDeviceStatus.Normal)
                    throw new InvalidOperationException("GraphicsDevice is " + graphics.GraphicsDeviceStatus);
                PresentationParameters parameters = graphics.PresentationParameters;
                int width = parameters.BackBufferWidth;
                int height = parameters.BackBufferHeight;
                if (width <= 0 || height <= 0)
                    throw new InvalidOperationException("Back buffer dimensions are unavailable");
                int centerWidth = Math.Min(320, width);
                int centerHeight = Math.Min(180, height);
                int edgeWidth = Math.Min(16, width);
                int edgeHeight = Math.Min(16, height);
                Microsoft.Xna.Framework.Rectangle[] rectangles = new Microsoft.Xna.Framework.Rectangle[5];
                rectangles[0] = new Microsoft.Xna.Framework.Rectangle((width - centerWidth) / 2,
                    (height - centerHeight) / 2, centerWidth, centerHeight);
                rectangles[1] = new Microsoft.Xna.Framework.Rectangle(0, 0, edgeWidth, edgeHeight);
                rectangles[2] = new Microsoft.Xna.Framework.Rectangle(width - edgeWidth, 0, edgeWidth, edgeHeight);
                rectangles[3] = new Microsoft.Xna.Framework.Rectangle(0, height - edgeHeight, edgeWidth, edgeHeight);
                rectangles[4] = new Microsoft.Xna.Framework.Rectangle(width - edgeWidth, height - edgeHeight,
                    edgeWidth, edgeHeight);
                string[] names = new string[] { "center", "top_left", "top_right", "bottom_left", "bottom_right" };
                resolved = new ResolveTexture2D(graphics, width, height, 1, parameters.BackBufferFormat);
                graphics.ResolveBackBuffer(resolved);
                if (graphics.GraphicsDeviceStatus != GraphicsDeviceStatus.Normal || graphics.IsDisposed)
                    throw new InvalidOperationException("GraphicsDevice changed during framebuffer resolve");
                for (int i = 0; i < rectangles.Length; ++i)
                {
                    System.Collections.Hashtable region = CaptureRenderProbeRegion(resolved, names[i], rectangles[i]);
                    sRenderProbeRegions.Add(region);
                    sRenderProbePixelCount += (int)region["pixel_count"];
                    sRenderProbeNonblackCount += (int)region["nonblack_count"];
                }
                sRenderProbeOk = true;
            }
            catch (Exception error)
            {
                sRenderProbeError = error.GetType().FullName + ": " + error.Message;
                LogError(error);
            }
            finally
            {
                if (resolved != null) resolved.Dispose();
            }
        }

        private static System.Collections.Hashtable CaptureRenderProbeRegion(Texture2D texture,
            string name, Microsoft.Xna.Framework.Rectangle rectangle)
        {
            if (rectangle.Width <= 0 || rectangle.Height <= 0)
                throw new InvalidOperationException("Invalid framebuffer probe rectangle");
            Color[] pixels = new Color[rectangle.Width * rectangle.Height];
            Microsoft.Xna.Framework.Rectangle? source = rectangle;
            texture.GetData<Color>(0, source, pixels, 0, pixels.Length);
            int nonblack = 0;
            int minLuma = 255;
            int maxLuma = 0;
            long lumaSum = 0;
            long redSum = 0;
            long greenSum = 0;
            long blueSum = 0;
            for (int i = 0; i < pixels.Length; ++i)
            {
                Color color = pixels[i];
                int red = color.R;
                int green = color.G;
                int blue = color.B;
                if (red > 2 || green > 2 || blue > 2) nonblack++;
                int luma = (77 * red + 150 * green + 29 * blue) >> 8;
                if (luma < minLuma) minLuma = luma;
                if (luma > maxLuma) maxLuma = luma;
                lumaSum += luma;
                redSum += red;
                greenSum += green;
                blueSum += blue;
            }
            System.Collections.Hashtable region = new System.Collections.Hashtable(StringComparer.Ordinal);
            region["name"] = name;
            region["x"] = rectangle.X;
            region["y"] = rectangle.Y;
            region["width"] = rectangle.Width;
            region["height"] = rectangle.Height;
            region["pixel_count"] = pixels.Length;
            region["nonblack_count"] = nonblack;
            region["nonblack_ratio"] = pixels.Length == 0 ? 0f : (float)nonblack / pixels.Length;
            region["min_luma"] = minLuma;
            region["max_luma"] = maxLuma;
            region["mean_luma"] = pixels.Length == 0 ? 0f : (float)lumaSum / pixels.Length;
            region["mean_r"] = pixels.Length == 0 ? 0f : (float)redSum / pixels.Length;
            region["mean_g"] = pixels.Length == 0 ? 0f : (float)greenSum / pixels.Length;
            region["mean_b"] = pixels.Length == 0 ? 0f : (float)blueSum / pixels.Length;
            region["luma_sum"] = lumaSum;
            return region;
        }

        private static int ElapsedMilliseconds(int tick)
        {
            return tick < 0 ? -1 : unchecked(Environment.TickCount - tick);
        }

        private static System.Collections.Hashtable NewRenderCounters(int invalidOperation,
            int deviceLost, int deviceNotReset, int driverInternal)
        {
            System.Collections.Hashtable value = new System.Collections.Hashtable(StringComparer.Ordinal);
            value["InvalidOperationException"] = invalidOperation;
            value["DeviceLostException"] = deviceLost;
            value["DeviceNotResetException"] = deviceNotReset;
            value["DriverInternalErrorException"] = driverInternal;
            return value;
        }

        internal static System.Collections.Hashtable SemanticRenderSnapshot()
        {
            System.Collections.Hashtable value = new System.Collections.Hashtable(StringComparer.Ordinal);
            value["draw_attempts"] = sRenderDrawAttempts;
            value["draw_resumptions"] = sRenderDrawResumptions;
            value["present_attempts"] = sRenderPresentAttempts;
            value["present_successes"] = sRenderPresentSuccesses;
            value["present_failures"] = sRenderPresentFailures;
            value["present_failures_by_type"] = NewRenderCounters(
                sRenderPresentInvalidOperationFailures, sRenderPresentDeviceLostFailures,
                sRenderPresentDeviceNotResetFailures, sRenderPresentDriverInternalFailures);
            value["last_present_failure"] = sRenderLastPresentFailure;
            value["logic_update_completions"] = sLogicUpdateCompletions;
            value["last_logic_update_age_ms"] = ElapsedMilliseconds(sRenderLastLogicTick);
            value["last_draw_resumed"] = sRenderDrawSerial > 0 &&
                sRenderDrawSerial == sRenderCompletedSerial;
            value["last_draw_age_ms"] = ElapsedMilliseconds(sRenderLastDrawTick);
            value["last_present_age_ms"] = ElapsedMilliseconds(sRenderLastPresentTick);
            value["last_present_device_status"] = sRenderLastPresentDeviceStatus;
            value["last_present_device_disposed"] = sRenderLastPresentDeviceDisposed;
            value["last_present_width"] = sRenderLastPresentWidth;
            value["last_present_height"] = sRenderLastPresentHeight;
            value["device_reset_count"] = sRenderDeviceResetCount;
            value["last_device_reset_age_ms"] = ElapsedMilliseconds(sRenderLastResetTick);
            value["render_active"] = RenderActive;
            value["draw_active"] = sDrawActive;
            value["completion_evidence"] = "GraphicsDevice.Present returned without an XNA 3.1 swallowed exception";
            System.Collections.Hashtable probe = new System.Collections.Hashtable(StringComparer.Ordinal);
            probe["phase"] = "before_present";
            probe["request_id"] = sRenderProbeRequestedId;
            probe["completed_id"] = sRenderProbeCompletedId;
            probe["pending"] = sRenderProbePending;
            probe["completed"] = sRenderProbeCompletedId > 0;
            probe["captured_utc"] = sRenderProbeUtc;
            probe["ok"] = sRenderProbeCompletedId == 0 ? (object)null : sRenderProbeOk;
            probe["error"] = sRenderProbeError;
            probe["pixel_count"] = sRenderProbePixelCount;
            probe["nonblack_count"] = sRenderProbeNonblackCount;
            probe["nonblack_ratio"] = sRenderProbeOk && sRenderProbePixelCount > 0 ?
                (object)((float)sRenderProbeNonblackCount / sRenderProbePixelCount) : null;
            probe["all_black"] = sRenderProbeOk && sRenderProbePixelCount > 0 ?
                (object)(sRenderProbeNonblackCount == 0) : null;
            probe["regions"] = sRenderProbeRegions;
            value["probe"] = probe;
            System.Collections.Hashtable device = new System.Collections.Hashtable(StringComparer.Ordinal);
            value["device"] = device;
            try
            {
                Game game = Game.Instance;
                device["game_available"] = game != null;
                device["active"] = game != null && game.IsActive;
                device["focused"] = game != null && game.Focused;
                GraphicsDevice graphics = game == null ? null : game.GraphicsDevice;
                device["available"] = graphics != null;
                if (graphics == null) return value;
                device["disposed"] = graphics.IsDisposed;
                device["status"] = graphics.GraphicsDeviceStatus.ToString();
                PresentationParameters parameters = graphics.PresentationParameters;
                device["backbuffer_width"] = parameters.BackBufferWidth;
                device["backbuffer_height"] = parameters.BackBufferHeight;
                device["backbuffer_format"] = parameters.BackBufferFormat.ToString();
                device["multisample_type"] = parameters.MultiSampleType.ToString();
                device["multisample_quality"] = parameters.MultiSampleQuality;
                device["viewport_width"] = graphics.Viewport.Width;
                device["viewport_height"] = graphics.Viewport.Height;
            }
            catch (Exception error)
            {
                device["error"] = error.GetType().FullName + ": " + error.Message;
            }
            return value;
        }

        // Vanilla level geometry is authored for a fixed overhead viewpoint;
        // inside first-person rooms the reverse sides of many walls and floors
        // are discarded by Scene.Draw/DrawDepth's default face culling. This
        // bridge is called from those two drawing methods while the render
        // thread owns the GraphicsDevice. It preserves original culling for
        // non-FPS cameras and menus.
        public static void RestoreBackfaces(GraphicsDevice device)
        {
            if (device == null || !sEnabled || !sRemapped || !sRenderActive || sAvatar == null) return;
            if (sTwoSidedGeometry || (sMirrorDungeonWalls &&
                IsLectureHall(GameStateManager.Instance.CurrentState as PlayState)))
                device.RenderState.CullMode = CullMode.None;
        }

        private static PlayState WorldView(Scene scene)
        {
            if (!RenderActive || scene == null) return null;
            PlayState state = GameStateManager.Instance.CurrentState as PlayState;
            return state != null && !state.IsPaused && Object.ReferenceEquals(state.Scene, scene) &&
                state.Level != null && state.Level.CurrentScene != null &&
                Object.ReferenceEquals(state.Camera, scene.Camera) ? state : null;
        }

        // RestoreDepth projects the linear depth texture back into hardware Z.
        // At an FPS near plane some reconstructed depths beat the very surface
        // that wrote them, including distant terrain and foliage outdoors.
        // Let Scene.Draw rebuild Z from its opaque triangles in both cases.
        // Keep the linear depth texture for lighting, projections and particles.
        public static void BeginOpaque(GraphicsDevice device, Scene scene)
        {
            if (WorldView(scene) != null && device.DepthStencilBuffer != null)
                device.Clear(ClearOptions.DepthBuffer, default(Color), 1f, 0);
        }

        // During Time Warp, let the game's existing scene filter process the
        // hands. Use its actual per-frame saturation, including the fade out.
        public static bool DrawSlowViewmodel(Scene scene, DataChannel channel)
        {
            if (!HandsRenderAllowed || scene == null) return false;
            try
            {
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                if (state == null || state.IsPaused || !(state.TimeMultiplier < 1f) ||
                    !Object.ReferenceEquals(state.Scene, scene) ||
                    !Object.ReferenceEquals(state.Camera, scene.Camera) || state.Level == null)
                    return false;
                Magicka.Levels.GameScene level = state.Level.CurrentScene;
                if (level == null || !(RenderManager.Instance.Saturation < level.Saturation))
                    return false;
            }
            catch (Exception error) { LogError(error); return false; }
            DrawViewmodel(scene, channel);
            return true;
        }

        public static void DrawViewmodel(Scene scene, DataChannel channel)
        {
            FirstPersonMod.Research.Hands.NativeHandsCandidate.Draw(Game.Instance, scene, channel);
        }

        // Render-only fill for the unlit Niflheim field. Reuse the direction
        // of nh_s2, with no projected texture, specular or shadow pass.
        private sealed class Moonlight : PolygonHead.Lights.DirectionalLight
        {
            internal Moonlight(GraphicsDevice device)
                : base(device, new Vector3(-.6087598f, -.75568694f, -.24557865f), false)
            {
                AmbientColor = Vector3.Zero;
                DiffuseColor = new Vector3(.150f, .184f, .230f);
                SpecularAmount = 0f;
                // This light never enters Scene.UpdateLights or its queues.
                mIntensity = 1f;
            }
        }

        private static Moonlight sMoon;
        public static PolygonHead.Lights.Light NightLight(Scene scene, GraphicsDevice device)
        {
            PlayState state = sLocalLightPass ? WorldView(scene) : null;
            if (state == null || device == null ||
                !String.Equals(state.Level.CurrentScene.Name, "nh_s1", StringComparison.OrdinalIgnoreCase) ||
                !SkyBackground.Niflheim(state.Level.CurrentScene, state.GameType))
            {
                sMoon = null;
                return null;
            }
            try
            {
                if (sMoon == null || sMoon.VertexBuffer == null || sMoon.VertexBuffer.IsDisposed ||
                    !Object.ReferenceEquals(sMoon.VertexBuffer.GraphicsDevice, device))
                    sMoon = new Moonlight(device);
                return sMoon;
            }
            catch (Exception error) { LogError(error); return null; }
        }

        // Fill only the deferred light texture, before the original lights
        // blend in. Leave sky, UI, fog, menus and overhead rendering alone.
        public static void ClearLightBuffer(GraphicsDevice device, ClearOptions options,
            Color color, float depth, int stencil, Scene scene)
        {
            sLocalLightPass = false;
            PlayState state = options == ClearOptions.Target ? WorldView(scene) : null;
            if (state != null)
            {
                Magicka.Levels.GameScene level = state.Level.CurrentScene;
                if (level.Indoors)
                {
                    sLocalLightPass = true;
                    if (sIndoorFill > 0)
                        color = new Color(new Vector4(.89f*sIndoorFill, .94f*sIndoorFill, sIndoorFill, 0));
                }
                else if (SkyBackground.Niflheim(level, state.GameType))
                {
                    // Niflheim is outdoors. Use the back of each light volume
                    // here too. Only the first field has no directional light
                    // at all between the four torches. Keep the warm pools of
                    // firelight and give unlit snow a low blue floor.
                    sLocalLightPass = true;
                    if (String.Equals(level.Name, "nh_s1", StringComparison.OrdinalIgnoreCase))
                        color = new Color(new Vector4(.085f, .112f, .175f, 0));
                    // The town already has lanterns. At the throne, the
                    // black robe needs separation from unlit floor tiles.
                    else if (String.Equals(level.Name, "nh_s2", StringComparison.OrdinalIgnoreCase))
                        color = new Color(new Vector4(.047f, .062f, .09f, 0));
                    else if (String.Equals(level.Name, "nh_s3bf", StringComparison.OrdinalIgnoreCase))
                        color = new Color(new Vector4(.11f, .136f, .18f, 0));
                }
            }
            device.Clear(options, color, depth, stencil);
        }

        // XNA light volumes must cover the screen even when the eye is inside
        // them. Only change the selected draw call, never the shadow caster pass.
        public static void DrawLocalLight(GraphicsDevice device, Microsoft.Xna.Framework.Graphics.PrimitiveType primitive,
            int baseVertex, int minVertexIndex, int numVertices, int startIndex,
            int primitiveCount, bool spot)
        {
            if (!RenderActive || !sLocalLightPass)
            {
                device.DrawIndexedPrimitives(primitive, baseVertex, minVertexIndex,
                    numVertices, startIndex, primitiveCount);
                return;
            }
            CullMode saved = device.RenderState.CullMode;
#if LIGHTING_LAB
            CullMode target = LightingLab.Volume(spot, saved);
#else
            CullMode target = CullMode.CullClockwiseFace;
#endif
            try
            {
                if (saved != target) device.RenderState.CullMode = target;
                device.DrawIndexedPrimitives(primitive, baseVertex, minVertexIndex,
                    numVertices, startIndex, primitiveCount);
            }
            finally
            {
                if (saved != target) device.RenderState.CullMode = saved;
            }
        }

        // Magicka's click-to-move picker assumes a camera looking down on
        // the player's Y plane. In FPS, a horizontal sightline never
        // intersects that plane and interactions can fail. Supply the actual
        // first-person camera ray to the original game hit-testing routines.
        // Tutorial/cutscene/menu/third-person paths keep the original picker.
        public static bool TryFirstPersonPick(object controller, out Vector3 planePosition,
            out Segment segment)
        {
            planePosition = Vector3.Zero;
            segment = default(Segment);
            try
            {
                if (!sEnabled || !sRemapped || sAvatar == null ||
                    !Object.ReferenceEquals(controller, sController) ||
                    !Game.Instance.Focused || IsGameplayInputBlocked(sAvatar))
                    return false;
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                if (state == null || state.IsPaused || state.IsInCutscene ||
                    state.Camera == null || sAvatar.Dead)
                    return false;
                Vector3 origin = sAvatar.Position;
                float head = sAvatar.Capsule.Length * 0.5f +
                    sAvatar.Capsule.Radius;
                origin.Y += MathHelper.Clamp(head + sEyeOffsetFromHead,
                    sAvatar.Capsule.Radius * 0.35f, 2.5f);
                float cp = (float)Math.Cos(sPitch);
                Vector3 direction = new Vector3((float)Math.Sin(sYaw) * cp,
                    (float)Math.Sin(sPitch), (float)Math.Cos(sYaw) * cp);
                if (direction.LengthSquared() < 0.99f)
                    return false;
                // Forward ray for all native FindCharacter, FindPickUp and
                // FindInteractable checks. The plane target remains finite
                // when looking parallel to the ground or above the horizon.
                segment = new Segment(origin, direction * 100f);
                // Native FindCharacter / FindPickUp first query an entity
                // list around oPlanePosition (6 units). At a horizontal
                // sightline keep that search sphere near the avatar.
                float t = 3.5f;
                if (direction.Y < -0.01f)
                {
                    float groundT = (sAvatar.Position.Y - origin.Y) / direction.Y;
                    if (groundT > 0.05f) t = Math.Min(groundT, 3.5f);
                }
                planePosition = origin + direction * t;
                if (t == 3.5f)
                    planePosition.Y = sAvatar.Position.Y;
                return true;
            }
            catch (Exception error)
            {
                LogError(error);
                return false;
            }
        }

        // Suppress only the local avatar's original third-person mesh while
        // the FPS camera is active. Other characters and their render data
        // continue down the original path.
        public static bool HideThirdPersonBody(object character)
        {
            return sEnabled && sRemapped && !sMineFallView && !sShoulderVisible &&
                (Game.Instance.Focused || sBackgroundView) &&
                Object.ReferenceEquals(character, sAvatar) && OwnsView(sAvatar) && !sAvatar.Dead;
        }

        // Pickable.Update runs on the logic thread. Do not base the choice
        // on a previous render frame's resource/animation flags. F9 hides
        // the foreground rig without letting the overhead staff reappear.
        public static bool HideEquippedWorldItem(object candidate)
        {
            Magicka.GameLogic.Entities.Items.Item item =
                candidate as Magicka.GameLogic.Entities.Items.Item;
            Avatar actor = sAvatar;
            if (item == null || actor == null || !sEnabled || !sRemapped || sShoulderVisible ||
                !sRenderActive || actor.Dead || !item.Attached || item.AnimationDetached ||
                !OwnsView(actor) || !Object.ReferenceEquals(item.Owner,actor))
                return false;
            return Object.ReferenceEquals(item, FirstPersonMod.Research.Hands.NativeGeometryProbe.EquippedItem(actor,0)) ||
                Object.ReferenceEquals(item, FirstPersonMod.Research.Hands.NativeGeometryProbe.EquippedItem(actor,1));
        }

        // Called only at visual submission sites. Collision, damage,
        // target selection and decals keep their native data.
        private static int sLastStaffLog;
        // Gameplay pitch affects only a local copy of each outgoing ray/velocity.
        // Never rotate the body, camera picker, native projectile source or reticle.
        internal static class AimMath
        {
            internal static float Weight(float pitch, bool missile)
            {
                if (!(pitch >= -1.33f && pitch <= 1.33f)) return 0f;
                // The normal walking view is already a few degrees below level.
                float start = pitch >= 0f ? .025f : missile ? .16f : .095f;
                float t = MathHelper.Clamp((Math.Abs(pitch) - start) /
                    (missile ? .16f : .10f), 0f, 1f);
                return t * t * (3f - 2f*t);
            }

            internal static float Slope(float pitch, float eyeMinusSource, float distance)
            {
                // Approximate eye-to-muzzle parallax. Never reverse the pitch sign.
                float k = (float)Math.Tan(pitch) +
                    MathHelper.Clamp(eyeMinusSource, -.85f, .85f) / distance;
                return pitch > 0f ? Math.Max(0f,k) : Math.Min(0f,k);
            }

            internal static bool Tilt(ref Vector3 v, float pitch, float eyeMinusSource,
                float distance, bool missile, float clearance, float splash)
            {
                float blend = Weight(pitch, missile);
                float horizontal2 = v.X*v.X + v.Z*v.Z;
                float speed2 = horizontal2 + v.Y*v.Y;
                if (blend <= 0f || !(horizontal2 > .000001f && speed2 < 1000000f))
                    return false;
                float horizontal = (float)Math.Sqrt(horizontal2);
                float native = v.Y/horizontal;
                float slope = MathHelper.Lerp(native, Slope(pitch,eyeMinusSource,distance), blend);
                if (missile && slope < 0f)
                {
                    // From flight y = h - d*k - g*d^2*(1+k^2)/(2*v^2) at the
                    // native launch speed. Preserve the stock shot if even a
                    // flat launch cannot clear the requested distance.
                    float d = Math.Max(3f,splash + 1f);
                    float drop = 9.82f*d*d/speed2; // local gravity is 19.64
                    float h = clearance - drop;
                    if (!(h > 0f)) return false;
                    float maxDown = 2f*h/(d + (float)Math.Sqrt(d*d + 4f*drop*h));
                    slope = Math.Max(-maxDown, slope);
                }
                if (!(slope > -8f && slope < 8f)) return false;
                float flat = (float)Math.Sqrt(speed2/(1f + slope*slope));
                v.X *= flat/horizontal;
                v.Y = flat*slope;
                v.Z *= flat/horizontal;
                return true;
            }

            internal static bool SprayHeight(Vector3 delta, Vector3 ray, float horizontal,
                float radius, float halfSegment, float range, float angle)
            {
                float ahead = (delta.X*ray.X + delta.Z*ray.Z)/horizontal;
                float axis = ahead*horizontal + delta.Y*ray.Y;
                float error = Math.Abs(delta.Y*horizontal - ahead*ray.Y);
                float size = radius + halfSegment*Math.Abs(ray.Y);
                return axis >= -size && axis <= range+size &&
                    error <= radius + halfSegment*horizontal +
                             Math.Max(0f,axis)*(float)Math.Tan(angle);
            }
        }

        private static bool sVerticalAim = true;

        private static bool AimAllowed(object source, Magicka.Network.NetworkState mode,
            bool force)
        {
            Avatar a = sAvatar;
            if (!sVerticalAim || mode != Magicka.Network.NetworkState.Offline ||
                a == null || !Object.ReferenceEquals(source,a) ||
                !RenderActive || !sDrawActive || !sRemapped || !sInputAllowedAtStart ||
                !sHaveYaw || !Game.Instance.Focused || a.Dead ||
                a.IsFocused || NativeOwnsLocomotion(a) ||
                (force && a.CastType != Magicka.GameLogic.Spells.CastType.Force))
                return false;
            PlayState state = GameStateManager.Instance.CurrentState as PlayState;
            if (state == null || state.IsPaused || !state.Initialized || state.IsInCutscene ||
                !Object.ReferenceEquals(state,a.PlayState)) return false;
            Player[] players = Game.Instance.Players;
            int local = 0;
            if (players == null) return false;
            for (int i=0; i<players.Length; ++i)
            {
                Player p = players[i];
                if (p == null || !p.Playing) continue;
                if (!Object.ReferenceEquals(p.Avatar,a)) return false;
                ++local;
            }
            return local == 1;
        }

        private static float AimEyeHeight(Avatar a, float sourceY)
        {
            float head = a.Capsule.Length*.5f + a.Capsule.Radius;
            return a.Position.Y + MathHelper.Clamp(head + sEyeOffsetFromHead,
                a.Capsule.Radius*.35f,2.5f) - sourceY;
        }

        public static Vector3 AimBeam(ISpellCaster caster, Magicka.Network.NetworkState mode)
        {
            Vector3 direction = caster.Direction;
            if (AimAllowed(caster,mode,true))
                AimMath.Tilt(ref direction,sPitch,AimEyeHeight(sAvatar,
                    caster.CastSource.Translation.Y),12f,false,0f,0f);
            return direction;
        }

        public static bool AimSpray(ISpellCaster caster, ref Vector3 direction,
            Magicka.Network.NetworkState mode)
        {
            if (!AimAllowed(caster,mode,true)) return false;
            return AimMath.Tilt(ref direction,sPitch,AimEyeHeight(sAvatar,
                caster.CastSource.Translation.Y),6f,false,0f,0f);
        }

        // Entity.ArcIntersect flattens Y without renormalizing XZ. Supply
        // a unit heading for its native arc, plus a vertical test for the
        // character capsule / boss zone. Keep scenery and shield semantics.
        public static bool AimSprayArc(IDamageable target, out Vector3 hit, Vector3 origin,
            Vector3 direction, float range, float angle, float height, bool tilted)
        {
            if (tilted)
            {
                float horizontal = (float)Math.Sqrt(direction.X*direction.X +
                                                     direction.Z*direction.Z);
                if (horizontal > .0001f)
                {
                    Magicka.GameLogic.Entities.Character character =
                        target as Magicka.GameLogic.Entities.Character;
                    if (character != null ||
                        target is Magicka.GameLogic.Entities.Bosses.BossDamageZone)
                    {
                        float half = character == null ? 0f : character.Capsule.Length*.5f;
                        if (!AimMath.SprayHeight(target.Position-origin,direction,horizontal,
                            target.Radius,half,range,angle))
                        {
                            hit = Vector3.Zero;
                            return false;
                        }
                    }
                    direction = new Vector3(direction.X/horizontal,0f,direction.Z/horizontal);
                }
            }
            return target.ArcIntersect(out hit,origin,direction,range,angle,height);
        }

        // Only Blizzard.RenderData.Draw uses this call. PolygonHead's post
        // quad is at z=w=1. The FPS opaque pass leaves empty sky at 1.
        public static void DrawBlizzardFog(GraphicsDevice device,
            Microsoft.Xna.Framework.Graphics.PrimitiveType primitive, int start, int count,
            PolygonHead.Effects.FogEffect fog)
        {
            PlayState state = RenderActive ? GameStateManager.Instance.CurrentState as PlayState : null;
            if (state == null || !state.Initialized || state.IsPaused || state.IsInCutscene ||
                device.DepthStencilBuffer == null || fog == null || !(fog.Alpha > 0f))
            {
                device.DrawPrimitives(primitive, start, count);
                return;
            }

            float alpha = fog.Alpha;
            bool enabled = device.RenderState.DepthBufferEnable;
            bool write = device.RenderState.DepthBufferWriteEnable;
            CompareFunction compare = device.RenderState.DepthBufferFunction;
            try
            {
                // All opaque world pixels retain the native 180..240 fog.
                device.RenderState.DepthBufferWriteEnable = false;
                device.RenderState.DepthBufferEnable = true;
                device.RenderState.DepthBufferFunction = CompareFunction.NotEqual;
                device.DrawPrimitives(primitive, start, count);

                // Reuse the two drifting snow samples and the unmodified
                // fade envelope. Reduce only their peak over the sky.
                try
                {
                    fog.Alpha = alpha * .42f;
                    fog.CommitChanges();
                    device.RenderState.DepthBufferWriteEnable = false;
                    device.RenderState.DepthBufferEnable = true;
                    device.RenderState.DepthBufferFunction = CompareFunction.Equal;
                    device.DrawPrimitives(primitive, start, count);
                }
                finally
                {
                    fog.Alpha = alpha;
                    fog.CommitChanges();
                }
            }
            finally
            {
                device.RenderState.DepthBufferFunction = compare;
                device.RenderState.DepthBufferEnable = enabled;
                device.RenderState.DepthBufferWriteEnable = write;
            }
        }

        // cast_magick_direct starts magick_generic_2 on the hips half a
        // second before the strike. Two late white emitters cross the eye.
        // Leave the runes, other animations, target hit and lights alone.
        private static string sThunderCast;
        private static bool sThunderLogged;
        private static bool sBlizzardLogged;
        private static ParticleEmitterCollection sBlizzardOriginal, sBlizzardLimited;
        private static ParticleEmitterCollection sThunderOriginal, sThunderLimited;

        private static bool LocalThunder(ISpellCaster caster, Magicka.Network.NetworkState mode)
        {
            if (sShoulderVisible || mode != Magicka.Network.NetworkState.Offline || !RenderActive ||
                !sDrawActive || !sRemapped || sSavedCamera == null || sAvatar == null ||
                !Object.ReferenceEquals(caster, sAvatar) || sAvatar.Dead) return false;
            PlayState state = GameStateManager.Instance.CurrentState as PlayState;
            if (state == null || !state.Initialized || state.IsPaused || state.IsInCutscene ||
                !Object.ReferenceEquals(state, sAvatar.PlayState)) return false;
            int local = 0;
            foreach (Player player in Game.Instance.Players)
            {
                if (player == null || !player.Playing) continue;
                if (!Object.ReferenceEquals(player.Avatar, sAvatar)) return false;
                ++local;
            }
            return local == 1;
        }

        private static ParticleEmitterCollection CastEmitters(ParticleEmitterCollection source,
            bool blizzard, ref ParticleEmitterCollection original, ref ParticleEmitterCollection limited)
        {
            if (source == null || source.Count != 14) return null;
            if (Object.ReferenceEquals(source, original)) return limited;
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            Type type = typeof(ContinuousEmitter);
            ParticleEmitterCollection result = new ParticleEmitterCollection();
            result.AddRange(source);
            for (int i = 12; i <= 13; ++i)
            {
                ContinuousEmitter emitter = source[i] as ContinuousEmitter;
                if (emitter == null || (bool)type.GetField("mAlphaBlended", hidden).GetValue(emitter) ||
                    (bool)type.GetField("mHSV", hidden).GetValue(emitter) ||
                    (byte)type.GetField("mParticle", hidden).GetValue(emitter) != i + 66) return null;
                object clone = typeof(object).GetMethod("MemberwiseClone", hidden).Invoke(emitter, null);
                foreach (string key in new string[] { "mColorAMin", "mColorAMax" })
                {
                    FieldInfo alpha = type.GetField(key, hidden);
                    KeyedValue[] keys = alpha.GetValue(emitter) as KeyedValue[];
                    if (keys == null || keys.Length != 1 || keys[0].Value != 1f) return null;
                    keys = (KeyedValue[])keys.Clone();
                    keys[0].Value = blizzard ? (i == 12 ? .06f : .03f) : (i == 12 ? .12f : .03f);
                    alpha.SetValue(clone, keys);
                }
                result[i] = (ContinuousEmitter)clone;
            }
            // Keep the limited emitters' own random offsets advancing across casts.
            original = source;
            return limited = result;
        }

        public static void ThunderCastVisual(ISpellCaster caster, int hash,
            Magicka.Graphics.VisualEffectReference id, Magicka.Network.NetworkState mode)
        {
            if (sAvatar == null || !Object.ReferenceEquals(caster, sAvatar)) return;
            try
            {
                // cast_magick_global puts magick_generic on the head at t=0.
                // Its last two emitters start at 1.8 s, after Blizzard.Execute.
                bool snow = hash == 896624534 &&
                    sAvatar.Magick is Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Blizzard;
                if (!snow && !(sAvatar.Magick is Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Thunderbolt)) return;
                if (!snow) sThunderCast = "context";
                if (id.ID < 0 || id.Hash == 0 || !LocalThunder(caster, mode)) return;
                if (!snow) sThunderCast = "template";
                Magicka.Graphics.EffectManager manager = Magicka.Graphics.EffectManager.Instance;
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                VisualEffect[] pool = (VisualEffect[])manager.GetType().GetField("mEffects", hidden).GetValue(manager);
                VisualEffect source;
                if (pool == null || id.ID >= pool.Length || !manager.IsActive(ref id) ||
                    !manager.TryGetEffect(hash, out source) || source.Duration != (snow ? 2f : .6f) ||
                    !Object.ReferenceEquals(source.Emitters, pool[id.ID].Emitters)) return;
                ParticleEmitterCollection emitters = snow
                    ? CastEmitters(source.Emitters, true, ref sBlizzardOriginal, ref sBlizzardLimited)
                    : CastEmitters(source.Emitters, false, ref sThunderOriginal, ref sThunderLimited);
                if (emitters == null) return;
                object copy = pool[id.ID];
                typeof(VisualEffect).GetField("mEmitters", hidden).SetValue(copy, emitters);
                if (!manager.IsActive(ref id)) return;
                pool[id.ID] = (VisualEffect)copy;
                if (!snow) sThunderCast = "78/79";
                else if (!sBlizzardLogged)
                {
                    sBlizzardLogged = true;
                    LogSpellProfileDiagnostic("Blizzard cast=78/79");
                }
            }
            catch (Exception error) { LogError(error); }
        }

        // The shared full-screen flash can be restarted by spells and by other scripts.
        // Clear ownership on every restart. Keep only a single isolated source.
        private static WeakReference sWeatherRoom, sDeathRingRoom;
        public static void WeatherSource(Magicka.Levels.Triggers.Actions.Flash action, bool idle)
        {
            sWeatherRoom = sDeathRingRoom = null;
            if (action == null || !idle) return;
            try
            {
                const int lightning = -1308833696; // Helper.GetHashCodeCustom("lightning")
                if (action.Duration != .25f || action.Trigger == null ||
                    action.Trigger.ID != lightning) return;
                Magicka.Levels.GameScene room = action.GameScene;
                if (room != null && room.Indoors &&
                    (String.Equals(room.Name, "sw_s6", StringComparison.OrdinalIgnoreCase) ||
                     String.Equals(room.Name, "sw_s7BF", StringComparison.OrdinalIgnoreCase)))
                    sWeatherRoom = new WeakReference(room);
            }
            catch (Exception error) { LogError(error); }
        }

        // Only Death.PreMultiDeathState.OnEnter calls this, after its stock 0.2 s pulse.
        public static void DeathRingSource(PlayState owner, bool idle)
        {
            if (!idle || owner == null) return;
            try
            {
                if (owner.GameType != GameType.Campaign || owner.Level == null ||
                    !Object.ReferenceEquals(owner, GameStateManager.Instance.CurrentState)) return;
                Magicka.Levels.GameScene room = owner.Level.CurrentScene;
                if (room != null && !room.Indoors &&
                    String.Equals(room.Name, "nh_s3BF", StringComparison.OrdinalIgnoreCase))
                    sDeathRingRoom = new WeakReference(room);
            }
            catch (Exception error) { LogError(error); }
        }

        // Scale the one additive sample for this data channel, never the timer.
        public static float WeatherBrightness(float stock)
        {
            WeakReference room = sDeathRingRoom ?? sWeatherRoom;
            if (room == null || !RenderActive || !sRemapped ||
                sSavedCamera == null || sAvatar == null || !(stock > 0f)) return stock;
            try
            {
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                if (state != null && state.Initialized && !state.IsPaused && !sAvatar.Dead &&
                    Object.ReferenceEquals(state, sAvatar.PlayState) &&
                    Object.ReferenceEquals(state.Camera, sSavedCamera) &&
                    state.Level != null && !state.Level.Busy && state.Level.CurrentScene != null &&
                    Object.ReferenceEquals(state.Level.CurrentScene, room.Target) &&
                    SpireView.Local())
                {
                    if (sDeathRingRoom == null) return stock * .10f;
                    if (!state.IsInCutscene) return stock / 3f;
                }
            }
            catch (Exception error) { LogError(error); }
            return stock;
        }

        // Full-screen Flash.Execute follows later. Keep its original timing.
        public static void ThunderPulse(Magicka.Graphics.Flash flash, bool idle,
            ISpellCaster caster, Magicka.Network.NetworkState mode)
        {
            bool scaled = false;
            try
            {
                if (!idle || flash == null || !LocalThunder(caster, mode)) return;
                FieldInfo divisor = typeof(Magicka.Graphics.Flash).GetField("mTTL",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (divisor != null && divisor.FieldType == typeof(float) &&
                    (float)divisor.GetValue(flash) == .125f)
                {
                    divisor.SetValue(flash, .375f); // 0.75 -> 0.25 peak, same 125 ms envelope
                    scaled = true;
                }
            }
            catch (Exception error) { LogError(error); }
            finally
            {
                if (!sThunderLogged)
                {
                    sThunderLogged = true;
                    LogSpellProfileDiagnostic("ThunderB owner=" + (caster == null ? "null" : caster.GetType().Name) +
                        " local=" + Object.ReferenceEquals(caster, sAvatar) + " mode=" + mode +
                        " render=" + RenderActive + " draw=" + sDrawActive + " remap=" + sRemapped +
                        " camera=" + (sSavedCamera != null) + " idle=" + idle +
                        " pulse=" + scaled + " cast=" + (sThunderCast ?? "none"));
                }
                sThunderCast = null;
            }
        }

        // A fully charged five-ice volley starts 15 identical additive trails
        // in 0.35 s. Limit their overlap, not the room lighting or bloom.
        public static void IceVolleyVisual(MissileEntity missile, int count,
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
                System.Collections.Generic.Dictionary<int, Magicka.Graphics.VisualEffectReference> ids =
                    refs.GetValue(missile) as System.Collections.Generic.Dictionary<int, Magicka.Graphics.VisualEffectReference>;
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

        public static void AimMissile(ISpellCaster caster, Magicka.GameLogic.Spells.CastType type,
            Vector3 source, ref Vector3 velocity, ref Magicka.GameLogic.Spells.Spell spell,
            float splash, Magicka.Network.NetworkState mode)
        {
            if (type != Magicka.GameLogic.Spells.CastType.Force ||
                !AimAllowed(caster,mode,true)) return;
            Avatar a = sAvatar;
            float radius = .075f + .075f*spell.EarthMagnitude;
            float clearance = source.Y - a.Position.Y + a.Capsule.Length*.5f +
                a.Capsule.Radius - radius - .15f;
            AimMath.Tilt(ref velocity,sPitch,AimEyeHeight(a,source.Y),12f,true,
                         clearance,splash);
        }

        public static void AimSpacePistol(Magicka.GameLogic.Entities.Items.Item item,
            Vector3 source, ref Vector3 direction, Magicka.Network.NetworkState mode)
        {
            if (item == null || !AimAllowed(item.Owner,mode,false) ||
                !String.Equals(item.Name,"weapon_space_wizard_gun",
                               StringComparison.OrdinalIgnoreCase)) return;
            // Item.Update later generates XZ from atan2 and adds its random
            // vertical spread to Y, then normalizes. At this point Y is slope.
            float blend = AimMath.Weight(sPitch,false);
            if (blend <= 0f) return;
            float k = AimMath.Slope(sPitch,AimEyeHeight(sAvatar,source.Y),12f);
            if (k > -8f && k < 8f) direction.Y = MathHelper.Lerp(direction.Y,k,blend);
        }

        private static bool TryStaffRay(object caster, out Vector3 origin, out Vector3 direction)
        {
            return TryStaffRay(caster,1.28f,out origin,out direction);
        }

        private static bool TryStaffRay(object caster, float depth, out Vector3 origin, out Vector3 direction)
        {
            origin = direction = Vector3.Zero;
            Avatar actor = sAvatar;
            if (sShoulderVisible || actor == null || !Object.ReferenceEquals(caster,actor) ||
                !sRemapped || !RenderActive || !HudEnabled || actor.Dead) return false;
            Vector2 ray = Vector2.Zero;
            bool anchored = sShowHands &&
                FirstPersonMod.Research.Hands.NativeHandsCandidate.TryTip(actor,out ray);
            if (!anchored) ray = new Vector2(-.32f,-.21f);
            float cp = (float)Math.Cos(sPitch);
            Vector3 look = new Vector3((float)Math.Sin(sYaw)*cp,
                (float)Math.Sin(sPitch), (float)Math.Cos(sYaw)*cp);
            Vector3 right = Vector3.Normalize(Vector3.Cross(look,Vector3.Up));
            Vector3 up = Vector3.Cross(right,look);
            Vector3 eye = actor.Position;
            eye.Y += MathHelper.Clamp(actor.Capsule.Length*.5f + actor.Capsule.Radius +
                sEyeOffsetFromHead,actor.Capsule.Radius*.35f,2.5f);
            float tan = (float)Math.Tan(sFov * .5f);
            // Screen-space coincidence at the crystal, then converge on
            // the reticle. Never move the actual collision source past a wall.
            origin = eye + (look + (right*ray.X + up*ray.Y)*tan) * depth;
            direction = Vector3.Normalize(eye + look*5.25f - origin);
            int now = Environment.TickCount;
            if (sInputDiagnostics && unchecked(now - sLastStaffLog) > 500)
            {
                sLastStaffLog = now;
                FirstPersonMod.Research.Hands.NativeGeometryProbe.Log(
                    "Staff tip=" + anchored + " ray=" + ray + " held=" + sHandsCasting);
            }
            return true;
        }

        public static void StartSprayVisual(object caster, ref Vector3 position, ref Vector3 forward)
        {
            Vector3 origin, direction;
            if (!TryStaffRay(caster,out origin,out direction)) return;
            position = origin;
            forward = direction;
        }

        public static void UpdateSprayVisual(object caster, ref Matrix transform)
        {
            Vector3 origin, direction;
            if (!TryStaffRay(caster,out origin,out direction)) return;
            Matrix aligned = Matrix.CreateWorld(origin,direction,Vector3.Up);
            aligned.Right *= transform.Right.Length();
            aligned.Up *= transform.Up.Length();
            aligned.Forward *= transform.Forward.Length();
            transform = aligned;
        }

        public static void BoltVisual(object caster, ref Vector3 start, ref Vector3 forward,
            Vector3 end, bool hit)
        {
            Avatar actor = sAvatar;
            if (actor == null || !Object.ReferenceEquals(caster,actor) ||
                actor.CastType != Magicka.GameLogic.Spells.CastType.Force ||
                Vector3.DistanceSquared(start,actor.CastSource.Translation) > .0001f) return;
            Vector3 origin, aim;
            if (!TryStaffRay(caster,out origin,out aim)) return;
            if (!hit) end = start + forward * 5.25f;
            Vector3 line = end - origin;
            // Avoid a zero-length strip for point-blank hits. Only a
            // visual copy of the first bolt is adjusted. The recursive
            // chain receives the original source, direction and target.
            if (line.LengthSquared() < 1.15f) return;
            start = origin;
            forward = Vector3.Normalize(line);
        }

        // Only the NPC primary arcane impact, never its source or light.
        public static void NearArcaneVisual(ISpellCaster caster, int hash,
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

        // The beam renderer receives a copy of the native segment, after
        // collision resolution. Keep its exact far endpoint, including when
        // a target, a mirror or a portal cuts it short.
        public static void BeamVisual(object caster, int parents, ref Vector3 start,
            ref Vector3 forward, ref float length)
        {
            if (parents != 0 || length < .01f || !Object.ReferenceEquals(caster,sAvatar))
                return;
            Vector3 origin, aim;
            // Beam particles are sized in world units. Move their apparent
            // source farther down the *same* crystal ray on a long shot so
            // that the halo does not engulf the crosshair. Stay on the near
            // side of the impact when the target is close.
            float depth = MathHelper.Clamp(length*.44f,1.28f,3.8f);
            if (!TryStaffRay(caster,depth,out origin,out aim)) return;
            Vector3 line = (start + forward*length) - origin;
            float distance = line.Length();
            if (distance < .02f) return;
            start = origin;
            forward = line / distance;
            length = distance;
        }

        private static float sSemanticForward;
        private static float sSemanticStrafe;
        private static bool sSemanticJump;
        private static bool sSemanticCanDrive;
        private static float sSemanticLookYaw;
        private static float sSemanticLookPitch;

        internal static bool SemanticEnabled { get { return sEnabled; } }
        internal static bool SemanticHandsEnabled { get { return sEnabled && sShowHands && !sShoulderVisible; } }
        internal static bool SemanticRemapped { get { return sRemapped; } }
        internal static float ViewFov { get { return sFov; } }

        internal static void SetSemanticEnabled(bool enabled)
        {
            SelectView(enabled ? ViewMode.FirstPerson : ViewMode.Classic);
            if (!enabled)
            {
                sDrawActive = false;
                sCaptureMouse = false;
                StopMovement(sAvatar);
                RestoreBindings();
            }
        }

        internal static void SetSemanticHands(bool enabled)
        {
            sShowHands = enabled;
        }

        internal static void ApplySemanticAxes(float forward, float strafe)
        {
            sSemanticForward = forward;
            sSemanticStrafe = strafe;
        }

        internal static void ApplySemanticLook(float yawDelta, float pitchDelta)
        {
            sSemanticLookYaw += yawDelta;
            sSemanticLookPitch += pitchDelta;
        }

        internal static void ApplySemanticJump()
        {
            sSemanticJump = true;
        }

        internal static bool SemanticGameplayAllowed(Avatar avatar)
        {
            return avatar != null && !avatar.Dead && !NativeOwnsLocomotion(avatar) &&
                !IsGameplayInputBlocked(avatar);
        }

        internal static bool SemanticCanDriveInput()
        {
            // Pump runs at the beginning of native controller Update; this
            // snapshot is refreshed below at the actual WASD/look integration.
            return sSemanticCanDrive;
        }

        internal static void StopSemanticMovement()
        {
            sSemanticForward = sSemanticStrafe = 0f;
            StopMovement(sAvatar);
        }

        internal static void CancelSemanticInput()
        {
            sSemanticForward = sSemanticStrafe = 0f;
            sSemanticJump = false;
            sSemanticLookYaw = sSemanticLookPitch = 0f;
            StopMovement(sAvatar);
        }

        internal static void UpdateSemanticMovement(float forward, float strafe, float deltaSeconds)
        {
            // The queued command remains visible to AfterInput, but must never
            // continue after its duration or a native scripted-movement tick.
            // Jump is deliberately consumed only by AfterInput's single native
            // FirstPersonJumpState update; updating it here would double-step
            // cooldowns and could apply an impulse twice.
            if (sSemanticCanDrive)
            {
                sSemanticForward = forward;
                sSemanticStrafe = strafe;
            }
            else
            {
                sSemanticForward = sSemanticStrafe = 0f;
                sSemanticJump = false;
            }
        }

        private static void RefreshSemanticInputGate(object controller, Avatar avatar, bool allowed)
        {
            sSemanticCanDrive = allowed && avatar != null && !avatar.Dead &&
                controller == sController && !NativeOwnsLocomotion(avatar) &&
                !IsGameplayInputBlocked(avatar);
        }

        private static void ApplySemanticLookToView()
        {
            if (sSemanticLookYaw != 0f || sSemanticLookPitch != 0f)
            {
                sYaw = MathHelper.WrapAngle(sYaw + MathHelper.ToRadians(sSemanticLookYaw));
                sPitch = MathHelper.Clamp(sPitch + MathHelper.ToRadians(sSemanticLookPitch), -1.32f, 1.32f);
                sSemanticLookYaw = sSemanticLookPitch = 0f;
            }
        }

        private static void LogError(Exception error)
        {
            try
            {
                SemanticBridge.RecordError("runtime", error);
                int tick = Environment.TickCount;
                if (unchecked(tick - sLastErrorTick) < 3000)
                    return;
                sLastErrorTick = tick;
                string location = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.log");
                File.AppendAllText(location, DateTime.Now.ToString("u") + " " +
                    error.ToString() + Environment.NewLine);
            }
            catch { }
        }

        // Expected fail-closed profile conflicts must remain visible even when
        // the general exception logger is rate-limited by another error.
        private static void LogSpellProfileDiagnostic(string message)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.log"), DateTime.Now.ToString("u") +
                    " SPELL_PROFILE " + message + Environment.NewLine);
            }
            catch { }
        }

        private static void LoadConfig()
        {
            if (sConfigLoaded) return;
            sConfigLoaded = true;
            try
            {
                string ini = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.ini");
                if (!File.Exists(ini)) return;
                foreach (string originalLine in File.ReadAllLines(ini))
                {
                    string line = originalLine.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                    int equal = line.IndexOf('=');
                    if (equal < 0) continue;
                    string key = line.Substring(0, equal).Trim().ToLowerInvariant();
                    string value = line.Substring(equal + 1).Trim();
                    float number;
                    if (key == "enabled") sEnabled = (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "vertical_aim") sVerticalAim =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "show_hands") sShowHands =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "damage_direction") sDamageDirection =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "combat_hud") sCombatHud =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "double_sided_geometry") sTwoSidedGeometry =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "reconstructed_ceilings") sReconstructedCeilings =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "mirror_dungeon_walls") sMirrorDungeonWalls =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "suppress_animation_push") sSuppressAnimationPush =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "skip_paradox_notice") sSkipLegalNotice =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "input_diagnostics") sInputDiagnostics =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "fps_v3_spell_chain") sChainEnabled =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "fps_v3_interact_f") V3HintKeys.InteractOnF =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "swap_cast_move_buttons") sSwapCastMoveButtons =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "v2_side_buttons") sV2SideButtons =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "spell_profile")
                    {
                        string normalized;
                        if (SpellProfileBindings.TryNormalizeProfile(value, out normalized))
                            sSpellProfile = normalized;
                        else
                        {
                            // Unknown values must never accidentally enable the
                            // side-button profile or steal X1/X2.
                            sSpellProfile = "default";
                            LogSpellProfileDiagnostic("Invalid spell_profile='" + value +
                                "'; expected default, fps, fps_dial, fps_v2, fps_v3 or fps_5button; using default.");
                        }
                    }
                    else if (float.TryParse(value, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out number))
                    {
                        if (key == "mouse_sensitivity" && number >= 0.0001f && number <= 0.02f)
                            sSensitivity = number;
                        if (key == "fov_degrees" && number >= 55f && number <= 110f)
                            sFov = MathHelper.ToRadians(number);
                        if (key == "eye_offset_from_head" && number >= -0.8f && number <= 0.3f)
                            sEyeOffsetFromHead = number;
                        if (key == "enclosure_emissive" && number >= 0f && number <= 1f)
                            sEnclosureEmissive = number;
                        if (key == "indoor_fill" && number >= 0f && number <= .4f)
                            sIndoorFill = number;
                        if (key == "jump_impulse" && number >= 3.0f && number <= 11f)
                            sJump.VerticalImpulse = number;
                    }
                }
                if (Environment.GetEnvironmentVariable("MAGICKA_SPELL_CHAIN") == "1")
                    sChainEnabled = true;
            }
            catch (Exception error) { LogError(error); }
        }

        private static bool TryGetPlayer(object controller, out Avatar avatar)
        {
            return TryGetPlayer(controller, false, out avatar);
        }

        private static bool TryGetPlayer(object controller, bool opening, out Avatar avatar)
        {
            avatar = null;
            if (controller == null) return false;
            PlayState playState = GameStateManager.Instance.CurrentState as PlayState;
            if (playState == null || playState.IsPaused || (playState.IsInCutscene && !opening) ||
                !playState.Initialized || playState.Level == null ||
                playState.Level.CurrentScene == null)
                return false;
            PropertyInfo playerProperty = controller.GetType().GetProperty("Player",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (playerProperty == null) return false;
            Player player = playerProperty.GetValue(controller, null) as Player;
            if (player == null || !player.Playing || player.IsNetworkGamer ||
                ViewController == null || !Object.ReferenceEquals(ViewController.GetValue(player,null),controller))
                return false;
            avatar = player.Avatar;
            return avatar != null && !avatar.Dead && Object.ReferenceEquals(avatar.Player,player) &&
                Object.ReferenceEquals(avatar.PlayState,playState);
        }

        // Existing game UI can stay open over an active PlayState. Do not
        // capture mouse movement or synthesize movement while chat/dialogs own
        // keyboard focus. Inspect the game's own input limit and chat flags.
        private static bool IsGameplayInputBlocked(Avatar avatar)
        {
            if (!Game.Instance.Focused) return true;
            try
            {
                Assembly gameAssembly = typeof(Game).Assembly;
                Type controlType = gameAssembly.GetType("Magicka.GameLogic.Controls.ControlManager");
                if (controlType != null)
                {
                    object manager = controlType.GetProperty("Instance").GetValue(null, null);
                    if (manager != null)
                    {
                        PropertyInfo limited = controlType.GetProperty("IsInputLimited");
                        if (limited != null && (bool)limited.GetValue(manager, null)) return true;
                        MethodInfo locked = controlType.GetMethod("IsPlayerInputLocked",
                            new Type[] { typeof(int) });
                        if (locked != null && (bool)locked.Invoke(manager,
                            new object[] { avatar.Player.ID })) return true;
                    }
                }
                Type chatType = gameAssembly.GetType(
                    "Magicka.GameLogic.GameStates.Menu.NetworkChat");
                if (chatType != null)
                {
                    object chat = chatType.GetProperty("Instance").GetValue(null, null);
                    if (chat != null && (bool)chatType.GetProperty("Active").GetValue(chat, null))
                        return true;
                }
                if (GetSingletonFlag(gameAssembly,
                    "Magicka.GameLogic.UI.DialogManager", "MessageBoxActive") ||
                    GetSingletonFlag(gameAssembly,
                    "Magicka.GameLogic.UI.DialogManager", "AwaitingInput") ||
                    GetSingletonFlag(gameAssembly,
                    "Magicka.Achievements.PdxWidget", "Visible") ||
                    GetSingletonFlag(gameAssembly,
                    "Magicka.Achievements.PdxLoginWindow", "Visible"))
                    return true;

                Type menuType = gameAssembly.GetType(
                    "Magicka.GameLogic.GameStates.InGameMenus.InGameMenu");
                if (menuType != null)
                {
                    PropertyInfo visible = menuType.GetProperty("Visible",
                        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    if (visible != null && (bool)visible.GetValue(null, null)) return true;
                }

                object persistent = GameStateManager.Instance.PersistentState;
                if (persistent != null)
                {
                    MethodInfo isolate = persistent.GetType().GetMethod("IsolateControls",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (isolate != null && (bool)isolate.Invoke(persistent, null))
                        return true;
                }
            }
            catch (Exception error) { LogError(error); return true; }
            return false;
        }

        private static bool GetSingletonFlag(Assembly gameAssembly, string name, string flag)
        {
            Type type = gameAssembly.GetType(name);
            if (type == null) return false;
            PropertyInfo instance = type.GetProperty("Instance",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (instance == null) return false;
            object singleton = instance.GetValue(null, null);
            if (singleton == null) return false;
            PropertyInfo property = type.GetProperty(flag,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return property != null && (bool)property.GetValue(singleton, null);
        }

        private static bool NativeOwnsLocomotion(Avatar avatar)
        {
            return avatar != null && LocomotionOwnership.NativeOwns(avatar.IsInAEvent,
                avatar.IsHypnotized, avatar.IsFeared, avatar.IsPanicing,
                avatar.IsStumbling, avatar.IsCharmed);
        }

        private static void StopMovement(Avatar avatar)
        {
            // Clear the prior command before any native setter sees the stop.
            sAuthorityMovement = Vector3.Zero;
            if (avatar == null) return;
            if (avatar.Player == null || avatar.Player.IsNetworkGamer ||
                !Object.ReferenceEquals(avatar.Player.Avatar,avatar))
            {
                sAuthorityBody = null;
                return;
            }
            // AvatarMove can outlive EndCutscene while input is still limited.
            // Its previous tick's command must reach physics before the next
            // Avatar.Update. Respect the same event guard as UpdateMouseDirection.
            if (avatar.IsInAEvent)
            {
                sAuthorityBody = null;
                return;
            }
            avatar.MouseMoveStop();
            avatar.UpdateMouseDirection(Vector2.Zero, false);
            PropertyInfo bodyProperty = typeof(Magicka.GameLogic.Entities.Character).GetProperty(
                "CharacterBody", BindingFlags.Instance | BindingFlags.NonPublic);
            if (bodyProperty == null) return;
            object body = bodyProperty.GetValue(avatar, null);
            if (body == null) return;
            PropertyInfo movementProperty = body.GetType().GetProperty("Movement",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (movementProperty != null && movementProperty.CanWrite)
                movementProperty.SetValue(body, Vector3.Zero, null);
        }

        // Original HUD caches its glyph Text objects during construction.
        // The native keyboard settings menu calls exactly this API after
        // updating bindings. Refresh only after a committed remap/restore.
        private static void RefreshNativeElementKeyLabels()
        {
            try
            {
                // HasInstance avoids constructing the graphics HUD from input.
                // A HUD constructed later reads the then-current bindings.
                if (Magicka.Misc.Singleton<Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager>.HasInstance)
                    Magicka.Misc.Singleton<Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager>
                        .Instance.UpdateControls();
            }
            catch (Exception error) { LogError(error); }
        }


        private static void RestoreBindings()
        {
            Interlocked.Exchange(ref sDamageCue,null);
            if (sAvatar != null && sHaveYaw && sEnabled)
            {
                PlayState ps = GameStateManager.Instance.CurrentState as PlayState;
                if (ps != null && ps.IsPaused)
                {
                    sPausedAvatar = new WeakReference(sAvatar);
                    sPausedYaw = sYaw;
                    sPausedPitch = sPitch;
                }
            }
            ResetButtons();
            if (sOriginalBindings != null)
            {
                try
                {
                    Array active = sBindingsField == null ? null : sBindingsField.GetValue(null) as Array;
                    SpellProfileBindings.Restore(active, sOriginalBindings);
                    RefreshNativeElementKeyLabels();
                    sOriginalBindings = null;
                    sAppliedBindings = null;
                    sRestorePending = false;
                }
                catch (Exception error)
                {
                    // Keep the snapshot and owner so a later input tick can
                    // retry. Never replace it with a second, already-remapped
                    // snapshot while any native value is still outstanding.
                    sRestorePending = true;
                    LogSpellProfileDiagnostic("Restore failed; 17-binding snapshot retained for retry: " +
                        error.Message);
                }
            }
            else
            {
                sAppliedBindings = null;
                sRestorePending = false;
            }
            sRemapped = false;
            sMineFallView = false;
            sBackgroundView = false;
            ResetViewArm();
            sAuthorityBody = null;
            if (!sRestorePending) sController = null;
            sAvatar = null;
            sSemanticCanDrive = false;
            sSemanticForward = sSemanticStrafe = 0f;
            sSemanticJump = false;
            sSemanticLookYaw = sSemanticLookPitch = 0f;
            sCaptureMouse = false;
            sRelativeMouse.Sample(0, 0, 0, 0, false);
            sHaveYaw = false;
            sPitch = 0f;
            sJump.Reset();
            sDrawActive = false;
            sHandsMovementAmount = 0f;
            sHandsCasting = false;
            sHandsAttacking = false;
        }

        private static void InitializeBindingReflection(object controller)
        {
            Type type = controller.GetType();
            sBindingType = type.Assembly.GetType("Magicka.KeyboardBindings", true);
            sSetKey = type.GetMethod("SetKey", BindingFlags.Instance | BindingFlags.Public);
            sBindingsField = type.GetField("mKeyboardBindings",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (sSetKey == null || sBindingsField == null || sBindingType == null || !sBindingType.IsEnum)
                throw new MissingMemberException("KeyboardMouseController bindings are unavailable");
            sIsValidMouseKey = null;
            sMouseButtonType = null;
            if (sSpellProfile == "fps_5button" || FpsLayout)
            {
                Type nativeType = sBindingsField.DeclaringType;
                sMouseButtonType = nativeType.GetNestedType("MouseButton",
                    BindingFlags.Public | BindingFlags.NonPublic);
                if (sMouseButtonType == null || !sMouseButtonType.IsEnum)
                    throw new MissingMemberException("KeyboardMouseController.MouseButton is unavailable");
                // Select the exact public static native overload. SetKey accepts
                // Keys only and must not be repurposed for MouseButton values.
                sIsValidMouseKey = nativeType.GetMethod("IsValidKey",
                    BindingFlags.Static | BindingFlags.Public, null,
                    new Type[] { sMouseButtonType, sBindingType }, null);
                if (sIsValidMouseKey == null || sIsValidMouseKey.ReturnType != typeof(bool))
                    throw new MissingMethodException("KeyboardMouseController.IsValidKey(MouseButton, KeyboardBindings)");
            }
        }

        private static bool IsBindingCaptureActive(object controller)
        {
            FieldInfo capture = controller.GetType().GetField("mCatchKeyActive",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return capture != null && (bool)capture.GetValue(null);
        }

        private static bool ReadNativeInverted(object controller)
        {
            Type type = controller.GetType();
            if (sInvertedField == null || !sInvertedField.DeclaringType.IsAssignableFrom(type))
            {
                sInvertedField = null;
                for (Type cursor = type; cursor != null; cursor = cursor.BaseType)
                {
                    sInvertedField = cursor.GetField("mInverted",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (sInvertedField != null) break;
                }
            }
            if (sInvertedField == null || sInvertedField.FieldType != typeof(bool))
                throw new MissingFieldException("Controller.mInverted");
            return (bool)sInvertedField.GetValue(controller);
        }

        private static void ApplyCurrentProfile(object controller, Array bindings)
        {
            SpellProfileBindings.Apply(controller, bindings, sSpellProfile,
                sSwapCastMoveButtons, sBindingType, sSetKey, sIsValidMouseKey, sMouseButtonType);
            sAppliedBindings = (Array)bindings.Clone();
        }

        private static void EnsureNativeBindingsCurrent(object controller)
        {
            // The native key-capture screen writes Binding[] and then copies it
            // to SaveManager itself. Suspend FPS before that screen sees input.
            if (IsBindingCaptureActive(controller))
            {
                RestoreBindings();
                return;
            }
            Array active = sBindingsField.GetValue(null) as Array;
            if (active == null || active.Length != SpellProfileBindings.NativeBindingCount)
                throw new InvalidOperationException("Unexpected binding layout");
            bool inverted = ReadNativeInverted(controller);
            if (inverted != sAppliedInverted)
            {
                // Invert(true) swaps element slots; Invert(false) copies the
                // saved user array back. Reapply from the original snapshot so
                // neither transition changes the selected FPS layout.
                SpellProfileBindings.Restore(active, sOriginalBindings);
                ApplyCurrentProfile(controller, active);
                sAppliedInverted = inverted;
                RefreshNativeElementKeyLabels();
                return;
            }
            if (!SpellProfileBindings.Equal(active, sAppliedBindings))
                throw new InvalidOperationException(
                    "Native Binding[] changed outside spell_profile; refusing to overwrite user input");
        }

        private static void RemapBindings(object controller)
        {
            if (sRestorePending || (!sRemapped && sOriginalBindings != null))
            {
                RestoreBindings();
                if (sRestorePending)
                    throw new InvalidOperationException("Native binding restore is still pending");
            }
            if (IsBindingCaptureActive(controller))
            {
                if (sRemapped) RestoreBindings();
                return;
            }
            if (sRemapped && Object.ReferenceEquals(sController, controller))
            {
                EnsureNativeBindingsCurrent(controller);
                return;
            }
            if (sRemapped) RestoreBindings();
            if (sRestorePending)
                throw new InvalidOperationException("Cannot change binding owner before restoring the old snapshot");

            InitializeBindingReflection(controller);
            Array bindings = sBindingsField.GetValue(null) as Array;
            if (bindings == null || bindings.Length != SpellProfileBindings.NativeBindingCount)
                throw new InvalidOperationException("Unexpected binding layout");
            sOriginalBindings = (Array)bindings.Clone();
            sAppliedBindings = null;
            sController = controller;
            try
            {
                sAppliedInverted = ReadNativeInverted(controller);
                // Snapshot all 17 native values before the first SetKey or
                // IsValidKey call. Apply is transactional and restores the same
                // snapshot if any reflective native call fails halfway.
                ApplyCurrentProfile(controller, bindings);
                sRemapped = true;
                RefreshNativeElementKeyLabels();
            }
            catch (Exception error)
            {
                RestoreBindings();
                LogSpellProfileDiagnostic("spell_profile=" + sSpellProfile + " failed closed: " +
                    error.Message + (sRestorePending ? "; restore pending" :
                    "; all 17 native Binding values restored/unchanged"));
                throw;
            }
        }

        private static void FailClosedInput(Exception error)
        {
            LogError(error);
            try
            {
                SemanticBridge.CancelInput();
                if (sAvatar != null) StopMovement(sAvatar);
            }
            catch (Exception movementError)
            {
                LogSpellProfileDiagnostic("Movement stop failed during binding rollback: " + movementError.Message);
            }
            RestoreBindings();
            LogSpellProfileDiagnostic("Input hook failed closed: " + error.Message +
                (sRestorePending ? "; restore pending" : "; all 17 native Binding values restored/unchanged"));
        }

        // Per-tick drift trace: records every controller tick in which the
        // local avatar moved although no WASD key is held, with the native
        // state that could explain it.
        private static Vector3 sTracePosition;
        private static bool sTraceHavePosition;
        private static int sTraceLines;
        private static readonly FieldInfo sMoveField = typeof(Avatar).GetField("mMove",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private static void TraceDrift(string phase, Avatar avatar, string reason)
        {
            if (!sInputDiagnostics || avatar == null || sTraceLines > 4000) return;
            try
            {
                Vector3 position = avatar.Position;
                Vector3 delta = sTraceHavePosition ? position - sTracePosition : Vector3.Zero;
                sTracePosition = position;
                sTraceHavePosition = true;
                KeyboardState keys = Game.Instance.KeyboardState;
                bool wasd = keys.IsKeyDown(Keys.W) || keys.IsKeyDown(Keys.A) ||
                    keys.IsKeyDown(Keys.S) || keys.IsKeyDown(Keys.D);
                float horizontal = delta.X * delta.X + delta.Z * delta.Z;
                if ((reason == null || reason == "blocked" || reason == "scripted") && (wasd || horizontal < 0.0004f)) return;
                object body = typeof(Magicka.GameLogic.Entities.Character).GetProperty("CharacterBody",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(avatar, null);
                Vector3 bodyMovement = Vector3.Zero, velocity = Vector3.Zero;
                object touching = "?";
                if (body != null)
                {
                    PropertyInfo m = body.GetType().GetProperty("Movement",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (m != null) bodyMovement = (Vector3)m.GetValue(body, null);
                    PropertyInfo v = body.GetType().GetProperty("Velocity",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (v != null) velocity = (Vector3)v.GetValue(body, null);
                    FieldInfo g = body.GetType().GetField("mIsTouchingGround",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (g != null) touching = g.GetValue(body);
                    // Every bool/Vector3/float state field of CharacterBody.
                    System.Text.StringBuilder fields = new System.Text.StringBuilder();
                    for (Type t = body.GetType(); t != null && t.Name != "Body"; t = t.BaseType)
                        foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic |
                            BindingFlags.Public | BindingFlags.DeclaredOnly))
                        {
                            object fv = f.GetValue(body);
                            if (fv is bool && (bool)fv) fields.Append(' ').Append(f.Name);
                            else if (fv is Vector3 && ((Vector3)fv).LengthSquared() > 1e-6f)
                                fields.Append(' ').Append(f.Name).Append('=').Append(((Vector3)fv).ToString());
                            else if (fv is float && f.Name.IndexOf("Speed") >= 0)
                                fields.Append(' ').Append(f.Name).Append('=').Append(fv);
                        }
                    touching = touching + " |" + fields;
                    // Current collision partners of the avatar's skin.
                    try
                    {
                        object skin = body.GetType().GetProperty("CollisionSkin",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(body, null);
                        System.Collections.IList collisions = skin.GetType().GetProperty("Collisions",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(skin, null)
                            as System.Collections.IList;
                        System.Text.StringBuilder partners = new System.Text.StringBuilder(" hits=");
                        if (collisions != null)
                            foreach (object info in collisions)
                            {
                                object skinInfo = info.GetType().GetField("SkinInfo").GetValue(info);
                                object s0 = skinInfo.GetType().GetField("Skin0").GetValue(skinInfo);
                                object s1 = skinInfo.GetType().GetField("Skin1").GetValue(skinInfo);
                                object other = Object.ReferenceEquals(s0, skin) ? s1 : s0;
                                if (other == null) { partners.Append("null;"); continue; }
                                object otherOwner = other.GetType().GetProperty("Owner").GetValue(other, null);
                                object tag = other.GetType().GetProperty("Tag").GetValue(other, null);
                                object ownerEntity = otherOwner == null ? null :
                                    (otherOwner.GetType().GetProperty("Owner") == null ? null :
                                    otherOwner.GetType().GetProperty("Owner").GetValue(otherOwner, null));
                                partners.Append(otherOwner == null ? "static" : otherOwner.GetType().Name)
                                    .Append('/').Append(tag == null ? "-" : tag.GetType().Name)
                                    .Append('/').Append(ownerEntity == null ? "-" : ownerEntity.GetType().Name).Append(';');
                            }
                        touching = touching + partners.ToString();
                    }
                    catch (Exception e) { touching = touching + " hits=err:" + e.GetType().Name; }
                }
                FieldInfo stateField = typeof(Magicka.GameLogic.Entities.Character).GetField("mCurrentState",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                object state = stateField == null ? null : stateField.GetValue(avatar);
                MouseState mouse = Game.Instance.MouseState;
                sTraceLines++;
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.drift.log"), String.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "{0:HH:mm:ss.fff} {1} {2} d={3:F3},{4:F3} wasd={5} mMove={6} bodyMove={7:F2},{8:F2} vel={9:F2},{10:F2},{11:F2} ground={12} state={13} L={14} R={15} focus={16} remapped={17} enabled={18}{19}",
                    DateTime.Now, phase, reason ?? "drift", delta.X, delta.Z, wasd,
                    sMoveField == null ? "?" : sMoveField.GetValue(avatar),
                    bodyMovement.X, bodyMovement.Z, velocity.X, velocity.Y, velocity.Z, touching,
                    state == null ? "null" : state.GetType().Name, mouse.LeftButton, mouse.RightButton,
                    Game.Instance.Focused, sRemapped, sEnabled, Environment.NewLine));
            }
            catch { }
        }

        private static string ReleaseReason(object controller)
        {
            if (controller == null) return "controller=null";
            PlayState playState = GameStateManager.Instance.CurrentState as PlayState;
            if (playState == null) return "not PlayState";
            if (playState.IsPaused) return "paused";
            if (playState.IsInCutscene) return "cutscene";
            if (!playState.Initialized) return "not initialized";
            return "player/avatar unavailable";
        }

        internal static bool ShouldPreserveCutsceneView(bool inCutscene, bool enabled,
            bool remapped, bool avatarAlive, bool controllerMatches)
        {
            return inCutscene && enabled && remapped && avatarAlive && controllerMatches;
        }

        // The controller can be suspended between key-down and key-up. Release
        // exactly our last WASD command before yielding to the cutscene. Native
        // AvatarMove, panic, knockback and follow-up orders remain untouched.
        private static void YieldToCutscene(Avatar avatar)
        {
            object body = sAuthorityBody;
            Vector3 previous = sAuthorityMovement;
            sAuthorityBody = null;
            sAuthorityMovement = Vector3.Zero;
            if (body == null || avatar == null || NativeOwnsLocomotion(avatar) ||
                previous.LengthSquared() < .0001f) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            PropertyInfo owner = typeof(Magicka.GameLogic.Entities.Character).GetProperty("CharacterBody", flags);
            if (owner == null || !Object.ReferenceEquals(owner.GetValue(avatar, null), body)) return;
            PropertyInfo command = body.GetType().GetProperty("Movement", flags);
            if (command == null || !command.CanRead || !command.CanWrite) return;
            Vector3 active = (Vector3)command.GetValue(body, null);
            if ((active - previous).LengthSquared() < .0001f)
                command.SetValue(body, Vector3.Zero, null);
        }

        // Read the original camera's interpolated point of interest, while
        // keeping the viewpoint at eye height. The broad follow-players view
        // has no authored subject and would turn toward our own feet.
        private static readonly PropertyInfo CameraBehaviour =
            typeof(Magicka.Graphics.MagickCamera).GetProperty("CurrentBehaviour",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        internal static float CutsceneTurn(float from, float to, float seconds)
        {
            float dt = MathHelper.Clamp(seconds, 0f, .075f);
            float distance = MathHelper.WrapAngle(to - from);
            float change = distance * (1f - (float)Math.Exp(-7f * dt));
            return MathHelper.WrapAngle(from + MathHelper.Clamp(change, -2.95f*dt, 2.95f*dt));
        }

        // A cutscene has its own text box. Normal mTextBoxes may all be
        // invisible, and the previous encounter can leave MoveToTarget set.
        private static class CutsceneDialog
        {
            private static readonly Type Manager = typeof(PlayState).Assembly.GetType(
                "Magicka.GameLogic.UI.DialogManager");
            private static FieldInfo Field(string name, BindingFlags kind)
            {
                return Manager == null ? null : Manager.GetField(name, kind | BindingFlags.NonPublic);
            }
            private static readonly FieldInfo Instance = Field("mSingelton", BindingFlags.Static);
            private static readonly FieldInfo Drawing = Field("mDrawCutsceneText", BindingFlags.Instance);
            private static readonly FieldInfo Text = Field("mCutsceneText", BindingFlags.Instance);
            private static readonly FieldInfo Active = Field("mActiveInteracts", BindingFlags.Instance);
            private static readonly FieldInfo Slot = Field("mCutsceneInteract", BindingFlags.Instance);

            internal static Magicka.Graphics.CutsceneText VisibleBox()
            {
                if (Instance == null || Drawing == null || Text == null || Active == null || Slot == null)
                    return null;
                object manager = Instance.GetValue(null); // never create a UI singleton
                if (manager == null || !(bool)Drawing.GetValue(manager)) return null;
                Array active = Active.GetValue(manager) as Array;
                int index = (int)Slot.GetValue(manager);
                if (active == null || index < 0 || index >= active.Length || active.GetValue(index) == null)
                    return null; // EndAll may leave the box fading out
                Magicka.Graphics.CutsceneText box = Text.GetValue(manager) as Magicka.Graphics.CutsceneText;
                return box != null && box.Visible ? box : null;
            }
        }

        internal static bool PreferSpeaker(string scene, string behaviour)
        {
            // Keep the castle's authored shots, e.g. the captain and troll.
            return behaviour == "FollowPlayers" || (behaviour == "MoveToTarget" &&
                !String.Equals(scene, "wc_s5", StringComparison.OrdinalIgnoreCase));
        }

        private static bool TrySpeakerFocus(PlayState state, out Vector3 focus)
        {
            focus = Vector3.Zero;
            Magicka.Graphics.CutsceneText box = CutsceneDialog.VisibleBox();
            Magicka.GameLogic.Entities.Character speaker = box == null ? null :
                box.Owner as Magicka.GameLogic.Entities.Character;
            if (speaker == null || speaker is Avatar || speaker.Dead ||
                !Object.ReferenceEquals(speaker.PlayState, state)) return false;
            focus = speaker.Position;
            focus.Y += MathHelper.Clamp(speaker.Capsule.Length * .5f +
                speaker.Capsule.Radius - .24f, .25f, 2.5f);
            return true;
        }

        // bf_s4BF: the two warlorddeathtalk lines use cameraMagnify without
        // a camera move. Khan can finish within arm's reach or across the hall.
        private static bool KhanFarewell(PlayState state, ref Vector3 eye, ref Vector3 shot)
        {
            Magicka.Levels.GameScene hall = state.Level.CurrentScene;
            Magicka.Levels.Triggers.Trigger talk, done, skip;
            if (!hall.Triggers.TryGetValue(851823126, out talk) || !talk.HasTriggered || // Kahn is dead but feels the need to talk
                !hall.Triggers.TryGetValue(-1340885846, out done) || done.HasTriggered || // Unlock achievement for Khan
                !hall.Triggers.TryGetValue(220428229, out skip) || skip.HasTriggered) return false; // skip_outro
            Magicka.GameLogic.Entities.Character khan =
                Magicka.GameLogic.Entities.Entity.GetByID(-749879664) as Magicka.GameLogic.Entities.Character; // #boss_n06
            if (khan == null || khan.Dead || !Object.ReferenceEquals(khan.PlayState, state)) return false;

            Vector3 face = khan.Direction;
            face.Y = 0f;
            if (!(face.LengthSquared() > .01f)) return false;
            face.Normalize();
            Vector3 focus = khan.Position + Vector3.Up * .32f;
            float distance = .82f + 1.90f / (float)Math.Tan(sFov * .5f);
            // Cut to a clear frontal view. Try either side in 22.5 degree
            // steps if a column or the throne blocks the lens or either edge.
            for (int i = 0; i < 16; ++i)
            {
                float angle = (i % 2 == 0 ? -i : i + 1) * (MathHelper.Pi / 16f);
                Vector3 side = Vector3.Cross(Vector3.Up, face);
                Vector3 axis = face * (float)Math.Cos(angle) + side * (float)Math.Sin(angle);
                Vector3 candidate = focus + axis * distance + Vector3.Up * .34f;
                // The eastern stone facing projects 0.8m inside its collider.
                if (candidate.X > 16.50f || candidate.X < -17.12f) continue;
                Vector3 margin = Vector3.Cross(Vector3.Up, axis) * .54f;
                Vector3 end = candidate + axis * .46f;
                if (KhanBlocked(hall, focus, end) ||
                    KhanBlocked(hall, focus + margin, end + margin) ||
                    KhanBlocked(hall, focus - margin, end - margin)) continue;
                eye = candidate;
                shot = Vector3.Normalize(focus - candidate);
                return true;
            }
            return false;
        }

        private static bool KhanBlocked(Magicka.Levels.GameScene hall, Vector3 start, Vector3 end)
        {
            Segment line = new Segment();
            line.Origin = start;
            line.Delta = end - start;
            float fraction;
            Vector3 point, normal;
            return hall.SegmentIntersect(out fraction, out point, out normal, line);
        }

        // sw_s7BF: boss_end pans to the original spawn point, but its
        // idle order leaves the defeated Vlad wherever the fight ended.
        // Both outro lines have no entity owner. Vlad has no unique ID.
        private static class VladFarewell
        {
            private static readonly Type Actor = typeof(PlayState).Assembly.GetType(
                "Magicka.GameLogic.Entities.Bosses.VladCharacter");
            // removePlayer1..4 send the wizards back to the entrance.
            private static readonly int[] Leave = { 1653713819, 1653713816, 1653713817, 1653713822 };

            private static readonly int[] Start = { -1584551588, -1584486052, -1584682660, -1584617124 };

            internal static bool TryFocus(PlayState state, Vector3 eye, out Vector3 focus, out bool portus)
            {
                focus = Vector3.Zero;
                portus = false;
                if (sAvatar == null || sAvatar.Player == null) return false;
                int player = sAvatar.Player.ID;
                Magicka.Levels.GameScene hall = state.Level.CurrentScene;
                Magicka.Levels.Triggers.Trigger end, gone;
                if (player < 0 || player >= Leave.Length ||
                    !hall.Triggers.TryGetValue(-1491781576, out end) || !end.HasTriggered ||
                    !hall.Triggers.TryGetValue(Leave[player], out gone)) return false;
                if (gone.HasTriggered)
                {
                    // Portus cuts from the fight to start0..3. Only cut the
                    // view once the local eye has reached its own arrival mark.
                    Matrix start, throne;
                    if (hall.LevelModel == null || !hall.TryGetLocator(Start[player], out start) ||
                        !hall.TryGetLocator(-917376056, out throne)) return false; // boss_spawn
                    Vector3 drift = eye - start.Translation;
                    if (!(drift.X*drift.X + drift.Z*drift.Z < .25f)) return false;
                    // boss_end cameraMove (-4,0,1), plus normal eye targeting.
                    focus = throne.Translation + new Vector3(-4f,1.15f,1f);
                    portus = true;
                    return true;
                }
                if (Actor == null || state.EntityManager == null) return false;
                Magicka.StaticList<Entity> actors = state.EntityManager.Entities;
                for (int i = 0; i < actors.Count; ++i)
                {
                    Entity actor = actors[i];
                    if (actor == null || actor.GetType() != Actor) continue;
                    NonPlayerCharacter vlad = (NonPlayerCharacter)actor;
                    if (vlad.Dead || !vlad.CannotDieWithoutExplicitKill ||
                        !Object.ReferenceEquals(vlad.PlayState, state)) continue;
                    focus = vlad.Position;
                    focus.Y += MathHelper.Clamp(vlad.Capsule.Length * .5f +
                        vlad.Capsule.Radius - .24f, .25f, 2.5f);
                    return true;
                }
                return false;
            }
        }

        // Death returns to the same seat for both speeches. The intro has
        // no cameraMove and the outro camera_death mark is in front of it.
        private static bool DeathThrone(Magicka.Levels.GameScene hall, out Vector3 focus)
        {
            focus = Vector3.Zero;
            Magicka.Levels.Triggers.Trigger enter, fight, outro, exit;
            Matrix seat;
            if (!hall.Triggers.TryGetValue(-1784794123, out enter) || // Move to the throne
                !hall.Triggers.TryGetValue(-2140621659, out fight) || // dialogDone
                !hall.Triggers.TryGetValue(1002983554, out outro) || // dialogoutro
                !hall.Triggers.TryGetValue(-613876209, out exit) || // ExitMove
                exit.HasTriggered || (!outro.HasTriggered && (!enter.HasTriggered || fight.HasTriggered)) ||
                !hall.TryGetLocator(-2028790502, out seat)) return false; // dialog_death
            focus = seat.Translation;
            focus.Y += .60f; // chest height, keeping the hood below the boss title
            return true;
        }

        // ApplyState restores players in the existing room, without a new
        // ChangeScene. Defer aiming until the first local FPS update.
        private static volatile WeakReference sRuinCheckpoint;
        public static void RuinCheckpoint(PlayState state)
        {
            Magicka.Levels.GameScene hall = !sEnabled || state == null || state.Level == null ||
                state.GameType != GameType.Campaign ? null : state.Level.CurrentScene;
            sRuinCheckpoint = hall != null && (String.Equals(hall.Name,"ru_s2",StringComparison.OrdinalIgnoreCase) ||
                String.Equals(hall.Name,"ru_s3",StringComparison.OrdinalIgnoreCase)) ? new WeakReference(hall) : null;
            LateArrival.MarkCheckpoint(hall);
        }

        private static class RuinGate
        {
            // The authored shot points at the threshold. During AvatarMove it
            // passes behind the eye, so continue down the same aisle instead.
            internal static void Passage(Magicka.Levels.GameScene hall, Vector3 eye, ref Vector3 focus)
            {
                Magicka.Levels.Triggers.Trigger opened;
                Matrix door, exit;
                if (!hall.Triggers.TryGetValue(-2074639088, out opened) || !opened.HasTriggered || // open_door
                    hall.LevelModel == null || !hall.TryGetLocator(1138417840, out door) || // camera_door
                    !hall.TryGetLocator(-1158854136, out exit)) return;
                Vector3 path = exit.Translation - door.Translation;
                path.Y = 0f;
                float length = path.Length();
                if (length > 4f && Vector3.Dot(eye - door.Translation, path) > -4f * length)
                    focus = eye + path - Vector3.Up * (.07f * length);
            }

            // Columns: startN, moveN, upperN, uppermoveN, backN, movebackN.
            private static readonly int[,] Marks = {
                { -1584551588, 1245816229, 2087971661, -704490953, -26046273, 1168049843 },
                { -1584486052, 1245816230, 2088037197, -704556489, -26046274, 1168049842 },
                { -1584682660, 1245816231, 2087840589, -704359881, -26046275, 1168049841 },
                { -1584617124, 1245816232, 2087906125, -704425417, -26046276, 1168049840 }
            };
            private static readonly Magicka.Levels.SpawnPoint Lower = new Magicka.Levels.SpawnPoint("ru_s2","start",true);
            private static readonly Magicka.Levels.SpawnPoint Upper = new Magicka.Levels.SpawnPoint("ru_s2","upper",true);
            private static readonly Magicka.Levels.SpawnPoint Bridge = new Magicka.Levels.SpawnPoint("ru_s3","start",true);
            private static readonly Magicka.Levels.SpawnPoint Back = new Magicka.Levels.SpawnPoint("ru_s3","back",true);
            private static readonly WeakReference seen = new WeakReference(null);
            private static Magicka.Levels.GameScene pendingScene;
            private static int pendingCol = -1, pendingAge;
            private static bool pendingOriginOk;

            private static void ClearPending()
            {
                pendingScene = null;
                pendingCol = -1;
                pendingAge = 0;
                pendingOriginOk = false;
            }

            // A frame can precede the first input tick. Consume the entry
            // once, before applying any mouse delta.
            internal static void Arrive(PlayState state, Avatar avatar, bool input)
            {
                if (state == null || state.GameType != GameType.Campaign || state.Level == null) return;
                Magicka.Levels.GameScene hall = state.Level.CurrentScene;
                if (hall == null || state.Level.Busy) return;
                Magicka.Levels.GameScene previous = seen.Target as Magicka.Levels.GameScene;
                WeakReference checkpoint = sRuinCheckpoint;
                bool restored = checkpoint != null && Object.ReferenceEquals(checkpoint.Target,hall);
                if (checkpoint != null && !restored) sRuinCheckpoint = null;
                bool changed = !Object.ReferenceEquals(hall,previous);
                if (changed)
                {
                    // Remember the room even while the party is still being
                    // placed; ChangeScene publishes the room before positions.
                    seen.Target = hall;
                    ClearPending();
                }
                bool bridge = String.Equals(hall.Name,"ru_s3",StringComparison.OrdinalIgnoreCase);
                bool ruin2 = String.Equals(hall.Name,"ru_s2",StringComparison.OrdinalIgnoreCase);
                if (!bridge && !ruin2)
                {
                    ClearPending();
                    if (restored) sRuinCheckpoint = null;
                    return;
                }
                if (restored)
                {
                    if (avatar == null || avatar.Player == null || hall.LevelModel == null) return;
                    // A checkpoint restore is one-shot. It restores moveN even
                    // if the last entry was upper or back. Never infer a
                    // restart from death alone: a fairy revival does not call
                    // PlayState.ApplyState.
                    sRuinCheckpoint = null;
                    ClearPending();
                }
                else if (changed)
                {
                    Magicka.Levels.SpawnPoint entry = state.Level.NextSceneSpawnPoint;
                    int col;
                    string origin;
                    if (bridge && entry.Equals(Back)) { col = 4; origin = "ru_s3s"; }
                    else if (ruin2 && entry.Equals(Upper)) { col = 2; origin = "ru_s3"; }
                    else if (entry.Equals(bridge ? Bridge : Lower)) { col = 0; origin = bridge ? "ru_s2" : "ru_s1"; }
                    else return;
                    pendingScene = hall;
                    pendingCol = col;
                    pendingAge = 0;
                    pendingOriginOk = previous != null && Object.ReferenceEquals(previous.Level,state.Level) &&
                        String.Equals(previous.Name,origin,StringComparison.OrdinalIgnoreCase);
                }
                if (!restored)
                {
                    if (pendingScene != hall || pendingCol < 0) return;
                    if (pendingAge++ > 64) { ClearPending(); return; }
                }
                if (avatar == null || avatar.Player == null || hall.LevelModel == null) return;
                int row = avatar.Player.ID, useCol = restored ? 0 : pendingCol;
                Matrix start, move;
                if (row < 0 || row >= 4 || !hall.TryGetLocator(Marks[row,useCol],out start) ||
                    !hall.TryGetLocator(Marks[row,useCol+1],out move))
                {
                    if (!restored) ClearPending();
                    return;
                }
                Vector3 path = move.Translation - start.Translation;
                Vector3 p = avatar.Position - (restored ? move.Translation : start.Translation);
                if (!(Math.Abs(p.Y) < 3f && p.X*p.X+p.Z*p.Z < (restored ? .25f : 81f) &&
                    path.X*path.X+path.Z*path.Z > 1f)) return;
                if (!restored && !avatar.IsInAEvent && !pendingOriginOk) { ClearPending(); return; }
                // A render tick or an AvatarMove can precede a controller reset.
                // Confirm a return on the first playable tick, before mouse input.
                if (!restored && useCol != 0 && (!input || avatar.IsInAEvent)) pendingAge = 0;
                else if (!restored) ClearPending();
                Matrix mage;
                if (bridge && useCol == 4 && hall.TryGetLocator(-2088821622,out mage)) // spawn_mage
                {
                    Vector3 aisle = mage.Translation - move.Translation;
                    if (aisle.X*aisle.X + aisle.Z*aisle.Z > 1f) path = aisle;
                }
                sYaw = (float)Math.Atan2(path.X,path.Z);
                sPitch = -.07f;
                sHaveYaw = true;
            }
        }

        // Chapters 11-12 continue the campaign with scripted walks and
        // checkpoints in scenes whose placement names are not part of the
        // RuinGate pair table. Snap only when the authored transition places
        // the local player; free look, cutscenes and manual turns are left
        // alone. The names below are the stock 1.10.4.2 locator hashes.
        private static class LateArrival
        {
            private const int PendingLimit = 300;
            private static readonly Magicka.Levels.SpawnPoint RuinSecret =
                new Magicka.Levels.SpawnPoint("ru_s3s","start",true);
            private static readonly Magicka.Levels.SpawnPoint RuinArmy =
                new Magicka.Levels.SpawnPoint("ru_s4","start",true);
            private static readonly Magicka.Levels.SpawnPoint RuinSmithBack =
                new Magicka.Levels.SpawnPoint("ru_s4","back",true);
            private static readonly Magicka.Levels.SpawnPoint RuinLava =
                new Magicka.Levels.SpawnPoint("ru_s5","start",true);
            // Action.Read lowercases XML strings before ChangeScene hashes the scene.
            private static readonly Magicka.Levels.SpawnPoint RuinDragon =
                new Magicka.Levels.SpawnPoint("ru_s6bf","start",true);
            private static readonly Magicka.Levels.SpawnPoint EndWorldStart =
                new Magicka.Levels.SpawnPoint("ew2_s2","start",true);
            private static readonly int[] Start = { -1584551588, -1584486052, -1584682660, -1584617124 };
            private static readonly int[] Move = { 1245816229, 1245816230, 1245816231, 1245816232 };
            private static readonly int[] Back = { -26046273, -26046274, -26046275, -26046276 };
            private static readonly int[] MoveBack = { 1168049843, 1168049842, 1168049841, 1168049840 };
            private static readonly int[] Checkpoint = { 1606428828, -732223332, 1224091804, -1114560356 };
            private static readonly int[] MoveAfterVlad = { 1246864852, 1246799316, 1246733780, 1246668244 };
            private const int SpawnFvladSecond = 614231053; // ru_s4 south-east room
            private const int LightSaber = -312035914; // ru_s5 first crossing target
            private const int FafnirSpawn = -1549268187;
            private const int GrimnirAim = 1265708006;
            private const int AssaturSpawn = 1225042353;
            private static readonly WeakReference seen = new WeakReference(null);
            private static volatile WeakReference checkpoint;
            private static Magicka.Levels.GameScene pendingScene;
            private static int pendingKind = -1;
            private static int pendingAge;

            private static bool NameIs(string value, string expected)
            {
                return String.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
            }

            private static void ClearPending()
            {
                pendingScene = null;
                pendingKind = -1;
                pendingAge = 0;
            }

            internal static void MarkCheckpoint(Magicka.Levels.GameScene hall)
            {
                ClearPending();
                checkpoint = hall != null &&
                    (NameIs(hall.Name,"ru_s4") || NameIs(hall.Name,"ru_s5") ||
                     NameIs(hall.Name,"ru_s6BF") || NameIs(hall.Name,"ew2_s1") ||
                     NameIs(hall.Name,"ew2_s2")) ? new WeakReference(hall) : null;
            }

            private static int Rule(PlayState state, Magicka.Levels.GameScene hall,
                Magicka.Levels.GameScene previous)
            {
                if (previous == null || !Object.ReferenceEquals(previous.Level,state.Level))
                    return -1;
                Magicka.Levels.SpawnPoint entry = state.Level.NextSceneSpawnPoint;
                string name = hall.Name, origin = previous.Name;
                if (NameIs(name,"ru_s3s") && entry.Equals(RuinSecret) &&
                    NameIs(origin,"ru_s3")) return 0;
                if (NameIs(name,"ru_s4") && entry.Equals(RuinArmy) &&
                    NameIs(origin,"ru_s2")) return 1;
                if (NameIs(name,"ru_s4") && entry.Equals(RuinSmithBack) &&
                    NameIs(origin,"ru_s4s")) return 2;
                if (NameIs(name,"ru_s5") && entry.Equals(RuinLava) &&
                    NameIs(origin,"ru_s4")) return 3;
                if (NameIs(name,"ru_s6BF") && entry.Equals(RuinDragon) &&
                    NameIs(origin,"ru_s5")) return 4;
                if (NameIs(name,"ew2_s2") && entry.Equals(EndWorldStart) &&
                    NameIs(origin,"ew2_s1")) return 5;
                return -1;
            }

            private static void Aim(Vector3 eye, Vector3 target, float pitch)
            {
                float dx = target.X - eye.X, dz = target.Z - eye.Z;
                if (!(dx*dx + dz*dz > .0001f)) return;
                sYaw = (float)Math.Atan2(dx, dz);
                sPitch = pitch;
                sHaveYaw = true;
            }

            private static bool Enter(Avatar avatar, Magicka.Levels.GameScene hall, int kind)
            {
                int row = avatar.Player.ID;
                if (row < 0 || row >= 4) return true;
                if (kind == 5)
                {
                    Matrix start, target;
                    if (!hall.TryGetLocator(Start[row],out start) ||
                        !hall.TryGetLocator(AssaturSpawn,out target)) return true;
                    Vector3 relStart = avatar.Position - start.Translation;
                    if (!(Math.Abs(relStart.Y) < 3f && relStart.X*relStart.X + relStart.Z*relStart.Z < 16f)) return false;
                    Aim(avatar.Position,target.Translation,.08f);
                    return true;
                }
                bool back = kind == 2;
                int[] from = back ? Back : Start;
                int[] to = back ? MoveBack : Move;
                Matrix a, b;
                if (!hall.TryGetLocator(from[row],out a) ||
                    !hall.TryGetLocator(to[row],out b)) return true;
                Vector3 path = b.Translation - a.Translation;
                float length2 = path.X*path.X + path.Z*path.Z;
                if (!(length2 > 1f)) return true;
                Vector3 rel = avatar.Position - a.Translation;
                if (Math.Abs(rel.Y) >= 3f) return false;
                float t = (rel.X*path.X + rel.Z*path.Z) / length2;
                if (t < -.5f || t > 1.5f) return false;
                float cx = rel.X - path.X*t, cz = rel.Z - path.Z*t;
                if (cx*cx + cz*cz > 6.25f) return false;
                sYaw = (float)Math.Atan2(path.X,path.Z);
                sPitch = -.07f;
                sHaveYaw = true;
                return true;
            }

            private static bool Restore(Avatar avatar, Magicka.Levels.GameScene hall)
            {
                int row = avatar.Player.ID;
                if (row < 0 || row >= 4) return true;
                string name = hall.Name;
                int spawnId, targetId;
                if (NameIs(name,"ru_s4") || NameIs(name,"ru_s5")) spawnId = Checkpoint[row];
                else if (NameIs(name,"ru_s6BF")) spawnId = Move[row];
                else if (NameIs(name,"ew2_s1")) spawnId = MoveAfterVlad[row];
                else if (NameIs(name,"ew2_s2")) spawnId = Start[row];
                else return true;
                Matrix spawn;
                if (!hall.TryGetLocator(spawnId,out spawn)) return true;
                Vector3 rel = avatar.Position - spawn.Translation;
                if (!(Math.Abs(rel.Y) < 3f && rel.X*rel.X + rel.Z*rel.Z < 1f)) return false;
                if (NameIs(name,"ru_s4")) targetId = SpawnFvladSecond;
                else if (NameIs(name,"ru_s5")) targetId = LightSaber;
                else if (NameIs(name,"ru_s6BF")) targetId = FafnirSpawn;
                else if (NameIs(name,"ew2_s1")) targetId = GrimnirAim;
                else targetId = AssaturSpawn;
                Matrix target;
                if (!hall.TryGetLocator(targetId,out target)) return true;
                Aim(avatar.Position,target.Translation,NameIs(name,"ew2_s2") ? .08f : -.07f);
                return true;
            }

            // Called after RuinGate from both the input tick and CameraPose.
            // Recording the previous scene is harmless when no late-scene
            // transition starts; only a matching authored origin creates a
            // pending snap.
            internal static void Arrive(PlayState state, Avatar avatar, bool input)
            {
                if (state == null || state.Level == null) return;
                Magicka.Levels.GameScene hall = state.Level.CurrentScene;
                if (hall == null || state.Level.Busy) return;
                Magicka.Levels.GameScene previous = seen.Target as Magicka.Levels.GameScene;
                WeakReference reference = checkpoint;
                bool restored = reference != null && Object.ReferenceEquals(reference.Target,hall);
                if (!restored) checkpoint = null;
                bool changed = !Object.ReferenceEquals(hall,previous);
                if (changed)
                {
                    seen.Target = hall;
                    ClearPending();
                    if (!restored)
                    {
                        int kind = state.GameType == GameType.Campaign ? Rule(state,hall,previous) : -1;
                        if (kind >= 0)
                        {
                            pendingScene = hall;
                            pendingKind = kind;
                            pendingAge = 0;
                        }
                    }
                }
                if (state.IsInCutscene) return;
                if (restored)
                {
                    if (avatar == null || avatar.Player == null || hall.LevelModel == null) return;
                    if (Restore(avatar,hall))
                    {
                        checkpoint = null;
                        ClearPending();
                    }
                    else if (++pendingAge > PendingLimit)
                    {
                        checkpoint = null;
                        ClearPending();
                    }
                    return;
                }
                if (pendingScene != hall || pendingKind < 0) return;
                if (state.GameType != GameType.Campaign || ++pendingAge > PendingLimit)
                {
                    ClearPending();
                    return;
                }
                if (avatar == null || avatar.Player == null || hall.LevelModel == null) return;
                if (Enter(avatar,hall,pendingKind))
                {
                    if (pendingKind == 2 && (!input || avatar.IsInAEvent)) pendingAge = 0;
                    else ClearPending();
                }
            }
        }

        private static void FrameCutscene(PlayState state, Magicka.Graphics.MagickCamera camera,
            ref Vector3 eye, float delta, ref Vector3 shot)
        {
            if (camera == null || CameraBehaviour == null || state.Level == null ||
                state.Level.CurrentScene == null || IsLectureHall(state) ||
                String.Equals(state.Level.CurrentScene.Name, "wc_s2", StringComparison.OrdinalIgnoreCase))
                return;
            string behaviour = CameraBehaviour.GetValue(camera, null).ToString();
            // Some POIs and the Cult's spectator pans lock input without
            // entering PlayState.BeginCutscene. Preserve all free-look shots.
            bool pan = !state.IsInCutscene;
            if (pan)
            {
                string name = state.Level.CurrentScene.Name;
                bool cult = String.Equals(name, "mi_s5bf", StringComparison.OrdinalIgnoreCase);
                bool lockedMove = camera.LockInput && behaviour == "MoveToTarget" &&
                    (cult || String.Equals(name, "mi_s3", StringComparison.OrdinalIgnoreCase) ||
                     String.Equals(name, "wc2_s1", StringComparison.OrdinalIgnoreCase) ||
                     String.Equals(name, "ru_s3", StringComparison.OrdinalIgnoreCase));
                if (!lockedMove && !(cult && behaviour == "FollowEntity" && camera.TargetEntity != null))
                    return;
            }
            if (!pan && String.Equals(state.Level.CurrentScene.Name, "bf_s4bf", StringComparison.OrdinalIgnoreCase) &&
                KhanFarewell(state, ref eye, ref shot)) return;
            Vector3 focus = Vector3.Zero;
            bool portus = false;
            bool boss = !pan && state.GameType == GameType.Campaign &&
                ((String.Equals(state.Level.CurrentScene.Name, "sw_s7BF", StringComparison.OrdinalIgnoreCase) &&
                  VladFarewell.TryFocus(state, eye, out focus, out portus)) ||
                 (String.Equals(state.Level.CurrentScene.Name, "nh_s3BF", StringComparison.OrdinalIgnoreCase) &&
                  DeathThrone(state.Level.CurrentScene, out focus)));
            if (!boss && (pan || !PreferSpeaker(state.Level.CurrentScene.Name, behaviour) || !TrySpeakerFocus(state, out focus)))
            {
                if (behaviour != "MoveToTarget" && behaviour != "FollowEntity") return;
                focus = camera.GroundPosition;
                if (behaviour == "FollowEntity" && camera.TargetEntity != null)
                {
                    if (Object.ReferenceEquals(camera.TargetEntity, sAvatar)) return;
                    focus = camera.TargetEntity.Position;
                    focus.Y += .5f;
                }
                else focus.Y += 1.15f;
            }
            if (!pan && behaviour == "MoveToTarget" && state.GameType == GameType.Campaign &&
                String.Equals(state.Level.CurrentScene.Name,"ru_s1",StringComparison.OrdinalIgnoreCase))
                RuinGate.Passage(state.Level.CurrentScene,eye,ref focus);
            Vector3 offset = focus - eye;
            float flat = offset.X*offset.X + offset.Z*offset.Z;
            if (!(flat < 40000f && Math.Abs(offset.Y) < 70f)) return;
            // The alchemist's camera_hole lies almost directly overhead.
            bool hole = pan && String.Equals(state.Level.CurrentScene.Name, "wc2_s1",
                StringComparison.OrdinalIgnoreCase);
            if (!(flat > (boss ? .25f : 2.25f)) && !hole) return;
            float yaw = flat > .25f ? (float)Math.Atan2(offset.X, offset.Z) : sYaw;
            float pitch = boss || flat > 2.25f || Math.Abs(offset.Y) > 2f ?
                (float)Math.Atan2(offset.Y, Math.Sqrt(flat)) : 0f;
            float limit = hole ? 1.32f : .52f;
            pitch = MathHelper.Clamp(pitch, -limit, limit);
            sYaw = portus ? yaw : CutsceneTurn(sYaw, yaw, delta);
            sPitch = portus ? pitch : CutsceneTurn(sPitch, pitch, delta);
            sHaveYaw = true;

            // The local eye -> move_chieftain line crosses house02. Use the
            // authored (+4,+7) street mark at eye height for this shot only.
            // Keep the normal FPS angles above for the hand-off after the fade.
            Magicka.Levels.GameScene scene = state.Level.CurrentScene;
            if (behaviour != "MoveToTarget" ||
                !String.Equals(scene.Name, "hl_s5bf", StringComparison.OrdinalIgnoreCase)) return;
            Magicka.Levels.Triggers.Trigger intro, skip, start;
            if (!scene.Triggers.TryGetValue(-806579455, out intro) || !intro.HasTriggered || // village_intro4
                !scene.Triggers.TryGetValue(2130290690, out skip) || skip.HasTriggered || // skip_intro
                !scene.Triggers.TryGetValue(-1587697316, out start) || start.HasTriggered) return; // Start
            Magicka.GameLogic.Entities.Character chief =
                Magicka.GameLogic.Entities.Entity.GetByID(-436269163) as Magicka.GameLogic.Entities.Character; // #ent_beast_chieftain
            if (chief == null || chief.Dead || !Object.ReferenceEquals(chief.PlayState, state)) return;
            Vector3 street = new Vector3(22.599f, eye.Y + .35f, -99.815f);
            Vector3 ray = chief.Position + Vector3.Up * .4f - street;
            if (ray.X * ray.X + ray.Z * ray.Z < 4f) return;
            eye = street;
            shot = Vector3.Normalize(ray);
        }

        private static bool sLecture;
        // Lean just past the raised book while seated. This moves the
        // camera only, never the player, weapon sockets or collision body.
        private static readonly Vector3 LectureLean = new Vector3(-.39f, .16f, .07f);

        // The two scripted visits to the hall face opposite directions.
        // Use the original world-space conversation markers, never the
        // yaw carried over from the previous scene or the actor's movement.
        internal static bool HallLook(Magicka.Levels.SpawnPoint entry, Vector3 eye, out float yaw)
        {
            yaw = 0f;
            Vector2 speaker;
            if (entry.Equals(HallEntry.Back))
                speaker = new Vector2(3.768f,-.239f); // move_from
            else if (entry.Equals(HallEntry.Start))
                speaker = new Vector2(10.763f,5.200f); // spawn_from and move_propp
            else return false;
            float dx = speaker.X-eye.X, dz = speaker.Y-eye.Z;
            if (dx*dx+dz*dz < .25f) return false;
            yaw = (float)Math.Atan2(dx,dz);
            return true;
        }

        private static bool IsLectureHall(PlayState state)
        {
            return state != null && state.Level != null && state.Level.CurrentScene != null &&
                String.Equals(state.Level.CurrentScene.Name, "wc_s1", StringComparison.OrdinalIgnoreCase);
        }

        private static void PrepareOpeningView(object controller, PlayState state)
        {
            // A newly loaded chapter can go straight into a conversation,
            // without a single playable tick to initialize the camera. Bind
            // only the live local player. The regular cutscene branch below
            // still yields input and scripted movement to the game.
            if (!sEnabled || state == null || !state.IsInCutscene)
            {
                sLecture = false;
                return;
            }
            bool hall = IsLectureHall(state);
            if (!hall) sLecture = false;
            if (state.IsPaused || controller == null || !Game.Instance.Focused) return;
            if (!sRemapped)
            {
                Avatar local;
                if (!TryGetPlayer(controller, true, out local) ||
                    !Object.ReferenceEquals(local.PlayState, state)) return;
                if (hall)
                {
                    // The desk lean is only safe at the original seat.
                    Vector3 p = local.Position;
                    float dx = p.X + 10.998f, dz = p.Z - 35.830f;
                    if (dx*dx + dz*dz > 9f) return;
                }
                RemapBindings(controller);
                if (!sRemapped) return;
                sAvatar = local;
                sLecture = hall;
                if (!hall)
                {
                    Vector3 look = local.Direction;
                    if (look.X * look.X + look.Z * look.Z < .0001f)
                        look = Vector3.Forward;
                    sYaw = (float)Math.Atan2(look.X, look.Z);
                    sPitch = 0f;
                    sHaveYaw = true;
                }
            }
            if (sLecture && sAvatar != null && controller == sController)
            {
                // Point from the scripted seated position at spawn_teacher0.
                Vector3 eye = sAvatar.Position + LectureLean;
                sYaw = (float)Math.Atan2(-12.354f-eye.X, 27.402f-eye.Z);
                sPitch = -.073f;
                sHaveYaw = true;
            }
        }

        // End of World: only the exit fade and the two scripted walks in ew_s3.
        // Never feed an offset eye back to the avatar, collision or native camera focus.
        private static class SpireView
        {
            private static readonly Magicka.Levels.SpawnPoint Entry =
                new Magicka.Levels.SpawnPoint("ew_s3", "start", true);
            private static readonly WeakReference pending = new WeakReference(null);
            private static bool bay;
            private delegate Magicka.Network.NetworkState ReadMode();
            private static ReadMode mode;
            private static bool failed;

            internal static bool Local()
            {
                return Game.Instance.PlayerCount == 1 && Mode() == Magicka.Network.NetworkState.Offline;
            }

            internal static Magicka.Network.NetworkState Mode()
            {
                if (failed) return (Magicka.Network.NetworkState)(-1);
                if (mode == null)
                {
                    try
                    {
                        Type net = typeof(Avatar).Assembly.GetType("Magicka.Network.NetworkManager");
                        mode = (ReadMode)Delegate.CreateDelegate(typeof(ReadMode),
                            net.GetProperty("Instance").GetValue(null, null), net.GetProperty("State").GetGetMethod());
                    }
                    catch (Exception e) { failed = true; LogError(e); return (Magicka.Network.NetworkState)(-1); }
                }
                return mode();
            }

            private static bool Near(Vector3 p, bool afterVlad)
            {
                if (afterVlad) // wp_b0, including the skip_vlad landing
                    return Math.Abs(p.X + 42.827f) < 2f && Math.Abs(p.Z + 109.548f) < 2f &&
                        Math.Abs(p.Y - .5f) < 3f;
                return p.X > -80f && p.X < -71f && p.Z > -43f && p.Z < -33f &&
                    p.Y > -15f && p.Y < -8f; // start0 -> move0
            }

            private static float Heading(Vector3 p, bool afterVlad)
            {
                // Aim through the two narrow navmesh gates, not at a moving NPC.
                return afterVlad ? (float)Math.Atan2(-42.28f-p.X, -120.75f-p.Z) :
                    (float)Math.Atan2(-65.94f-p.X, -43.78f-p.Z);
            }

            internal static void Frame(PlayState state, ref Vector3 eye, ref Vector3 shot, float dt)
            {
                if (state.Level == null || state.Level.CurrentScene == null) return;
                string name = state.Level.CurrentScene.Name;
                if (String.Equals(name, "ew_s2", StringComparison.OrdinalIgnoreCase))
                {
                    if (state.IsInCutscene || eye.Z > -520f || eye.Z < -536f ||
                        eye.X < -102f || eye.X > -82f ||
                        !state.Level.NextSceneSpawnPoint.Equals(Entry) || !Local()) return;
                    // GoToScene has begun the one-second fade. Ride the last
                    // two stair edges (nav 290..293) even if the body falls.
                    float t = MathHelper.Clamp((-523.781f-eye.Z)/8.659f, 0f, 1f);
                    eye = new Vector3(-91.230f+3.523f*t, 34.718f+3.723f*t, -523.781f-8.659f*t);
                    shot = Vector3.Normalize(new Vector3(3.523f, 2.4f, -8.659f));
                    bay = false;
                    pending.Target = state.Level;
                    return;
                }
                if (!String.Equals(name, "ew_s3", StringComparison.OrdinalIgnoreCase) || !Local()) return;
                Vector3 p = sAvatar.Position;
                if (state.IsInCutscene)
                {
                    if (Near(p, true)) { bay = true; pending.Target = state.Level; }
                    return; // keep the speaker framed until the last subtitle
                }
                if (sAvatar.IsInAEvent && Near(p, false) && state.Level.NextSceneSpawnPoint.Equals(Entry))
                {
                    bay = false;
                    pending.Target = state.Level;
                }
                if (!Object.ReferenceEquals(pending.Target, state.Level) || !Near(p, bay)) return;
                float to = Heading(p,bay);
                // The normal dialogue leaves 0.5s before EnableInput, skip leaves 1s.
                if (!bay) { sYaw = to; sPitch = .1222f; }
                else for (int i = 0; i < 3; ++i)
                {
                    sYaw = CutsceneTurn(sYaw,to,dt);
                    sPitch = CutsceneTurn(sPitch,-.0524f,dt);
                }
                sHaveYaw = true;
            }

            internal static void Resume(PlayState state, Avatar player)
            {
                if (state == null || state.Level == null ||
                    !Object.ReferenceEquals(pending.Target,state.Level) || player.IsInAEvent ||
                    state.Level.CurrentScene == null ||
                    !String.Equals(state.Level.CurrentScene.Name,"ew_s3",StringComparison.OrdinalIgnoreCase)) return;
                pending.Target = null;
                Vector3 p = player.Position;
                if (!Near(p,bay) || !Local()) return;
                sYaw = Heading(p,bay);
                sPitch = bay ? -.0524f : .1222f;
                sHaveYaw = true;
            }
        }

        // Grimnir changes venues under a white fade, within the SAME scene.
        // Set the initial heading once, before the one-second minion delay.
        // No target lock, and no camera turn for scattered spawns.
        internal static bool DreamHeading(Vector3 eye, Vector3[] possible, float yaw,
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

        public static void BeforeInput(object source)
        {
            // KeyboardMouseController.Update(DataChannel,float) is the sole
            // game-thread pump. One fixed logic tick per native Update call.
            const float deltaSecondsForSemantic = 1f / 60f;
            try
            {
                LoadConfig();
                if (sTestBridge)
                {
                    SemanticBridge.Start();
                    SemanticBridge.Pump();
                }
                sInputAllowedAtStart = false;
                sReadyName = 0;
                sRecipeTurn = false;
                sButtonRoute = false;
                sBuilding = false;
                sDialTick = false;
                object controller = source;
                PlayState current = GameStateManager.Instance.CurrentState as PlayState;
                ArmorPause.Observe(controller,current,true);
                PrepareOpeningView(controller, current);
                // TryGetPlayer deliberately rejects cutscenes. Do not treat that
                // temporary rejection as loss of the player: RestoreBindings and
                // StopMovement would cancel scripted movement and FPS camera.
                if (ShouldPreserveCutsceneView(current != null && current.IsInCutscene,
                    sEnabled, sRemapped, OwnsView(sAvatar) && !sAvatar.Dead &&
                    Object.ReferenceEquals(current,sAvatar.PlayState),
                    controller == sController || controller == null))
                {
                    sBackgroundView = false;
                    ResetViewArm();
                    float heading;
                    if (!current.IsPaused && current.Level != null && current.Level.CurrentScene != null &&
                        String.Equals(current.Level.CurrentScene.Name,"wc_s2",StringComparison.OrdinalIgnoreCase) &&
                        HallLook(current.Level.NextSceneSpawnPoint,sAvatar.Position,out heading))
                    {
                        sYaw = heading;
                        sPitch = -.064f;
                        sHaveYaw = true;
                    }
                    ResetButtons();
                    YieldToCutscene(sAvatar);
                    sCaptureMouse = false;
                    sRelativeMouse.Sample(0, 0, 0, 0, false);
                    sHandsMovementAmount = 0f;
                    sHandsCasting = false;
                    sHandsAttacking = false;
                    sDrawActive = false;
                    RefreshSemanticInputGate(controller, sAvatar, false);
                    SemanticBridge.TickInput(deltaSecondsForSemantic);
                    return;
                }
                Avatar avatar;
                if (controller == null || !TryGetPlayer(controller, out avatar))
                {
                    RefreshSemanticInputGate(controller, sAvatar, false);
                    SemanticBridge.TickInput(deltaSecondsForSemantic);
                    if ((sRemapped || sOriginalBindings != null) &&
                        (controller == sController || controller == null))
                    {
                        if (sRemapped) TraceDrift("before", sAvatar, "release:" + ReleaseReason(controller));
                        sAuthorityBody = null;
                        StopMovement(sAvatar);
                        RestoreBindings();
                    }
                    return;
                }

                KeyboardState keys = Game.Instance.KeyboardState;
                bool allowed = !IsGameplayInputBlocked(avatar) && !IsBindingCaptureActive(controller);
                if (CameraRig.Change(keys,allowed && OwnsMouseWindow(),ref sTogglePressed))
                {
                    sCaptureMouse = false;
                    sRelativeMouse.Sample(0,0,0,0,false);
                    SelectView(CameraRig.Next(SelectedView));
                }
                bool handsToggle = keys.IsKeyDown(Keys.F9);
                if (allowed && handsToggle && !sHandsTogglePressed)
                    sShowHands = !sShowHands;
                sHandsTogglePressed = handsToggle;
                if (!sEnabled)
                {
                    sSemanticCanDrive = false;
                    sDrawActive = false;
                    if (sRemapped || sOriginalBindings != null)
                    {
                        sAuthorityBody = null;
                        StopMovement(sAvatar);
                        RestoreBindings();
                    }
                    SemanticBridge.TickInput(deltaSecondsForSemantic);
                    return;
                }

                RemapBindings(controller);
                if (!sRemapped)
                {
                    // Key capture is active: native settings own Binding[] and
                    // SaveManager until the screen closes.
                    sAuthorityBody = null;
                    StopMovement(avatar);
                    sCaptureMouse = false;
                    sRelativeMouse.Sample(0, 0, 0, 0, false);
                    sDrawActive = false;
                    RefreshSemanticInputGate(controller, avatar, false);
                    SemanticBridge.TickInput(deltaSecondsForSemantic);
                    return;
                }
                if (sAvatar != null && !Object.ReferenceEquals(sAvatar,avatar))
                {
                    // A respawn or a hand-off may replace the actor on the same
                    // controller without an intervening empty input tick.
                    sAuthorityBody = null;
                    sHaveYaw = false;
                    ResetViewArm();
                    ResetButtons();
                    sRelativeMouse.Sample(0,0,0,0,false);
                }
                sAvatar = avatar;
                // A background co-op window is a passive observer. Keep the
                // view and HUD alive, but let the blocked-input branch clear
                // movement, button edges, cursor capture and semantic commands.
                sBackgroundView = !Game.Instance.Focused && Cooperative(current);
                if (!allowed)
                {
                    if (sBackgroundView) InitializeViewHeading(avatar);
                    PrepareArm(avatar);
                    ResetButtons();
                    sHelpKey = keys.IsKeyDown(Keys.F1);
                    sAuthorityBody = null;
                    StopMovement(avatar);
                    sHandsMovementAmount = 0f;
                    sHandsCasting = false;
                    sHandsAttacking = false;
                    sCaptureMouse = false;
                    sRelativeMouse.Sample(0, 0, 0, 0, false);
                    sDrawActive = false;
                    RefreshSemanticInputGate(controller, avatar, false);
                    SemanticBridge.TickInput(deltaSecondsForSemantic);
                    return;
                }
                InitializeViewHeading(avatar);

                SpireView.Resume(current, avatar);
                RuinGate.Arrive(current,avatar,true);
                LateArrival.Arrive(current,avatar,true);
                sInputAllowedAtStart = true;
                sGripped = avatar.IsGripped || (FpsLayout && avatar.IsEntangled);
                sChantingMagick = avatar.ChantingMagick;
                sCaptureMouse = OwnsMouseWindow();
                int dx, dy;
                sRelativeMouse.ConsumeFrame(sCaptureMouse && OwnsMouseWindow(),Environment.TickCount,out dx,out dy);
                PollActions(keys, avatar, ref dx, ref dy);
                if (!OwnsMouseWindow()) dx = dy = 0;
                sYaw -= dx * sSensitivity;
                sYaw = MathHelper.WrapAngle(sYaw);
                sPitch = MathHelper.Clamp(sPitch - dy * sSensitivity, -1.32f, 1.32f);
                RefreshSemanticInputGate(controller, avatar, true);
                // Expire/apply semantic input only after the native ownership
                // gate is current for this tick, never from the previous tick's
                // AfterInput snapshot. Apply the resulting look before deriving
                // mDesiredInputDirection so movement and aiming agree immediately.
                SemanticBridge.TickInput(deltaSecondsForSemantic);
                ApplySemanticLookToView();
                PrepareArm(avatar);
                // Native spell states read this separately from locomotion.
                // The original UpdateMouseDirection mixed both responsibilities.
                if (sDesiredInputDirection == null)
                    throw new MissingFieldException("Avatar.mDesiredInputDirection");
                if (!NativeOwnsLocomotion(avatar))
                    sDesiredInputDirection.SetValue(avatar, new Vector3(
                        (float)Math.Sin(sYaw), 0f, (float)Math.Cos(sYaw)));
                else sAuthorityBody = null;
            }
            catch (Exception error) { FailClosedInput(error); }
        }

        public static void AfterInput(object source, float deltaSeconds)
        {
            try
            {
                ArmorPause.Observe(source,GameStateManager.Instance.CurrentState as PlayState,false);
                sSemanticCanDrive = false;
                if (!sEnabled)
                {
                    if (sRemapped || sOriginalBindings != null) RestoreBindings();
                    return;
                }
                if (!sRemapped || sController != source) return;
                if (sAvatar == null || sOriginalBindings == null)
                {
                    RestoreBindings();
                    return;
                }
                PlayState cutsceneState = GameStateManager.Instance.CurrentState as PlayState;
                // Cutscenes drive the avatar natively; keep the FPS render
                // bridges alive but never fight scripted locomotion with stop.
                if (cutsceneState != null && cutsceneState.IsInCutscene)
                    return;
                RefreshSemanticInputGate(sController, sAvatar, false);
                Avatar avatar;
                if (!TryGetPlayer(sController, out avatar))
                {
                    sAuthorityBody = null;
                    StopMovement(sAvatar);
                    sCaptureMouse = false;
                    sRelativeMouse.Sample(0, 0, 0, 0, false);
                    sDrawActive = false;
                    RestoreBindings();
                    return;
                }
                // Scene walk-ins and other scripted AvatarMove events drive the
                // body through the native AI, exactly as in vanilla where player
                // input is ignored meanwhile. Never fight them with WASD/stop.
                if (NativeOwnsLocomotion(avatar))
                {
                    sAuthorityBody = null;
                    Recipe = null;
                    TraceDrift("after", avatar, "scripted");
                    return;
                }
                if (!sInputAllowedAtStart || IsGameplayInputBlocked(avatar))
                {
                    ResetButtons();
                    RefreshSemanticInputGate(sController, avatar, false);
                    sAuthorityBody = null;
                    TraceDrift("after", avatar, "blocked");
                    sJump.Update(avatar, Game.Instance.KeyboardState.IsKeyDown(Keys.Space),
                        sEnabled, false, deltaSeconds);
                    StopMovement(avatar);
                    sHandsMovementAmount = 0f;
                    sHandsCasting = false;
                    sHandsAttacking = false;
                    sDrawActive = false;
                    return;
                }
                KeyboardState keys = Game.Instance.KeyboardState;
                if (sButtonRoute)
                {
                    if (DialProfile) ConfirmFavorite(avatar,deltaSeconds);
                    else if (V2Profile) AfterV2Input(avatar,deltaSeconds);
                    else if (V3Profile) AfterV3Input(avatar,deltaSeconds);
                    // Native Move consumed Use when the reticle was on an active
                    // target. A miss can still use the nearby rack or lever.
                    bool useFallback = V3Profile ? sV3Buttons.UseFallback :
                        V2Profile ? sV2Buttons.UseFallback : sButtons.UseFallback;
                    if (useFallback && !avatar.Chanting && !avatar.IsFocused)
                        avatar.Action();
                    int cursor = sCursor == null ? 0 : Convert.ToInt32(sCursor.GetValue(Game.Instance));
                    bool usable = sCursorActive != null && (bool)sCursorActive.GetValue(Game.Instance);
                    sAimCursor = (cursor == 1 || cursor == 2 || cursor == 3 || cursor == 5) ?
                        (usable ? cursor : -cursor) : 0;
                }
                RefreshSemanticInputGate(sController, avatar, true);
                bool semanticJump = sSemanticJump;
                sSemanticJump = false;

                Vector3 forward = new Vector3((float)Math.Sin(sYaw), 0f,
                    (float)Math.Cos(sYaw));
                Vector3 right = new Vector3(-forward.Z, 0f, forward.X);
                float f = (keys.IsKeyDown(Keys.W) ? 1f : 0f) -
                    (keys.IsKeyDown(Keys.S) ? 1f : 0f) + sSemanticForward;
                float side = (keys.IsKeyDown(Keys.D) ? 1f : 0f) -
                    (keys.IsKeyDown(Keys.A) ? 1f : 0f) + sSemanticStrafe;
                Vector3 movement = forward * f + right * side;
                SwordDirection = side < -.5f ? -1 : side > .5f ? 1 :
                    f < -.5f ? -2 : f > .5f ? 2 : 0;
                if (movement.LengthSquared() > 0.0001f)
                {
                    movement.Normalize();
                    movement = ClampToNavMesh(avatar, movement);
                }
                // UpdateMouseDirection(forward) is unsafe as an aiming trick:
                // it also changes mDesiredInputDirection and may write to the
                // physics body's Movement. Aim with DesiredDirection alone.
                avatar.MouseMoveStop();
                sHandsMovementAmount = movement.LengthSquared();
                MouseState mouse = Game.Instance.MouseState;
                sHandsCasting = sButtonRoute ? (V3Profile ? sV3Buttons.Casting :
                    V2Profile ? sV2Buttons.Casting : sButtons.Casting) :
                    (sSwapCastMoveButtons ? mouse.LeftButton : mouse.RightButton)
                    == ButtonState.Pressed;
                sHandsAttacking = sButtonRoute ? (V3Profile ? sV3Buttons.Attacking :
                    V2Profile ? sV2Buttons.Attacking : sButtons.Attacking) :
                    keys.IsKeyDown(Keys.LeftShift) &&
                    (sSwapCastMoveButtons ? mouse.RightButton : mouse.LeftButton)
                    == ButtonState.Pressed;
                sDrawActive = true;
                try { ThawNotice = V3Profile ? null : WheelRecipe.Thaw(avatar); }
                catch (Exception) { ThawNotice = null; }
                if (sRecipeTurn || Recipe != null)
                {
                    try
                    {
                        WheelRecipe hint = WheelRecipe.Read(avatar, Recipe, sRecipeTurn, Environment.TickCount);
                        if (hint != null) hint.Ready = hint.MatchesPrompt(avatar);
                        Recipe = hint;
                    }
                    catch (Exception) { Recipe = null; }
                    sRecipeTurn = false;
                }

                // CharacterBody is internal in Magicka 1; use its original
                // movement/state transitions rather than altering physics positions.
                PropertyInfo bodyProperty = typeof(Magicka.GameLogic.Entities.Character).GetProperty("CharacterBody",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (bodyProperty != null)
                {
                    object body = bodyProperty.GetValue(avatar, null);
                    if (body != null)
                    {
                        PropertyInfo movementProperty = body.GetType().GetProperty("Movement",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (movementProperty != null && movementProperty.CanWrite)
                        {
                            SetAuthority(avatar, movement);
                            movementProperty.SetValue(body, movement, null);
                        }
                        // Movement setter writes DesiredDirection first. Restore
                        // the aim or the co-op walk heading after that setter.
                        PropertyInfo direction = body.GetType().GetProperty("DesiredDirection",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (direction != null && direction.CanWrite)
                            direction.SetValue(body, BodyFacing(avatar,movement,forward), null);
                    }
                }
                // Zero movement has already been submitted above. Calling
                // UpdateMouseDirection(Zero) here also undoes stationary aim.

                // Low-rate diagnostics distinguish stuck keyboard input,
                // continuing character movement and a drifting mouse.
                if (sInputDiagnostics &&
                    unchecked(Environment.TickCount - sLastInputDiagnosticTick) > 1500)
                {
                    sLastInputDiagnosticTick = Environment.TickCount;
                    try
                    {
                        Vector3 position = avatar.Position;
                        Microsoft.Xna.Framework.Rectangle bounds =
                            Game.Instance.Window.ClientBounds;
                        Point renderSize = RenderManager.Instance.ScreenSize;
                        // Render-thread snapshot only: polling Mouse here would
                        // race the frame capture/recenter on the logic thread.
                        MouseState diagMouse = Game.Instance.MouseState;
                        string line = String.Format(
                            System.Globalization.CultureInfo.InvariantCulture,
                            "FPS input W={0} A={1} S={2} D={3} movement={4:F3},{5:F3} " +
                            "avatar={6:F2},{7:F2},{8:F2} yaw={9:F3} pitch={10:F3} " +
                            "mouse={11},{12} mouseCenter={13},{14} client={15}x{16} " +
                            "render={17}x{18}{19}",
                            keys.IsKeyDown(Keys.W), keys.IsKeyDown(Keys.A),
                            keys.IsKeyDown(Keys.S), keys.IsKeyDown(Keys.D),
                            movement.X, movement.Z, position.X, position.Y,
                            position.Z, sYaw, sPitch,
                            diagMouse.X, diagMouse.Y,
                            sMouseCenterX, sMouseCenterY, bounds.Width, bounds.Height,
                            renderSize.X, renderSize.Y, Environment.NewLine);
                        File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                            "MagickaFirstPerson.log"), line);
                    }
                    catch { }
                }

                // Native ballistic Character.Jump() has no valid zero-distance
                // solution and a broken network parameter layout. The verified
                // FPS helper adds the native impulse without an NPC landing
                // animation state that can permanently lock player movement.
                sJump.Update(avatar, keys.IsKeyDown(Keys.Space) || semanticJump, true, true, deltaSeconds);
                TraceDrift("after", avatar, null);
                Game.Instance.IsMouseVisible = false;
            }
            catch (Exception error) { FailClosedInput(error); }
        }

        // Fairy.Play stores a value-copy of the effect in a pool. Its emitter
        // list and key arrays are shared by all copies, including the template.
        private sealed class FairyGlow : IParticleEmitter
        {
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            private delegate Magicka.Network.NetworkState ReadMode();
            private static FairyGlow current;
            private static int retry;
            private readonly WeakReference owner;
            private readonly ReadMode mode;
            private Magicka.Graphics.VisualEffectReference token;
            private readonly ContinuousEmitter normal, close;
            private readonly KeyedValue[][] source, scaled;

            private FairyGlow(Avatar player, ReadMode readMode, ContinuousEmitter wing)
            {
                owner = new WeakReference(player);
                mode = readMode;
                normal = wing;
                close = (ContinuousEmitter)typeof(object).GetMethod("MemberwiseClone", Hidden).Invoke(wing, null);
                string[] names = { "mSizeStartMin", "mSizeStartMax", "mSizeEndMin", "mSizeEndMax",
                    "mValueMin", "mValueMax", "mAlphaMin", "mAlphaMax" };
                source = new KeyedValue[names.Length][];
                scaled = new KeyedValue[names.Length][];
                for (int i = 0; i < names.Length; ++i)
                {
                    FieldInfo field = typeof(ContinuousEmitter).GetField(names[i], Hidden);
                    source[i] = (KeyedValue[])field.GetValue(wing);
                    scaled[i] = (KeyedValue[])source[i].Clone();
                    field.SetValue(close, scaled[i]);
                }
            }

            // Same update thread, immediately after the native effect update.
            internal static void Bind(Avatar player)
            {
                if (retry < 0) return;
                if (retry > 0) { --retry; return; }
                try
                {
                    Magicka.Graphics.EffectManager manager = Magicka.Graphics.EffectManager.Instance;
                    if (current != null && Object.ReferenceEquals(current.owner.Target, player) &&
                        manager.IsActive(ref current.token)) return;
                    retry = 30;
                    object fairy = typeof(Avatar).GetField("mFairy", Hidden).GetValue(player);
                    if (fairy == null || !Object.ReferenceEquals(
                        fairy.GetType().GetField("mOwner", Hidden).GetValue(fairy), player)) return;
                    Magicka.Graphics.VisualEffectReference id = (Magicka.Graphics.VisualEffectReference)
                        fairy.GetType().GetField("mEffectRef", Hidden).GetValue(fairy);
                    VisualEffect[] pool = (VisualEffect[])manager.GetType().GetField("mEffects", Hidden).GetValue(manager);
                    if (id.ID < 0 || id.ID >= pool.Length || id.Hash == 0 || !manager.IsActive(ref id)) return;

                    Assembly game = typeof(Avatar).Assembly;
                    Type network = game.GetType("Magicka.Network.NetworkManager");
                    ReadMode read = (ReadMode)Delegate.CreateDelegate(typeof(ReadMode),
                        network.GetProperty("Instance").GetValue(null, null), network.GetProperty("State").GetGetMethod());
                    if (read() != Magicka.Network.NetworkState.Offline) return;
                    int hash = (int)game.GetType("Magicka.Helper").GetMethod("GetHashCodeCustom")
                        .Invoke(null, new object[] { "special_fairy" });
                    VisualEffect template;
                    if (!manager.TryGetEffect(hash, out template) ||
                        template.Emitters == null || template.Emitters.Count != 4 ||
                        !Object.ReferenceEquals(template.Emitters, pool[id.ID].Emitters)) return;
                    ContinuousEmitter wing = template.Emitters[3] as ContinuousEmitter;
                    if (wing == null || (byte)typeof(ContinuousEmitter).GetField("mParticle", Hidden).GetValue(wing) != 202 ||
                        !(bool)typeof(ContinuousEmitter).GetField("mHSV", Hidden).GetValue(wing)) return;
                    FairyGlow instance = new FairyGlow(player, read, wing);
                    instance.token = id;
                    ParticleEmitterCollection local = new ParticleEmitterCollection();
                    local.AddRange(template.Emitters);
                    local[3] = instance;
                    object copy = pool[id.ID];
                    typeof(VisualEffect).GetField("mEmitters", Hidden).SetValue(copy, local);
                    if (!manager.IsActive(ref id)) return;
                    pool[id.ID] = (VisualEffect)copy;
                    current = instance;
                    retry = 0;
                }
                catch (Exception error) { retry = -1; LogError(error); }
            }

            public void Update(float dt, float prev, float now, float time, float last, ref Matrix pose, ref Matrix oldPose)
            {
                ContinuousEmitter emitter = normal;
                if (current == this && !sShoulderVisible && RenderActive && sRemapped && sSavedCamera != null &&
                    sAvatar != null && !sAvatar.Dead && Object.ReferenceEquals(owner.Target, sAvatar) &&
                    mode() == Magicka.Network.NetworkState.Offline)
                {
                    Vector3 delta = pose.Translation - sSavedCamera.Position;
                    if (delta.LengthSquared() < 1.65f * 1.65f)
                    {
                        if (Vector3.Dot(delta, sSavedCamera.Direction) <= 0f) return;
                        float t = MathHelper.Clamp((delta.Length() - .15f) / 1.5f, 0f, 1f);
                        float k = MathHelper.SmoothStep(.18f, 1f, t);
                        for (int i = 0; i < scaled.Length; ++i)
                            for (int j = 0; j < scaled[i].Length; ++j)
                                scaled[i][j].Value = source[i][j].Value * k;
                        emitter = close;
                    }
                }
                emitter.Update(dt, prev, now, time, last, ref pose, ref oldPose);
            }
        }

        // Item.Update attaches the return spark to the hidden overhead spear.
        // Its native axial spread is +/-1.4 m. A local emitter must not touch
        // either the missile or the globally shared particle-zero template.
        internal sealed class GungnirGlow : IParticleEmitter
        {
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            private delegate Magicka.Network.NetworkState ReadMode();
            private static GungnirGlow current;
            private static bool saberFailed;
            private const int BladeHash = -1466287289; // GetHashCodeCustom("lightsaber_blade")
            private readonly bool saber;
            private readonly Vector3 bladeBase, bladeTip;

            internal static bool IsSaber(GameItem item)
            {
                return item != null && String.Equals(item.Name, "weapon_light_saber", StringComparison.OrdinalIgnoreCase);
            }
            private static bool failed;
            private readonly WeakReference weapon;
            private readonly ReadMode mode;
            private Magicka.Graphics.VisualEffectReference token;
            private readonly ContinuousEmitter normal, close;

            private static readonly WeakReference gripItem = new WeakReference(null);
            private static int gripTick;
            private static Matrix gripPose;
            private static float gripProjection;

            internal static void Remember(GameItem item, Matrix grip, float projection)
            {
                lock (gripItem)
                {
                    if (!Object.ReferenceEquals(gripItem.Target, item)) gripItem.Target = item;
                    gripPose = grip;
                    gripProjection = projection;
                    gripTick = Environment.TickCount;
                }
            }

            // Convert the viewmodel socket and shaft into the world camera's
            // projection. Do not retain world coordinates across camera turns.
            private bool AtGrip(GameItem item, Camera camera, out Matrix aligned)
            {
                aligned = Matrix.Identity;
                Matrix grip;
                float scale;
                lock (gripItem)
                {
                    if (!Object.ReferenceEquals(gripItem.Target, item) ||
                        unchecked((uint)(Environment.TickCount - gripTick)) > 150u) return false;
                    grip = gripPose;
                    scale = gripProjection * (float)Math.Tan(camera.Fov * .5f);
                }
                Vector3 look = camera.Direction;
                Vector3 right = Vector3.Cross(look, Vector3.Up);
                if (!(scale > .1f && scale < 6f && right.LengthSquared() > .001f)) return false;
                right.Normalize();
                Vector3 up = Vector3.Cross(right, look);
                if (saber)
                {
                    // This grip is the complete hilt transform, including the
                    // item axis, magnification and the current stroke. Keep
                    // both projected endpoints and the native ignition curve.
                    Vector3 a = Vector3.Transform(bladeBase, grip);
                    Vector3 b = Vector3.Transform(bladeTip, grip);
                    if (!(a.Z < -.40f && b.Z < -.40f && a.Z > -12f && b.Z > -12f)) return false;
                    Vector3 d = b - a;
                    const float depth = .46f;
                    Vector3 start = camera.Position + ((right * a.X + up * a.Y) * scale - look * a.Z) * depth;
                    Vector3 axis = ((right * d.X + up * d.Y) * scale - look * d.Z) * depth;
                    if (!(axis.LengthSquared() > .001f)) return false;
                    Vector3 unit = Vector3.Normalize(axis);
                    aligned = Matrix.CreateWorld(start, unit, Math.Abs(Vector3.Dot(unit, up)) < .95f ? up : right);
                    // Lightsaber_blade uses -Z=.625 with an axial offset of
                    // +/-.625. The particle system transforms that entire span.
                    aligned.Forward = axis / 1.25f;
                    return true;
                }
                Vector3 p = grip.Translation + grip.Up * .18f;
                if (!(p.Z < -.28f && p.Z > -4f)) return false;
                Vector3 origin = camera.Position + ((right * p.X + up * p.Y) * (scale / -p.Z) + look) * .85f;
                Vector3 shaft = (right * grip.Up.X + up * grip.Up.Y) * scale - look * grip.Up.Z;
                if (!(shaft.LengthSquared() > .001f)) return false;
                shaft.Normalize();
                aligned = Matrix.CreateWorld(origin, shaft, Math.Abs(Vector3.Dot(shaft, up)) < .95f ? up : right);
                return true;
            }

            private GungnirGlow(GameItem item, ReadMode read, ContinuousEmitter emitter)
            {
                weapon = new WeakReference(item);
                mode = read;
                normal = emitter;
                close = (ContinuousEmitter)typeof(object).GetMethod("MemberwiseClone", Hidden).Invoke(emitter, null);
                saber = IsSaber(item);
                if (saber)
                {
                    bladeBase = (Vector3)typeof(GameItem).GetField("mEffect0Pos", Hidden).GetValue(item);
                    bladeTip = (Vector3)typeof(GameItem).GetField("mEffect1Pos", Hidden).GetValue(item);
                    Scale("mParticlesPerSecond", .16f);
                    Scale("mSizeStartMin", .24f); Scale("mSizeStartMax", .24f);
                    Scale("mSizeEndMin", .24f); Scale("mSizeEndMax", .24f);
                    Scale("mAlphaMin", .65f); Scale("mAlphaMax", .65f);
                    return;
                }
                Scale("mParticlesPerSecond", .048f); // 120/s, six live at 50 ms
                Scale("mPositionZOffset", .10f);
                Scale("mSizeStartMin", .22f); Scale("mSizeStartMax", .22f);
                Scale("mSizeEndMin", .22f); Scale("mSizeEndMax", .22f);
                Scale("mValueMin", .45f); Scale("mValueMax", .45f);
                Scale("mAlphaMin", .48f); Scale("mAlphaMax", .48f);
            }

            private void Scale(string name, float factor)
            {
                FieldInfo field = typeof(ContinuousEmitter).GetField(name, Hidden);
                KeyedValue[] keys = (KeyedValue[])((KeyedValue[])field.GetValue(normal)).Clone();
                for (int i = 0; i < keys.Length; ++i) keys[i].Value *= factor;
                field.SetValue(close, keys);
            }

            private static bool Equipped(GameItem item, Avatar player)
            {
                return item != null && item.Attached && Object.ReferenceEquals(item.Owner, player) &&
                    (IsSaber(item) || String.Equals(item.Name, "weapon_gungnr", StringComparison.OrdinalIgnoreCase)) &&
                    Object.ReferenceEquals(item, FirstPersonMod.Research.Hands.NativeGeometryProbe.EquippedItem(player, 0));
            }

            internal static void Bind(Avatar player)
            {
                bool blade = false;
                try
                {
                    GameItem item = FirstPersonMod.Research.Hands.NativeGeometryProbe.EquippedItem(player, 0);
                    blade = IsSaber(item);
                    // The spear is hidden during flight. The saber is visible
                    // and has an independent, persistent item effect.
                    if (item == null || item.Visible != blade || (blade ? saberFailed : failed) ||
                        !Equipped(item, player)) return;
                    Magicka.Graphics.EffectManager manager = Magicka.Graphics.EffectManager.Instance;
                    if (current != null && current.saber == blade && Object.ReferenceEquals(current.weapon.Target, item) &&
                        manager.IsActive(ref current.token)) return;
                    Magicka.Graphics.VisualEffectReference id;
                    if (blade)
                    {
                        // Item.Update pairs these arrays by index. Never touch
                        // the strike effect, enchantment particles or other items.
                        int[] names = (int[])typeof(GameItem).GetField("mEffects", Hidden).GetValue(item);
                        Magicka.Graphics.VisualEffectReference[] refs = (Magicka.Graphics.VisualEffectReference[])
                            typeof(GameItem).GetField("mVisualEffects", Hidden).GetValue(item);
                        int slot = names == null ? -1 : Array.IndexOf(names, BladeHash);
                        if (slot < 0 || refs == null || slot >= refs.Length) return;
                        id = refs[slot];
                    }
                    else id = (Magicka.Graphics.VisualEffectReference)
                        typeof(GameItem).GetField("mPassiveAbilityEffect", Hidden).GetValue(item);
                    VisualEffect[] pool = (VisualEffect[])manager.GetType().GetField("mEffects", Hidden).GetValue(manager);
                    if (id.ID < 0 || id.ID >= pool.Length || id.Hash == 0 || !manager.IsActive(ref id)) return;
                    Assembly game = typeof(Avatar).Assembly;
                    Type network = game.GetType("Magicka.Network.NetworkManager");
                    ReadMode read = (ReadMode)Delegate.CreateDelegate(typeof(ReadMode),
                        network.GetProperty("Instance").GetValue(null, null), network.GetProperty("State").GetGetMethod());
                    if (read() != Magicka.Network.NetworkState.Offline) return;
                    int hash = blade ? BladeHash :
                        (int)game.GetType("Magicka.Helper").GetMethod("GetHashCodeCustom")
                        .Invoke(null, new object[] { "gungner" });
                    VisualEffect template;
                    if (!manager.TryGetEffect(hash, out template) || template.Emitters == null ||
                        template.Emitters.Count != 1 || !Object.ReferenceEquals(template.Emitters, pool[id.ID].Emitters)) return;
                    ContinuousEmitter spark = template.Emitters[0] as ContinuousEmitter;
                    if (spark == null || (byte)typeof(ContinuousEmitter).GetField("mParticle", Hidden).GetValue(spark) != (blade ? 42 : 0) ||
                        (bool)typeof(ContinuousEmitter).GetField("mHSV", Hidden).GetValue(spark) == blade) return;
                    GungnirGlow instance = new GungnirGlow(item, read, spark);
                    instance.token = id;
                    ParticleEmitterCollection local = new ParticleEmitterCollection();
                    local.Add(instance);
                    object copy = pool[id.ID];
                    typeof(VisualEffect).GetField("mEmitters", Hidden).SetValue(copy, local);
                    if (!manager.IsActive(ref id)) return;
                    pool[id.ID] = (VisualEffect)copy;
                    current = instance;
                }
                catch (Exception error)
                {
                    if (blade) saberFailed = true; else failed = true;
                    LogError(error);
                }
            }

            public void Update(float dt, float prev, float now, float time, float last, ref Matrix pose, ref Matrix oldPose)
            {
                GameItem item = weapon.Target as GameItem;
                if (current == this && !sShoulderVisible && RenderActive && sRemapped && sSavedCamera != null &&
                    sAvatar != null && !sAvatar.Dead && saber == IsSaber(item) && Equipped(item, sAvatar) &&
                    mode() == Magicka.Network.NetworkState.Offline &&
                    Vector3.DistanceSquared(pose.Translation, sSavedCamera.Position) < 9f)
                {
                    Matrix aligned;
                    if (HandsRenderAllowed && AtGrip(item, sSavedCamera, out aligned))
                    {
                        Matrix previous = aligned;
                        close.Update(dt, prev, now, time, last, ref aligned, ref previous);
                    }
                    else if (!saber) close.Update(dt, prev, now, time, last, ref pose, ref oldPose);
                    return;
                }
                normal.Update(dt, prev, now, time, last, ref pose, ref oldPose);
            }
        }

        // A few native systems recover the game focus by subtracting
        // CAMERAOFFSET from Position. CameraPose overrides only the eye.
        public static Vector3 NativeFocusCamera(Magicka.Graphics.MagickCamera camera)
        {
            if (RenderActive && Object.ReferenceEquals(camera, sSavedCamera))
                return camera.GroundPosition + Magicka.Graphics.MagickCamera.CAMERAOFFSET;
            return camera.Position;
        }

        // mi_s4 has a high walkway above a pit and a SECOND bridge that
        // drops below the static level. Only leave the eye once the whole
        // capsule has passed the level and cannot land on a moving part.
        private static readonly string[] sMineExclusions =
            { "IsTouchingGround", "IsFlying", "IsInWater", "IsPushed" };
        private static bool BelowMineBridge(PlayState state, Avatar player, float head)
        {
            if (state.Level == null || state.IsInCutscene || !state.Initialized || !sCaptureMouse)
                return false;
            Magicka.Levels.GameScene scene = state.Level.CurrentScene;
            if (scene == null || !String.Equals(scene.Name,"mi_s4",StringComparison.OrdinalIgnoreCase) ||
                scene.LevelModel == null || scene.CollisionSkin == null ||
                scene.LevelModel.AnimatedLevelParts == null) return false;
            Vector3 p = player.Position;
            float top = p.Y + head;
            if (!(top < scene.CollisionSkin.WorldBoundingBox.Min.Y) || player.IsLevitating ||
                player.IsInAEvent || player.Body == null ||
                (!(player.CurrentState is Magicka.GameLogic.Entities.CharacterStates.IdleState) &&
                 !(player.CurrentState is Magicka.GameLogic.Entities.CharacterStates.MoveState))) return false;
            Vector3 v = player.Body.Velocity;
            if (!(v.Y < -20f) || !SpireView.Local()) return false;
            // CharacterBody is internal. These are native contact samples,
            // read only during a deep fall. Missing fields disable the option.
            object body = player.Body;
            Type type = body.GetType();
            PropertyInfo contact = type.GetProperty("LastPositionOnGround");
            if (contact == null) return false;
            Vector3 last = (Vector3)contact.GetValue(body,null);
            if (!(last.X > 4f && last.X < 18f && last.Z > -87f && last.Z < -61f &&
                  last.Y > 5f && last.Y < 10f && last.Y - p.Y > 20f)) return false;
            foreach (string flag in sMineExclusions)
            {
                PropertyInfo property = type.GetProperty(flag);
                if (property == null || (bool)property.GetValue(body,null)) return false;
            }
            foreach (Magicka.Levels.AnimatedLevelPart part in scene.LevelModel.AnimatedLevelParts.Values)
            {
                if (part == null || part.CollisionSkin == null) continue;
                BoundingBox box = part.CollisionSkin.WorldBoundingBox;
                if (top < box.Min.Y) continue;
                Vector3 end = p + v * ((top-box.Min.Y) / -v.Y);
                if (Math.Min(p.X,end.X) <= box.Max.X + 1f && Math.Max(p.X,end.X) >= box.Min.X - 1f &&
                    Math.Min(p.Z,end.Z) <= box.Max.Z + 1f && Math.Max(p.Z,end.Z) >= box.Min.Z - 1f)
                    return false;
            }
            return true;
        }

        public static void CameraPose(Camera camera, DataChannel channel, float deltaTime)
        {
            try
            {
                if (camera == null)
                    return;
                if (sSavedCamera != null && !Object.ReferenceEquals(camera, sSavedCamera))
                    sSavedCamera = null;
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                if (!sEnabled || !sRemapped || !OwnsView(sAvatar) || state == null ||
                    !Object.ReferenceEquals(sAvatar.PlayState,state) ||
                    state.Camera != camera || state.IsPaused ||
                    (!Game.Instance.Focused && !sBackgroundView) || sAvatar.Dead)
                {
                    if (Object.ReferenceEquals(camera, sSavedCamera))
                    {
                        // Give the overhead camera its screen-edge walls back.
                        Magicka.Graphics.MagickCamera restored = camera as Magicka.Graphics.MagickCamera;
                        if (restored != null) restored.CollisionEnabled = sOriginalCameraCollision;
                        camera.Direction = sOriginalCameraDirection;
                        camera.Up = sOriginalCameraUp;
                        camera.NearPlaneDistance = sOriginalNear;
                        camera.FarPlaneDistance = sOriginalFar;
                        sSavedCamera = null;
                    }
                    sMineFallView = false;
                    sBackgroundView = false;
                    sDrawActive = false;
                    sRenderActive = false;
                    return;
                }
                if (sSavedCamera == null)
                {
                    sSavedCamera = camera;
                    sOriginalCameraDirection = camera.Direction;
                    sOriginalCameraUp = camera.Up;
                    sOriginalNear = camera.NearPlaneDistance;
                    sOriginalFar = camera.FarPlaneDistance;
                    Magicka.Graphics.MagickCamera magick = camera as Magicka.Graphics.MagickCamera;
                    sOriginalCameraCollision = magick == null || magick.CollisionEnabled;
                }
                // The overhead camera keeps players on screen with four
                // collision planes around its view. At eye height those planes
                // sit inside the avatar's capsule and shove it endlessly in the
                // look direction (the "walks by itself / through walls" bug).
                Magicka.Graphics.MagickCamera fpsCamera = camera as Magicka.Graphics.MagickCamera;
                if (fpsCamera != null && fpsCamera.CollisionEnabled) fpsCamera.CollisionEnabled = false;
                Vector3 position = sAvatar.Position;
                // Character.Position is the capsule's centre. Use the
                // player's actual body dimensions so every robe has a camera
                // below its head top and clear of low indoor ceilings.
                float head = sAvatar.Capsule.Length * 0.5f +
                    sAvatar.Capsule.Radius;
                sMineFallView = BelowMineBridge(state,sAvatar,head);
                if (sMineFallView)
                {
                    // MagickCamera.Update just assigned native position and FOV.
                    // Keep the edge planes disabled while the player is alive.
                    camera.Direction = sOriginalCameraDirection;
                    camera.Up = sOriginalCameraUp;
                    camera.NearPlaneDistance = sOriginalNear;
                    camera.FarPlaneDistance = sOriginalFar;
                    sDrawActive = sRenderActive = false;
                    return;
                }
                position.Y += MathHelper.Clamp(head + sEyeOffsetFromHead,
                    sAvatar.Capsule.Radius * 0.35f, 2.5f);
                if (sLecture && state.IsInCutscene && IsLectureHall(state)) position += LectureLean;
                Vector3 shot = Vector3.Zero;
                if (state.IsInCutscene || (!sCaptureMouse && fpsCamera != null &&
                    (fpsCamera.LockInput || fpsCamera.TargetEntity != null)))
                    FrameCutscene(state, fpsCamera, ref position, deltaTime, ref shot);
                SpireView.Frame(state, ref position, ref shot, deltaTime);
                RuinGate.Arrive(state,sAvatar,false);
                LateArrival.Arrive(state,sAvatar,false);
                float cp = (float)Math.Cos(sPitch);
                Vector3 look = new Vector3((float)Math.Sin(sYaw) * cp,
                    (float)Math.Sin(sPitch), (float)Math.Cos(sYaw) * cp);
                if (sShoulderVisible && shot == Vector3.Zero && !state.IsInCutscene)
                {
                    position += sArmOffset;
                    look = sGrabView ? CameraRig.GrabLook(sArmOffset) : CameraRig.Converge(look,sArmOffset);
                }
                camera.Position = position;
                camera.Direction = shot == Vector3.Zero ? look : shot;
                camera.Up = Vector3.Up;
                camera.Fov = sFov;
                camera.NearPlaneDistance = 0.15f;
                // PolygonHead's deferred lighting reconstructs positions with
                // inverse VP at z=1 and a fixed 1/500 factor. A longer frustum
                // moves the sampled surface away from its actual light.
#if LIGHTING_LAB
                LightingLab.Poll();
                sTwoSidedGeometry = LightingLab.TwoSided;
                camera.FarPlaneDistance = LightingLab.FarPlane;
#else
                camera.FarPlaneDistance = 500f;
#endif
                sRenderActive = true;
                FairyGlow.Bind(sAvatar);
                GungnirGlow.Bind(sAvatar);
                // Caller immediately executes PolygonHead.Camera.Update and
                // refreshes all three XNA camera state buffers and frusta.
            }
            catch (Exception error) { LogError(error); }
        }
    }
}
