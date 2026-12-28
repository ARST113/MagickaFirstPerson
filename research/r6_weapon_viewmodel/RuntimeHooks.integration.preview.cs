// Magicka 1.10.4.2, .NET Framework 2.0 / XNA 3.1.
// This file contains only original mod code. The user's own Magicka.exe is
// instrumented by the separate installer; no game code is redistributed.
using System;
using System.IO;
using System.Reflection;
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
using Game = Magicka.Game;

namespace MagickaFirstPerson
{
    public static class RuntimeHooks
    {
        private static bool sEnabled = true;
        private static bool sTogglePressed;
        private static bool sHandsTogglePressed;
        private static readonly SpaceJumpBridge sJump = new SpaceJumpBridge();
        private static bool sMouseCentered;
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
        private static bool sRemapped;
        // Tutorial prompts refer to vanilla RMB casting. Keep native mouse
        // bindings unless the user explicitly opts into the old FPS swap.
        private static bool sSwapCastMoveButtons;
        // Wait for a verified native arm model. The provisional flat black
        // sleeve/staff drawing is opt-in (F9) so it cannot obscure the game.
        private static bool sShowHands = false;
        private static bool sTwoSidedGeometry = true;
        private static bool sReconstructedCeilings;
        private static volatile bool sDrawActive;
        // Render bridges (sky, two-sided culling) must survive interaction,
        // dialogue and cutscenes even when locomotion input is suspended.
        private static volatile bool sRenderActive;
        private static volatile bool sHandsCasting;
        private static volatile bool sHandsAttacking;
        private static volatile float sHandsMovementAmount;
        private static Camera sSavedCamera;
        private static Vector3 sOriginalCameraDirection;
        private static Vector3 sOriginalCameraUp;
        private static float sOriginalNear;
        private static float sOriginalFar;
        private static bool sOriginalCameraCollision = true;
        private static int sLastErrorTick;
        private static bool sConfigLoaded;
        private static bool sInputDiagnostics = true;
        private static int sLastInputDiagnosticTick;

        private static float sEnclosureEmissive = 0.3f;
        private static bool sSkipLegalNotice = true;
        private static bool sSuppressAnimationPush;
        internal static float EnclosureEmissive { get { return sEnclosureEmissive; } }
        public static bool HandsEnabled { get { return sEnabled && sShowHands && sDrawActive; } }

        // Game.Draw owns XNA's mouse polling. The logic thread must never poll
        // or warp the same cursor concurrently with that snapshot. Draw's
        // wait-for-channel loop reuses this snapshot instead of replaying look.
        public static void BeginMouseFrame()
        {
            try
            {
                sRenderMouse = Mouse.GetState();
                Microsoft.Xna.Framework.Rectangle client = Game.Instance.Window.ClientBounds;
                bool active = sCaptureMouse && Game.Instance.Focused &&
                    client.Width >= 200 && client.Height >= 200;
                sMouseCenterX = client.Width / 2;
                sMouseCenterY = client.Height / 2;
                bool acquire = sRelativeMouse.Sample(sRenderMouse.X, sRenderMouse.Y,
                    sMouseCenterX, sMouseCenterY, active);
                if (!active) { sMouseCentered = false; return; }
                Mouse.SetPosition(sMouseCenterX, sMouseCenterY);
                // One readback only when acquiring/resizing measures the actual
                // XNA coordinate after DPI conversion or cursor clipping.
                if (acquire)
                {
                    MouseState centered = Mouse.GetState();
                    sRelativeMouse.SetRecenterResult(centered.X, centered.Y);
                }
                sMouseCentered = true;
            }
            catch (Exception error) { LogError(error); }
        }

        public static MouseState RenderMouseState() { return sRenderMouse; }

        // Keep vanilla button handling (spells, melee, interactions) but stop
        // its overhead mouse-to-ground movement and target-lock pointer warp
        // from fighting FPS WASD and relative look.
        public static void NativeMouseDirection(Avatar avatar, Vector2 value, bool inverted)
        {
            if (sEnabled && sRemapped && Object.ReferenceEquals(avatar, sAvatar) && !NativeOwnsLocomotion(avatar)) return;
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
            if (sSuppressAnimationPush && owner != null && Object.ReferenceEquals(owner, body)) return;
            if (sAdditionalForce == null)
                sAdditionalForce = body.GetType().GetProperty("AdditionalForce",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            sAdditionalForce.SetValue(body, force, null);
        }

        // Keep WASD walking on the level's own navigation mesh: generated FPS
        // walls have no collision and many rooms are open on the camera side.
        private static PropertyInfo sNavMeshProperty;
        private static PropertyInfo sIndoorsProperty;
        private static MethodInfo sNearest;
        private static Vector3 ClampToNavMesh(Avatar avatar, Vector3 movement)
        {
            if (movement.LengthSquared() < 0.0001f) return movement;
            try
            {
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                object scene = state == null || state.Level == null ? null : (object)state.Level.CurrentScene;
                if (scene == null) return movement;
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
        // While FPS owns a grounded, un-pushed avatar its horizontal velocity
        // must equal the WASD command; anything else is an unexplained push.
        private static FieldInfo fGround, fPushed, fJumping, fLeaving, fMaxSpeed, fSpeedMul;
        private static PropertyInfo pBodyVelocity;
        private static int sClampLogTick;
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
                if (sInputDiagnostics && unchecked(Environment.TickCount - sClampLogTick) > 500)
                {
                    sClampLogTick = Environment.TickCount;
                    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                        "MagickaFirstPerson.drift.log"), DateTime.Now.ToString("HH:mm:ss.fff") +
                        " CLAMP grounded velocity " + velocity + " -> " + wanted + Environment.NewLine);
                }
                velocity.X = wanted.X;
                velocity.Z = wanted.Z;
                pBodyVelocity.SetValue(body, velocity, null);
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
            Mouse.SetPosition(x, y);
        }
        public static void BeforeSceneRender(Scene scene, DataChannel channel)
        {
            try
            {
                LoadConfig();
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                bool liveRender = state != null && state.Initialized && !state.IsPaused &&
                    (sDrawActive || (state.IsInCutscene && sRenderActive));
                LevelGeometryOverlay.BeforeRender(scene, channel,
                    sReconstructedCeilings && sEnabled && sRemapped && sAvatar != null && liveRender);
            }
            catch (Exception error) { LogError(error); }
        }
        public static bool HudEnabled { get { return sEnabled && sDrawActive; } }
        // True while the FPS camera pose is applied, including cutscenes and
        // object interaction; render bridges key off this, not locomotion.
        public static bool RenderActive { get { return sEnabled && sRenderActive; } }
        public static float ViewYaw { get { return sYaw; } }
        public static float ViewPitch { get { return sPitch; } }
        public static float HandsMovementAmount { get { return sHandsMovementAmount; } }
        public static bool HandsCasting { get { return sHandsCasting; } }
        public static bool HandsAttacking { get { return sHandsAttacking; } }

        // Vanilla level geometry is authored for a fixed overhead viewpoint;
        // inside first-person rooms the reverse sides of many walls and floors
        // are discarded by Scene.Draw/DrawDepth's default face culling. This
        // bridge is called from those two drawing methods while the render
        // thread owns the GraphicsDevice. It preserves original culling for
        // non-FPS cameras and menus.
        public static void RestoreBackfaces(GraphicsDevice device)
        {
            if (device != null && sTwoSidedGeometry && sEnabled && sRemapped &&
                sRenderActive && sAvatar != null)
                device.RenderState.CullMode = CullMode.None;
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
                    if (groundT > 0.05f && groundT < 100f) t = groundT;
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

        // Integration adapter: no native world-item suppression until the
        // original-mesh viewmodel explicitly validates itself.
        public static bool HideEquippedWorldItem(object item)
        {
            return FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate.SuppressWorldMesh(item);
        }
        // Suppress only the local avatar's original third-person mesh while
        // the FPS camera is active. Other characters and their render data
        // continue down the original path.
        public static bool HideThirdPersonBody(object character)
        {
            return sEnabled && sRemapped && sAvatar != null &&
                Object.ReferenceEquals(character, sAvatar);
        }

        private static void LogError(Exception error)
        {
            try
            {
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
                    else if (key == "show_hands") sShowHands =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "double_sided_geometry") sTwoSidedGeometry =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "reconstructed_ceilings") sReconstructedCeilings =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "suppress_animation_push") sSuppressAnimationPush =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "skip_paradox_notice") sSkipLegalNotice =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "input_diagnostics") sInputDiagnostics =
                        (value == "1" || value.ToLowerInvariant() == "true");
                    else if (key == "swap_cast_move_buttons") sSwapCastMoveButtons =
                        (value == "1" || value.ToLowerInvariant() == "true");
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
                        if (key == "jump_impulse" && number >= 3.0f && number <= 11f)
                            sJump.VerticalImpulse = number;
                    }
                }
            }
            catch (Exception error) { LogError(error); }
        }

        private static bool TryGetPlayer(object controller, out Avatar avatar)
        {
            avatar = null;
            if (controller == null || !Game.Instance.Focused) return false;
            PlayState playState = GameStateManager.Instance.CurrentState as PlayState;
            if (playState == null || playState.IsPaused || playState.IsInCutscene ||
                !playState.Initialized || playState.Level == null ||
                playState.Level.CurrentScene == null)
                return false;
            PropertyInfo playerProperty = controller.GetType().GetProperty("Player",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (playerProperty == null) return false;
            Player player = playerProperty.GetValue(controller, null) as Player;
            if (player == null || !player.Playing) return false;
            avatar = player.Avatar;
            return avatar != null && !avatar.Dead;
        }

        // Existing game UI can stay open over an active PlayState. Do not
        // capture mouse movement or synthesize movement while chat/dialogs own
        // keyboard focus. Inspect the game's own input limit and chat flags.
        private static bool IsGameplayInputBlocked(Avatar avatar)
        {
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

        private static void ChangeBinding(string action, Keys key)
        {
            object binding = Enum.Parse(sBindingType, action, false);
            sSetKey.Invoke(sController, new object[] { binding, key });
        }

        private static void RestoreBindings()
        {
            if (sRemapped && sOriginalBindings != null && sBindingsField != null)
            {
                Array active = sBindingsField.GetValue(null) as Array;
                if (active != null && active.Length == sOriginalBindings.Length)
                    Array.Copy(sOriginalBindings, active, active.Length);
            }
            sRemapped = false;
            sAuthorityBody = null;
            sController = null;
            sAvatar = null;
            sMouseCentered = false;
            sCaptureMouse = false;
            sRelativeMouse.Sample(0, 0, 0, 0, false);
            sHaveYaw = false;
            sPitch = 0f;
            sJump.Reset();
            sDrawActive = false;
            sHandsMovementAmount = 0f;
            sHandsCasting = false;
            sHandsAttacking = false;
            sOriginalBindings = null;
        }

        private static void RemapBindings(object controller)
        {
            if (sRemapped && sController == controller) return;
            if (sRemapped) RestoreBindings();
            Type type = controller.GetType();
            sBindingType = type.Assembly.GetType("Magicka.KeyboardBindings", true);
            sSetKey = type.GetMethod("SetKey", BindingFlags.Instance | BindingFlags.Public);
            sBindingsField = type.GetField("mKeyboardBindings",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (sSetKey == null || sBindingsField == null)
                throw new MissingMemberException("KeyboardMouseController bindings are unavailable");
            Array bindings = sBindingsField.GetValue(null) as Array;
            if (bindings == null || bindings.Length != 17)
                throw new InvalidOperationException("Unexpected binding layout");
            sOriginalBindings = (Array)bindings.Clone();
            sController = controller;
            try
            {
                // Set all eight keys explicitly: a user may have rebound any
                // original element to W/A/S/D. Native Update still owns each
                // IsPressed/CanCast/Conjure/Cooldown path and the five-slot queue.
                ChangeBinding("Water", Keys.Q);
                ChangeBinding("Life", Keys.Z);
                ChangeBinding("Shield", Keys.E);
                ChangeBinding("Cold", Keys.R);
                ChangeBinding("Lightning", Keys.X);
                ChangeBinding("Arcane", Keys.C);
                ChangeBinding("Earth", Keys.V);
                ChangeBinding("Fire", Keys.F);
                ChangeBinding("Boost", Keys.G);

                // Preserve the native Cast/Move pair by default: RMB casts
                // (Shift+RMB area), LMB interacts (Shift+LMB weapon attack).
                // In particular, native tutorial prompts remain accurate.
                // The optional legacy FPS swap is explicit in the INI and
                // applies to gameplay bindings only, not the menu mouse UI.
                if (sSwapCastMoveButtons)
                {
                    int cast = (int)Enum.Parse(sBindingType, "Cast", false);
                    int move = (int)Enum.Parse(sBindingType, "Move", false);
                    object previousCast = bindings.GetValue(cast);
                    bindings.SetValue(bindings.GetValue(move), cast);
                    bindings.SetValue(previousCast, move);
                }
                sRemapped = true;
            }
            catch
            {
                // SetKey is invoked through reflection. If it fails halfway,
                // undo every partial assignment before the native Update runs.
                Array.Copy(sOriginalBindings, bindings, bindings.Length);
                sOriginalBindings = null;
                sController = null;
                sRemapped = false;
                throw;
            }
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
            if (!Game.Instance.Focused) return "unfocused";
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

        public static void BeforeInput(object source)
        {
            try
            {
                LoadConfig();
                object controller = source;
                PlayState current = GameStateManager.Instance.CurrentState as PlayState;
                // The current scene identity owns any retained death render gate.
                object itemScene = current == null || current.Level == null
                    ? null : (object)current.Level.CurrentScene;
                FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate.ObserveFrame(
                    itemScene, null, sEnabled);
                // TryGetPlayer deliberately rejects cutscenes. Do not treat that
                // temporary rejection as loss of the player: RestoreBindings and
                // StopMovement would cancel scripted movement and FPS camera.
                if (ShouldPreserveCutsceneView(current != null && current.IsInCutscene,
                    sEnabled, sRemapped, sAvatar != null && !sAvatar.Dead,
                    controller == sController || controller == null))
                {
                    sAuthorityBody = null;
                    sCaptureMouse = false;
                    sMouseCentered = false;
                    sRelativeMouse.Sample(0, 0, 0, 0, false);
                    sHandsMovementAmount = 0f;
                    sHandsCasting = false;
                    sHandsAttacking = false;
                    sDrawActive = false;
                    return;
                }
                Avatar avatar;
                if (controller == null || !TryGetPlayer(controller, out avatar))
                {
                    if (sRemapped && (controller == sController || controller == null))
                    {
                        TraceDrift("before", sAvatar, "release:" + ReleaseReason(controller));
                        sAuthorityBody = null;
                        StopMovement(sAvatar);
                        RestoreBindings();
                    }
                    return;
                }

                KeyboardState keys = Game.Instance.KeyboardState;
                bool toggle = keys.IsKeyDown(Keys.F8);
                if (toggle && !sTogglePressed)
                {
                    sEnabled = !sEnabled;
                    sMouseCentered = false;
                }
                sTogglePressed = toggle;
                bool handsToggle = keys.IsKeyDown(Keys.F9);
                if (handsToggle && !sHandsTogglePressed)
                    sShowHands = !sShowHands;
                sHandsTogglePressed = handsToggle;
                if (!sEnabled)
                {
                    FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate.Reset();
                }
                if (!sEnabled)
                {
                    sDrawActive = false;
                    if (sRemapped)
                    {
                        sAuthorityBody = null;
                        StopMovement(sAvatar);
                        RestoreBindings();
                    }
                    return;
                }

                RemapBindings(controller);
                sAvatar = avatar;
                FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate.ObserveFrame(
                    itemScene, avatar, sEnabled);
                if (IsGameplayInputBlocked(avatar))
                {
                    sAuthorityBody = null;
                    StopMovement(avatar);
                    sHandsMovementAmount = 0f;
                    sHandsCasting = false;
                    sHandsAttacking = false;
                    sMouseCentered = false;
                    sCaptureMouse = false;
                    sRelativeMouse.Sample(0, 0, 0, 0, false);
                    sDrawActive = false;
                    return;
                }
                if (!sHaveYaw)
                {
                    Vector3 look = avatar.Direction;
                    if (look.X * look.X + look.Z * look.Z < 0.0001f)
                        look = Vector3.Forward;
                    sYaw = (float)Math.Atan2(look.X, look.Z);
                    sHaveYaw = true;
                }

                sCaptureMouse = true;
                int dx, dy;
                sRelativeMouse.Consume(out dx, out dy);
                sYaw -= dx * sSensitivity;
                sYaw = MathHelper.WrapAngle(sYaw);
                sPitch = MathHelper.Clamp(sPitch - dy * sSensitivity, -1.32f, 1.32f);
                // Native spell states read this separately from locomotion.
                // The original UpdateMouseDirection mixed both responsibilities.
                if (sDesiredInputDirection == null)
                    throw new MissingFieldException("Avatar.mDesiredInputDirection");
                if (!NativeOwnsLocomotion(avatar))
                    sDesiredInputDirection.SetValue(avatar, new Vector3(
                        (float)Math.Sin(sYaw), 0f, (float)Math.Cos(sYaw)));
                else sAuthorityBody = null;
            }
            catch (Exception error) { LogError(error); }
        }

        public static void AfterInput(object source, float deltaSeconds)
        {
            try
            {
                if (!sEnabled || !sRemapped || sController != source || sAvatar == null)
                    return;
                PlayState cutsceneState = GameStateManager.Instance.CurrentState as PlayState;
                // Cutscenes drive the avatar natively; keep the FPS render
                // bridges alive but never fight scripted locomotion with stop.
                if (cutsceneState != null && cutsceneState.IsInCutscene)
                    return;
                Avatar avatar;
                if (!TryGetPlayer(sController, out avatar))
                {
                    sAuthorityBody = null;
                    StopMovement(sAvatar);
                    sCaptureMouse = false;
                    sRelativeMouse.Sample(0, 0, 0, 0, false);
                    sDrawActive = false;
                    return;
                }
                // Scene walk-ins and other scripted AvatarMove events drive the
                // body through the native AI, exactly as in vanilla where player
                // input is ignored meanwhile. Never fight them with WASD/stop.
                if (NativeOwnsLocomotion(avatar))
                {
                    sAuthorityBody = null;
                    TraceDrift("after", avatar, "scripted");
                    return;
                }
                if (IsGameplayInputBlocked(avatar))
                {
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

                Vector3 forward = new Vector3((float)Math.Sin(sYaw), 0f,
                    (float)Math.Cos(sYaw));
                Vector3 right = new Vector3(-forward.Z, 0f, forward.X);
                float f = (keys.IsKeyDown(Keys.W) ? 1f : 0f) -
                    (keys.IsKeyDown(Keys.S) ? 1f : 0f);
                float side = (keys.IsKeyDown(Keys.D) ? 1f : 0f) -
                    (keys.IsKeyDown(Keys.A) ? 1f : 0f);
                Vector3 movement = forward * f + right * side;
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
                sHandsCasting = (sSwapCastMoveButtons ? mouse.LeftButton : mouse.RightButton)
                    == ButtonState.Pressed;
                sHandsAttacking = (sSwapCastMoveButtons ? mouse.RightButton : mouse.LeftButton)
                    == ButtonState.Pressed;
                sDrawActive = true;

                // CharacterBody is internal in Magicka 1; use its original
                // movement/state transitions rather than altering physics positions.
                PropertyInfo bodyProperty = typeof(Magicka.GameLogic.Entities.Character).GetProperty("CharacterBody",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (bodyProperty != null)
                {
                    object body = bodyProperty.GetValue(avatar, null);
                    if (body != null)
                    {
                        PropertyInfo velocity = body.GetType().GetProperty("Movement",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (velocity != null && velocity.CanWrite)
                        {
                            SetAuthority(avatar, movement);
                            velocity.SetValue(body, movement, null);
                        }
                        // Movement setter replaces DesiredDirection with movement:
                        // restore camera yaw AFTER movement to permit strafing.
                        PropertyInfo direction = body.GetType().GetProperty("DesiredDirection",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (direction != null && direction.CanWrite)
                            direction.SetValue(body, forward, null);
                    }
                }
                if (movement.LengthSquared() < 0.0001f)
                    StopMovement(avatar);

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
                sJump.Update(avatar, keys.IsKeyDown(Keys.Space), true, true, deltaSeconds);
                TraceDrift("after", avatar, null);
                Game.Instance.IsMouseVisible = false;
            }
            catch (Exception error) { LogError(error); }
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
                if (!sEnabled || !sRemapped || sAvatar == null || state == null ||
                    state.Camera != camera || state.IsPaused ||
                    !Game.Instance.Focused || sAvatar.Dead)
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
                position.Y += MathHelper.Clamp(head + sEyeOffsetFromHead,
                    sAvatar.Capsule.Radius * 0.35f, 2.5f);
                float cp = (float)Math.Cos(sPitch);
                Vector3 look = new Vector3((float)Math.Sin(sYaw) * cp,
                    (float)Math.Sin(sPitch), (float)Math.Cos(sYaw) * cp);
                camera.Position = position;
                camera.Direction = look;
                camera.Up = Vector3.Up;
                camera.Fov = sFov;
                camera.NearPlaneDistance = 0.15f;
                // Largest generated indoor envelope diagonal is 568 units.
                // Keep its last background faces inside the FPS frustum.
                camera.FarPlaneDistance = 750f;
                sRenderActive = true;
                // Caller immediately executes PolygonHead.Camera.Update and
                // refreshes all three XNA camera state buffers and frusta.
            }
            catch (Exception error) { LogError(error); }
        }
    }
}
