// Render on the game's GUI target between the scene filter and the native HUD.
//
// Uses only ORIGINAL living Avatar.Model/AnimationController and equipped
// Item.Model. Never creates or substitutes stylized/flat limb geometry.
// Its single-source direct hook relies on existing RuntimeHooks.sAvatar,
// inspected read-only through NativeGeometryProbe.TryResolve.
using System;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.AnimationActions;
using Magicka.GameLogic.Entities.CharacterStates;
using Magicka.GameLogic.Entities.Items;
using MagickaFirstPerson;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead;
using System.Reflection;
using XNAnimation;

namespace FirstPersonMod.Research.Hands
{
    public static class NativeHandsCandidate
    {
        // Set ProbeOnly=true for the initial live geometry diagnostic; the
        // user must not mistake a compile success for verified native drawing.
        // The default/probe staging binary is readback-only. A SEPARATELY
        // NAMED isolated draw build explicitly defines R7_NATIVE_RENDER_PROBE.
#if R7_NATIVE_RENDER_PROBE
        private const bool DefaultProbeOnly = false;
#else
        private const bool DefaultProbeOnly = true;
#endif
        public static bool ProbeOnly = DefaultProbeOnly;
        public static bool RenderEnabled = true;
        public static bool EnablePoseDiagnostics = false;
        public static bool RequireEquippedStaff = false;

        public static float ViewmodelFovRadians = MathHelper.ToRadians(72f);
        public static float MinArmVertexWeight = 0.32f;
        public static float StaffVisualScale = 0.82f;
        public static float WeaponVisualScale = 1.02f;

        private static Avatar sAvatar;
        private static GraphicsDevice sDevice;
        private static Camera sCamera;
        private static DataChannel sDataChannel = DataChannel.None;
        private static SkinnedModel sAvatarModel;
        private static Model sItemModel;
        private static Model sWeaponModel;
        private static bool sAttempted;
        private static volatile bool sReady;
        private static int sNextAttemptTick;
        private static string sLastError;
        private static NativeArmSubsetTrial sLeft;
        private static NativeArmSubsetTrial sRight;
        private static NativeStaffTrial sStaff;
        private static NativeStaffTrial sWeapon;
        private const float ViewmodelNearPlane = 0.025f;
        private const float ViewmodelFarPlane = 20f;
        private const float ViewmodelNearDepth = 0f;
        private const float ViewmodelFarDepth = 1f;
        private const float DepthRetryMilliseconds = 1000f;
        private static Texture[] sSavedTextures;
        private static Viewport sSavedViewport;
        private static DepthStencilBuffer sSavedDepthBuffer;
        private static DepthStencilBuffer sViewmodelDepthBuffer;
        private static bool sDepthTargetOwned;
        private static bool sDepthDisabled;
        private static int sDepthBlockedUntilTick;
        private static VertexBuffer[] sStreamBuffers;
        private static int[] sStreamOffsets;
        private static int[] sStreamStrides;
        private static int sStreamCount;
        private static IndexBuffer sIndices;
        private static VertexDeclaration sDeclaration;
        private static bool sTargetsActive;
        private static volatile float sViewmodelVisibility = 1f;
        private static volatile bool sViewmodelHidden;
        // The game and foreground model have separate projections. Publish
        // the tip's screen ray, never a world-space position from a stale
        // camera frame. The logic thread rebuilds it with the current eye.
        private static readonly object tipLock = new object();
        private static Avatar tipOwner;
        private static Item tipItem;
        private static Vector2 tipRay;
        private static int tipTick;

        internal static bool TryTip(Avatar actor, out Vector2 ray)
        {
            lock (tipLock)
            {
                ray = tipRay;
                return tipItem != null && Object.ReferenceEquals(actor,tipOwner) &&
                    unchecked((uint)(Environment.TickCount - tipTick)) < 240u &&
                    Object.ReferenceEquals(tipItem,NativeGeometryProbe.StaffItem(actor));
            }
        }

        private static void RememberTip(Avatar actor, Item staff, Matrix visual, Matrix projection)
        {
            Vector3 local = Vector3.Transform(staff.AttachAbsoluteTransform.Translation,
                Matrix.Invert(staff.Transform));
            Vector3 tip = Vector3.Transform(local,visual);
            if (!(tip.Z < -.2f && tip.Z > -6f)) return;
            Vector2 ray = new Vector2(tip.X,tip.Y) * (projection.M22 / -tip.Z);
            if (!(Math.Abs(ray.X) < 1.65f && Math.Abs(ray.Y) < .96f)) return;
            lock (tipLock)
            {
                tipOwner = actor;
                tipItem = staff;
                tipRay = ray;
                tipTick = Environment.TickCount;
            }
        }
        private static int sLastPoseLogTick;
        private static readonly NativeFirstPersonAnimation sAnimation =
            new NativeFirstPersonAnimation();
        private static NativeFirstPersonAnimationInput sAnimationInput;
        private static NativeFirstPersonAnimationPose sAnimationPose;
        private static Vector3 sPreviousAnimationPosition;
        private static int sPreviousAnimationTick;
        private static bool sHaveAnimationSample;
        private static bool sAnimationGrounded = true;
        private static float sGroundContactSeconds;
        private static Item sPreparedStaffItem;
        private static Item sPreparedWeaponItem;
        private static Type sNativeJumpStateType;
        private static Type sNativeLandStateType;
        private static Type sNativeAttackStateType;
        private static readonly FieldInfo actionList = typeof(Magicka.GameLogic.Entities.Character).GetField(
            "mCurrentActions",BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo damageStart = typeof(AnimationAction).GetField(
            "mStartTime",BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo damageEnd = typeof(AnimationAction).GetField(
            "mEndTime",BindingFlags.Instance | BindingFlags.NonPublic);
        private static object timedClip;
        private static SwordStroke? recoilStart;
        private static SwordStroke? lastHammer;
        private static float recoilBlend;
        private static SwordCut cut;
        private static float lastClipTime;
        private static float sweepClock = -1f;
        private static float releaseSway = 1f;
        private static int lastAttackTick;
        private static bool alternateSwing, swordHand;
        private static bool pistolHand;
        private static HandgunSocket pistolSocket;
        private static int loggedAttacks;
        private static float contactTime;
        private static SwordStroke stroke;
        private static bool sNativeStateTypesResolved;

        public static string LastError { get { return sLastError; } }
        public static bool Ready { get { return sReady; } }

        public static void Draw(object game, Scene renderedScene, DataChannel channel)
        {
            try
            {
                sCamera = renderedScene == null ? null : renderedScene.Camera;
                sDataChannel = channel;
                if (sDepthDisabled)
                {
                    int now = Environment.TickCount;
                    if (unchecked(now - sDepthBlockedUntilTick) >= 0)
                    {
                        sDepthDisabled = false;
                        sDepthBlockedUntilTick = 0;
                        sAttempted = false;
                        sNextAttemptTick = 0;
                    }
                    else
                    {
                        sDepthDisabled = false;
                        sDepthBlockedUntilTick = 0;
                        if (sAvatar != null || sReady) Reset();
                        return;
                    }
                }
                if (!RuntimeHooks.HandsEnabled || !RuntimeHooks.RenderActive)
                {
                    if (sReady && sAvatar != null && sDevice != null &&
                        !sDevice.IsDisposed && RuntimeHooks.HandsRenderAllowed &&
                        (sAvatar.Dead || sAvatar.NormalizedHitPoints <= 0f) &&
                        sCamera != null && sDataChannel != DataChannel.None)
                    {
                        DrawCore(sAvatar, sDevice);
                    }
                    else if (sAvatar != null || sReady)
                    {
                        Reset();
                    }
                    return;
                }
                NativeGeometryProbe.OnRender(game);
                if (ProbeOnly || !RenderEnabled)
                {
                    if (sAvatar != null || sReady) Reset();
                    return;
                }
                Avatar avatar;
                GraphicsDevice device;
                string reason;
                if (!NativeGeometryProbe.TryResolve(game, out avatar, out device,
                    out reason))
                {
                    if (sAvatar != null || sReady) Reset();
                    return;
                }
                DrawCore(avatar, device);
            }
            catch (Exception error)
            {
                NativeGeometryProbe.Log("Unexpected native candidate failure:\n" +
                    error.ToString());
                string reason = "Unexpected native candidate failure: " +
                    error.GetType().Name + ": " + error.Message;
                if (sTargetsActive || sDepthTargetOwned) DisableDepth(reason);
                else Fail(reason);
            }
        }

        private static void DrawCore(Avatar avatar, GraphicsDevice device)
        {
            if (ProbeOnly || !RenderEnabled || avatar == null || device == null ||
                device.IsDisposed || device.GraphicsDeviceStatus != GraphicsDeviceStatus.Normal ||
                avatar.Model == null || sCamera == null ||
                sDataChannel == DataChannel.None || sDepthDisabled)
            {
                if (sAvatar != null || sReady) Reset();
                return;
            }
            bool dying = avatar.Dead || avatar.NormalizedHitPoints <= 0f;
            if (avatar.AnimationController == null)
            {
                if (dying) Reset();
                return;
            }
            if (dying && (!sReady || !Object.ReferenceEquals(avatar, sAvatar) ||
                !Object.ReferenceEquals(device, sDevice) ||
                !Object.ReferenceEquals(avatar.Model, sAvatarModel)))
            {
                Reset();
                return;
            }
            Item staffItem = dying ? sPreparedStaffItem : NativeGeometryProbe.StaffItem(avatar);
            Item weaponItem = dying ? sPreparedWeaponItem : NativeGeometryProbe.EquippedItem(avatar, 0);
            if (!dying && staffItem != null &&
                (!staffItem.Attached || staffItem.AnimationDetached))
                staffItem = null;
            if (!dying && weaponItem != null &&
                (!weaponItem.Attached || weaponItem.AnimationDetached))
                weaponItem = null;
            Model currentStaffModel = staffItem == null ? null : staffItem.Model;
            Model currentWeaponModel = weaponItem == null ? null : weaponItem.Model;
            if (!Object.ReferenceEquals(avatar, sAvatar) ||
                !Object.ReferenceEquals(device, sDevice) ||
                !Object.ReferenceEquals(avatar.Model, sAvatarModel) ||
                !Object.ReferenceEquals(currentStaffModel, sItemModel) ||
                !Object.ReferenceEquals(currentWeaponModel, sWeaponModel))
            {
                ReleasePrepared();
                sAvatar = avatar;
                sDevice = device;
                sAvatarModel = avatar.Model;
                sItemModel = currentStaffModel;
                sWeaponModel = currentWeaponModel;
                sAttempted = false;
                sNextAttemptTick = 0;
            }
            if (!sAttempted && !dying)
            {
                if (unchecked(Environment.TickCount - sNextAttemptTick) < 0 &&
                    sNextAttemptTick != 0)
                    return;
                sAnimation.Reset();
                ResetAnimationSample();
                Prepare(avatar, device, weaponItem, staffItem);
            }
            if (!sReady || sLeft == null || sRight == null) return;
            RenderNative(avatar, device, weaponItem, staffItem);
            if (sAnimationPose.State == NativeFirstPersonAnimationState.Hidden)
                Reset();
        }

        // Never infer semantic left/right by arbitrary bone numeric IDs.
        // Character.mLeftHandJoint and mRightHandJoint provide the actual
        // rig's starting indices; the probe selects their parent chains.
        private static void Prepare(Avatar avatar, GraphicsDevice device,
            Item weapon, Item staff)
        {
            sAttempted = true;
            sReady = false;
            string[] leftNames, rightNames;
            string reason;
            if (!NativeGeometryProbe.TryArmBoneNames(avatar, true,
                out leftNames, out reason))
            {
                Fail("Left native hand joint: " + reason);
                return;
            }
            if (!NativeGeometryProbe.TryArmBoneNames(avatar, false,
                out rightNames, out reason))
            {
                Fail("Right native hand joint: " + reason);
                return;
            }
            try
            {
                if (!sNativeStateTypesResolved)
                {
                    // Native jump/land states are internal. Resolve their types
                    // only during preparation; the hot path compares cached
                    // Type references without reflection or boxing.
                    Assembly gameAssembly = typeof(Magicka.GameLogic.Entities.Character).Assembly;
                    sNativeJumpStateType = gameAssembly.GetType(
                        "Magicka.GameLogic.Entities.CharacterStates.JumpState", false);
                    sNativeLandStateType = gameAssembly.GetType(
                        "Magicka.GameLogic.Entities.CharacterStates.LandState", false);
                    sNativeAttackStateType = gameAssembly.GetType(
                        "Magicka.GameLogic.Entities.CharacterStates.AttackState", false);
                    sNativeStateTypesResolved = true;
                }
                if (!NativeArmSubsetTrial.TryCreate(avatar, device, leftNames,
                    MinArmVertexWeight, out sLeft, out reason))
                {
                    Fail("Left original arm vertices: " + reason);
                    return;
                }
                bool pistol = weapon != null && weapon.WeaponClass == Magicka.WeaponClass.Handgun &&
                    HandgunSocket.TryFit(weapon.Name, WeaponVisualScale, out pistolSocket);
                if (!NativeArmSubsetTrial.TryCreate(avatar, device, rightNames,
                    MinArmVertexWeight, pistol, out sRight, out reason))
                {
                    Fail("Right original arm vertices: " + reason);
                    ReleasePrepared();
                    return;
                }
                if (sLeft.TriangleCount < 12 || sRight.TriangleCount < 12)
                {
                    Fail("Insufficient original arm triangles: left=" +
                        sLeft.TriangleCount + " right=" + sRight.TriangleCount);
                    ReleasePrepared();
                    return;
                }
                if (staff == null || staff.Model == null)
                {
                    if (RequireEquippedStaff)
                    {
                        Fail("No loaded original staff Item.Model at Equipment[1]");
                        ReleasePrepared();
                        return;
                    }
                }
                else if (!NativeStaffTrial.TryCreate(staff, device,
                    out sStaff, out reason))
                {
                    if (RequireEquippedStaff)
                    {
                        Fail("Original equipped staff forward shader: " + reason);
                        ReleasePrepared();
                        return;
                    }
                    NativeGeometryProbe.Log("Staff skipped: " + reason);
                }
                if (weapon != null && weapon.Model != null &&
                    !NativeStaffTrial.TryCreate(weapon, device,
                        out sWeapon, out reason))
                {
                    // Fail closed for an unsupported material; keep the native
                    // world weapon untouched, but allow the valid arms trial.
                    NativeGeometryProbe.Log("Weapon skipped: " + reason);
                }
                sLastError = null;
                sPreparedStaffItem = staff;
                sPreparedWeaponItem = weapon;
                sReady = true;
                NativeGeometryProbe.Log("PREPARED ORIGINAL viewmodel leftTriangles=" +
                    sLeft.TriangleCount + " rightTriangles=" +
                    sRight.TriangleCount + " weapon=" + (sWeapon != null) +
                    " staff=" + (sStaff != null) + " robe=" + avatar.Color);
            }
            catch (Exception error)
            {
                Fail("Prepare exception: " + error.GetType().Name + ": " +
                    error.Message);
                ReleasePrepared();
            }
        }

        private static void ResetAnimationSample()
        {
            groundClip = null;
            groundGlow = 0f;
            pullingOut = false;
            timedClip = null;
            recoilStart = lastHammer = null;
            alternateSwing = false;
            sPreviousAnimationPosition = Vector3.Zero;
            sPreviousAnimationTick = 0;
            sHaveAnimationSample = false;
            sAnimationGrounded = true;
            sGroundContactSeconds = 0f;
        }

        private static bool IsGungnir(Item weapon)
        {
            return weapon != null && String.Equals(weapon.Name, "weapon_gungnr",
                StringComparison.OrdinalIgnoreCase);
        }

        private static SwordStroke BladeMotion(Item weapon, float time, float contact)
        {
            if (weapon != null && String.Equals(weapon.Name, "weapon_excalibur",
                StringComparison.OrdinalIgnoreCase))
                return SwordStroke.Excalibur(time, contact, cut, ViewmodelFovRadians);
            if (weapon != null && String.Equals(weapon.Name, "weapon_blade_of_chill",
                StringComparison.OrdinalIgnoreCase))
                return SwordStroke.Chill(time, contact, cut, ViewmodelFovRadians);
            // XNB measurements of named Slash and Thrust blades only.
            // Negative offsets leave a fitting blade unchanged at the default FOV.
            float tilt;
            switch (weapon == null ? null : weapon.Name)
            {
                case "weapon_gloryblade": tilt = 34f; break;
                case "weapon_dungeons_wurstmesser": tilt = 25f; break;
                case "weapon_heirloom_ornate_war_sabre":
                case "weapon_epic_sword_of_destruction": tilt = 15f; break;
                case "weapon_light_saber": // its effect1 is at 1.529 m despite the hilt-only mesh
                case "weapon_wight_blade":
                case "weapon_masamune": tilt = 14f; break;
                case "weapon_frostjoy": tilt = 11.5f; break;
                case "weapon_dungeons_barbsword":
                case "weapon_holy_divider": tilt = 10f; break;
                case "weapon_goblin_captain_cleaver":
                case "weapon_grayskull":
                case "weapon_mortus": tilt = 9f; break;
                case "weapon_stormbringer": tilt = 7.5f; break;
                case "weapon_thunderblade":
                case "weapon_obsidian_tear":
                case "weapon_tyrfing":
                case "weapon_elf_slasher":
                case "weapon_exotic_blade_2":
                case "weapon_exotic_blade":
                case "weapon_mulmat_al_efir":
                case "weapon_horsebane": tilt = 5f; break;
                case "weapon_sharpe":
                case "weapon_blade_of_surt":
                case "weapon_frost_cleaver":
                case "weapon_quietus":
                case "weapon_ch_cursed_sword":
                case "weapon_sinister":
                case "weapon_sharp_blade":
                case "weapon_zsaber": tilt = 0f; break;
                case "weapon_mastersword":
                case "weapon_dothrake_blade": tilt = -1f; break;
                case "weapon_founders_sabre":
                case "weapon_savanna_remains": tilt = -1.5f; break;
                case "weapon_barbarian_sword": tilt = -2f; break;
                default: return SwordStroke.Sample(time, contact, cut);
            }
            return SwordStroke.LongBlade(time, contact, cut, ViewmodelFovRadians, tilt, 41f);
        }

        private static object spellCutClip;
        private static float spellContact;

        private static bool SpellCutClip(Avatar avatar, Item weapon)
        {
            if (!(avatar.CurrentState is CastState) ||
                avatar.CastType != Magicka.GameLogic.Spells.CastType.Weapon || !BladeClass(weapon)) return false;
            return IsReleaseAnimation(avatar);
        }

        private static bool BladeClass(Item weapon)
        {
            switch (weapon.WeaponClass)
            {
                case Magicka.WeaponClass.Slash_Fast:
                case Magicka.WeaponClass.Slash_Medium:
                case Magicka.WeaponClass.Slash_Slow:
                case Magicka.WeaponClass.Thrust_Fast:
                case Magicka.WeaponClass.Thrust_Medium:
                case Magicka.WeaponClass.Thrust_Slow:
                    return true;
                default: return false;
            }
        }

        private static bool IsReleaseAnimation(Avatar avatar)
        {
            // cast_sword itself only enchants the blade. For these four
            // release clips SpellCharged is consumed well before contact.
            switch (avatar.CurrentAnimation)
            {
                case Magicka.Animations.cast_sword_projectile:
                case Magicka.Animations.cast_sword_lightning:
                case Magicka.Animations.cast_sword_railgun:
                case Magicka.Animations.cast_sword_spray: return true;
                default: return false;
            }
        }

        private static float ReleaseMarker(Avatar avatar)
        {
            // Projectile and barrier effects fire in CastSpell.Kill ->
            // AnimationEnd. Instant weapon effects fire on InternalExecute.
            bool delayed = avatar.CurrentAnimation == Magicka.Animations.cast_sword_projectile;
            FieldInfo marker = delayed ? damageEnd : damageStart;
            AnimationAction[] actions = actionList == null ? null :
                actionList.GetValue(avatar) as AnimationAction[];
            if (marker != null && actions != null)
                foreach (AnimationAction action in actions)
                    if (action is CastSpell)
                    {
                        float at = (float)marker.GetValue(action);
                        if (at >= (avatar.CastType == Magicka.GameLogic.Spells.CastType.Area ? 0f : .15f) &&
                            at <= .72f) return at;
                    }
            return delayed ? .45f : .27f;
        }

        private static object groundClip;
        private static float groundMarker, groundGlow, groundProgress;
        private static Vector3 groundTint;
        private static bool pullingOut;
        private static int pullTick;
        private static SwordStroke groundPose;

        private static bool AreaClip(Avatar avatar)
        {
            if (!(avatar.CurrentState is CastState) ||
                avatar.CastType != Magicka.GameLogic.Spells.CastType.Area) return false;
            switch (avatar.CurrentAnimation)
            {
                case Magicka.Animations.cast_area_blast:
                case Magicka.Animations.cast_area_ground:
                case Magicka.Animations.cast_area_lightning:
                case Magicka.Animations.cast_area_push:
                case Magicka.Animations.cast_area_fireworks: return true;
                default: return false;
            }
        }

        private static bool Grounding(Avatar avatar, Item weapon, XNAnimation.Controllers.AnimationController controller,
            out SwordStroke result)
        {
            result = new SwordStroke();
            if (!SwordStroke.CanPlant(weapon.Name)) return false;
            bool area = AreaClip(avatar);
            if (!area && groundClip == null) return false;
            SwordStroke guard = BladeMotion(weapon,0f,.4f);
            if (area)
            {
                bool entering = controller.CrossFadeEnabled && controller.CrossFadeAnimationClip != null;
                object clip = entering ? controller.CrossFadeAnimationClip : controller.AnimationClip;
                float duration = entering ? controller.CrossFadeAnimationClip.Duration : controller.AnimationClip.Duration;
                if (!Object.ReferenceEquals(groundClip,clip) || pullingOut)
                {
                    groundClip = clip;
                    pullingOut = false;
                    groundProgress = 0f;
                    groundMarker = ReleaseMarker(avatar);
                    groundTint = avatar.Spell.GetColor();
                    if (!(groundTint.LengthSquared()>.0001f))
                        groundTint = new Vector3(.56f,.83f,1f);
                }
                // Include the native transition into the cast in the lift.
                // A zero marker fires instantly. Never delay the real spell.
                float lead = .075f;
                float elapsed = controller.CrossFadeEnabled ? controller.CrossFadeTime : lead+controller.Time;
                float hit = Math.Max(.105f,lead+groundMarker*duration);
                groundProgress = Math.Max(groundProgress,MathHelper.Clamp(elapsed/hit,0f,1f));
                groundPose = SwordStroke.Plant(guard,groundProgress,weapon.Name=="weapon_broken_sword");
                groundGlow = MathHelper.Clamp((groundProgress-.37f)/.58f,0f,1f);
                result = groundPose;
                releaseSway = 1f-groundProgress;
                return true;
            }
            if (avatar.CurrentAnimation == Magicka.Animations.idle ||
                avatar.CurrentAnimation == Magicka.Animations.move_walk ||
                avatar.CurrentAnimation == Magicka.Animations.move_run)
            {
                if (!pullingOut) { pullingOut=true; pullTick=Environment.TickCount; }
                float t = unchecked((uint)(Environment.TickCount-pullTick))/195f;
                if (t<1f)
                {
                    result = SwordStroke.Unplant(groundPose,guard,t);
                    groundGlow = Math.Max(0f,1f-3f*t)*groundProgress;
                    releaseSway = t;
                    return true;
                }
            }
            return false;
        }

        // Follow the current attack clip. Clicks during dialogue and interaction
        // never enter AttackState and must not trigger a viewmodel swing.
        private static SwordStroke Swing(Avatar avatar, Type stateType, Item weapon)
        {
            sweepClock = -1f;
            releaseSway = 1f;
            groundGlow = 0f;
            bool spear = IsGungnir(weapon);
            XNAnimation.Controllers.AnimationController controller = avatar.AnimationController;
            bool attack = sWeapon != null && !avatar.WieldingGun && !avatar.Dead && controller != null &&
                stateType != null && stateType == sNativeAttackStateType && controller.AnimationClip != null;
            // The outgoing clip remains active during a stock crossfade. Use
            // the last rendered low pose for both recovery and chained blows.
            if (weapon != null && !avatar.Dead && controller != null &&
                String.Equals(weapon.Name,"weapon_warhammer",StringComparison.OrdinalIgnoreCase))
            {
                bool second = avatar.CurrentAnimation == Magicka.Animations.attack_melee1;
                bool hammer = attack && (second || avatar.CurrentAnimation == Magicka.Animations.attack_melee0);
                if (controller.CrossFadeEnabled && (lastHammer.HasValue || hammer))
                {
                    SwordStroke guard = SwordStroke.Sample(0f,.4f);
                    float blend = MathHelper.Clamp(controller.CrossFadeTime /
                        Math.Max(.001f,controller.CrossFadeDuration),0f,1f);
                    releaseSway = MathHelper.Lerp(lastHammer.HasValue ? .08f : 1f,hammer ? .08f : 1f,blend);
                    return SwordStroke.Recover(lastHammer.GetValueOrDefault(guard),
                        hammer ? SwordStroke.Hammer(0f,second) : guard,blend);
                }
                if (hammer && controller.AnimationClip.Duration > .001f)
                {
                    timedClip = spellCutClip = groundClip = null;
                    pullingOut = false;
                    recoilStart = null;
                    releaseSway = .08f;
                    SwordStroke blow = SwordStroke.Hammer(controller.Time/controller.AnimationClip.Duration,second);
                    lastHammer = blow;
                    return blow;
                }
            }
            lastHammer = null;
            SwordStroke planting;
            if (!attack && !avatar.Dead && sWeapon != null && weapon != null && !avatar.WieldingGun &&
                controller != null && controller.AnimationClip != null &&
                Grounding(avatar,weapon,controller,out planting))
            {
                timedClip = spellCutClip = null;
                recoilStart = null;
                return planting;
            }
            groundClip = null;
            pullingOut = false;
            if (!attack && !spear && sWeapon != null && weapon != null && !avatar.WieldingGun &&
                !avatar.Dead && controller != null && controller.AnimationClip != null &&
                controller.AnimationClip.Duration > .001f)
            {
                // CrossFade runs the outgoing clip; its actions do not yet
                // belong to the incoming spell. Follow the active clip clock
                // even during slow motion, never a mouse-down timer.
                bool release = !controller.CrossFadeEnabled && SpellCutClip(avatar,weapon);
                bool settle = controller.CrossFadeEnabled && spellCutClip != null &&
                    Object.ReferenceEquals(spellCutClip,controller.AnimationClip) &&
                    (avatar.CurrentAnimation == Magicka.Animations.idle ||
                     avatar.CurrentAnimation == Magicka.Animations.move_walk);
                if (release || settle)
                {
                    if (release && !Object.ReferenceEquals(spellCutClip,controller.AnimationClip))
                    {
                        spellCutClip = controller.AnimationClip;
                        spellContact = ReleaseMarker(avatar);
                    }
                    timedClip = null;
                    recoilStart = null;
                    SwordStroke guard = BladeMotion(weapon,0f,.4f);
                    float phase = controller.Time/controller.AnimationClip.Duration;
                    SwordStroke slash = SwordStroke.Discharge(guard,phase,spellContact);
                    releaseSway = SwordStroke.Sway(phase,spellContact);
                    // ShieldSpell can leave CastState before the clip ends.
                    if (settle)
                    {
                        float blend = MathHelper.Clamp(controller.CrossFadeTime /
                            Math.Max(.001f,controller.CrossFadeDuration),0f,1f);
                        slash = SwordStroke.Recover(slash,guard,blend);
                        releaseSway = MathHelper.Lerp(releaseSway,1f,blend);
                    }
                    return slash;
                }
            }
            spellCutClip = null;
            bool recoil = attack && avatar.CurrentAnimation == Magicka.Animations.attack_recoil;
            if (!recoil) recoilStart = null;
            if (!attack || controller.CrossFadeEnabled || recoil)
            {
                // A deflection stays in AttackState. Recover from the visible hit
                // through the stock blend and recoil instead of starting another cut.
                if (recoil && timedClip != null)
                {
                    recoilStart = stroke;
                    recoilBlend = controller.CrossFadeEnabled ? controller.CrossFadeDuration : 0f;
                }
                timedClip = null;
                SwordStroke ready = spear ? SwordStroke.Gungnir(0f,.4f) : BladeMotion(weapon,0f,.4f);
                if (!recoilStart.HasValue) return ready;
                // The controller resets both clocks when the blend finishes.
                float elapsed = controller.CrossFadeEnabled ? controller.CrossFadeTime : recoilBlend + controller.Time;
                float length = controller.CrossFadeEnabled && controller.CrossFadeAnimationClip != null
                    ? controller.CrossFadeAnimationClip.Duration : controller.AnimationClip.Duration;
                return SwordStroke.Recover(recoilStart.Value,ready,elapsed / Math.Max(.001f,recoilBlend + length));
            }
            float duration = controller.AnimationClip.Duration;
            if (!(duration > .001f))
                return spear ? SwordStroke.Gungnir(0f,.4f) : BladeMotion(weapon,0f,.4f);
            float t = controller.Time / duration;
            if (!Object.ReferenceEquals(timedClip,controller.AnimationClip) || t < lastClipTime - .15f)
            {
                timedClip = controller.AnimationClip;
                // Open a fresh exchange from the sword shoulder. A second
                // immediate slash may come back from the other side.
                cut = SwordStroke.Select(RuntimeHooks.SwordDirection,alternateSwing &&
                    unchecked((uint)(Environment.TickCount-lastAttackTick)) < 380u);
                bool nativeSide = weapon != null && SwordStroke.CanPlant(weapon.Name) &&
                    (avatar.CurrentAnimation == Magicka.Animations.attack_melee0 ||
                     avatar.CurrentAnimation == Magicka.Animations.attack_melee1) &&
                    (weapon.WeaponClass == Magicka.WeaponClass.Slash_Fast ||
                     weapon.WeaponClass == Magicka.WeaponClass.Slash_Medium ||
                     weapon.WeaponClass == Magicka.WeaponClass.Slash_Slow);
                bool second = avatar.CurrentAnimation == Magicka.Animations.attack_melee1;
                // With no directional override, use the same side as the world avatar.
                if (nativeSide && RuntimeHooks.SwordDirection == 0)
                    cut = second ? SwordCut.Return : SwordCut.Forehand;
                alternateSwing = cut == SwordCut.Forehand;
                contactTime = .40f;
                // Look up damage timing only on entry to a new attack.
                // Do not change the clip, the hit list or the damage action.
                AnimationAction[] actions = actionList == null ? null :
                    actionList.GetValue(avatar) as AnimationAction[];
                if (actions != null && damageStart != null && damageEnd != null)
                    foreach (AnimationAction action in actions)
                    {
                        if (!(action is DealDamage)) continue;
                        float from = (float)damageStart.GetValue(action);
                        float to = (float)damageEnd.GetValue(action);
                        if (from >= 0f && from <= 1f)
                            contactTime = from + MathHelper.Clamp((to-from)*.33f,0f,.065f);
                        // Match the native edge crossing the centre plane. Never
                        // shift actual DealDamage or force an unsupported clip.
                        if (nativeSide && (cut == SwordCut.Forehand || cut == SwordCut.Return))
                        {
                            float crossing = weapon.WeaponClass == Magicka.WeaponClass.Slash_Fast
                                ? (second ? .256f : .259f) : weapon.WeaponClass == Magicka.WeaponClass.Slash_Slow
                                ? (second ? .550f : .589f) : (second ? .452f : .417f);
                            if (crossing >= from && crossing <= to) contactTime = crossing;
                        }
                        if (EnablePoseDiagnostics || loggedAttacks < 8)
                        {
                            ++loggedAttacks;
                            NativeGeometryProbe.Log("Sword " + avatar.CurrentAnimation +
                                " duration=" + duration + " damage=" + from + ".." + to +
                                " contact=" + contactTime + " cut=" + cut + " entry=" + t);
                        }
                        break;
                    }
            }
            lastClipTime = t;
            lastAttackTick = Environment.TickCount;
            if (spear) return SwordStroke.Gungnir(t,contactTime);
            if (weapon != null && BladeClass(weapon) && cut != SwordCut.Thrust &&
                !String.Equals(weapon.Name,"weapon_excalibur",StringComparison.OrdinalIgnoreCase))
                sweepClock = t;
            return BladeMotion(weapon,t >= 0f && t <= 1f ? t : 0f,contactTime);
        }

        private static void UpdateAnimation(Avatar avatar, Item weapon)
        {
            int now = Environment.TickCount;
            float dt = sHaveAnimationSample ?
                (unchecked(now - sPreviousAnimationTick) / 1000f) : (1f / 60f);
            dt = Math.Max(0.001f, Math.Min(0.1f, dt));
            Vector3 position = avatar.Position;
            float speed = 0f;
            float verticalVelocity = 0f;
            float strafe = 0f;
            if (sHaveAnimationSample)
            {
                float dx = position.X - sPreviousAnimationPosition.X;
                float dy = position.Y - sPreviousAnimationPosition.Y;
                float dz = position.Z - sPreviousAnimationPosition.Z;
                speed = (float)Math.Sqrt(dx * dx + dz * dz) / dt;
                verticalVelocity = dy / dt;
                if (speed > 0.05f)
                {
                    float yaw = RuntimeHooks.ViewYaw;
                    float rightSpeed = (-dx * (float)Math.Cos(yaw) +
                        dz * (float)Math.Sin(yaw)) / dt;
                    strafe = rightSpeed / speed;
                }
                speed = Math.Max(0f, Math.Min(12f, speed));
                verticalVelocity = Math.Max(-20f, Math.Min(20f, verticalVelocity));
                strafe = Math.Max(-1f, Math.Min(1f, strafe));
            }

            Type stateType = avatar.CurrentState == null ? null : avatar.CurrentState.GetType();
            bool nativeJump = stateType != null && stateType == sNativeJumpStateType;
            bool nativeLand = stateType != null && stateType == sNativeLandStateType;
            bool jumping = avatar.CurrentState is FirstPersonJumpState || nativeJump;
            bool dropping = avatar.CurrentState is DropState;
            bool explicitlyAirborne = jumping || dropping;
            if (explicitlyAirborne)
            {
                sAnimationGrounded = false;
                sGroundContactSeconds = 0f;
            }
            else if (!sAnimationGrounded)
            {
                // Coyote-style contact confirmation prevents a slow fall or
                // one noisy position sample from creating a false landing.
                sGroundContactSeconds =
                    (Math.Abs(verticalVelocity) <= 0.7f || nativeLand) ?
                    sGroundContactSeconds + dt : 0f;
                if (sGroundContactSeconds >= 0.08f || nativeLand)
                    sAnimationGrounded = true;
            }
            else
            {
                // Walking off a ledge has no native JumpState. A sustained
                // downward velocity releases the grounded latch.
                if (verticalVelocity < -1.25f)
                {
                    sAnimationGrounded = false;
                    sGroundContactSeconds = 0f;
                }
            }

            sAnimationInput.DeltaSeconds = dt;
            sAnimationInput.HorizontalSpeed = speed;
            sAnimationInput.VerticalVelocity = verticalVelocity;
            sAnimationInput.Strafe = strafe;
            sAnimationInput.ViewYaw = RuntimeHooks.ViewYaw;
            sAnimationInput.ViewPitch = RuntimeHooks.ViewPitch;
            sAnimationInput.Grounded = sAnimationGrounded;
            sAnimationInput.Jumping = jumping;
            sAnimationInput.SelfCasting = RuntimeHooks.HandsSelfCasting ||
                (avatar.CurrentState is CastState &&
                 avatar.CastType == Magicka.GameLogic.Spells.CastType.Self);
            sAnimationInput.Casting = RuntimeHooks.HandsCasting && !sAnimationInput.SelfCasting;
            stroke = Swing(avatar,stateType,weapon);
            sAnimationInput.Attacking = RuntimeHooks.HandsAttacking &&
                (sWeapon == null || avatar.WieldingGun);
            sAnimationInput.Dead = avatar.Dead || avatar.NormalizedHitPoints <= 0f;
            if (!sAnimation.Update(ref sAnimationInput, ref sAnimationPose))
            {
                Fail("Nonfinite first-person animation sample");
                return;
            }
            sViewmodelVisibility = sAnimationPose.Visibility;
            sViewmodelHidden = sAnimationPose.State == NativeFirstPersonAnimationState.Hidden;
            sPreviousAnimationPosition = position;
            sPreviousAnimationTick = now;
            sHaveAnimationSample = true;
        }

        // Align an already transformed model axis without losing its roll.
        // All of this is local to the render pass. Spell origins and actual
        // attachment matrices continue to follow the original skeleton.
        private static Matrix AimAxis(Vector3 from, Vector3 to)
        {
            if (from.LengthSquared() < .00001f || to.LengthSquared() < .00001f)
                return Matrix.Identity;
            from.Normalize();
            to.Normalize();
            Vector3 axis = Vector3.Cross(from, to);
            float dot = MathHelper.Clamp(Vector3.Dot(from,to), -1f, 1f);
            if (axis.LengthSquared() < .000001f)
            {
                if (dot > 0) return Matrix.Identity;
                axis = Vector3.Cross(from, Math.Abs(from.X)<.8f ? Vector3.UnitX : Vector3.UnitY);
            }
            axis.Normalize();
            return Matrix.CreateFromAxisAngle(axis, (float)Math.Acos(dot));
        }

        private static Matrix Sleeve(NativeArmSubsetTrial sleeve,
            Vector3 anchor, float side, NativeFirstPersonAnimationTransform pose)
        {
            // The overhead run animation sometimes puts an elbow *past*
            // the hand. Start each FPS arm in its original model bind pose
            // and animate it in camera space, independent of world heading.
            Vector3 arm = sleeve.BindShoulder - sleeve.BindGrip;
            float reach = side > 0 ? stroke.Reach : 0f;
            Matrix turn = AimAxis(arm, new Vector3(.60f*side+.54f*reach,-1f,.64f+.40f*reach));
            return Matrix.CreateTranslation(-sleeve.BindGrip) * turn *
                NativeFirstPersonAnimation.CameraRotation(pose.Rotation) *
                Matrix.CreateTranslation(anchor + pose.Translation);
        }

        // Native scythe_of_maleviolence_0 is nearly edge-on in the left hand.
        // Roll the model about the moving shaft, preserving the grip and attach0.
        // Allow less roll when a narrow projection brings the tip to the left edge.
        private static Matrix OrientScythe(string itemName, Matrix visual, Matrix grip, float projectionX)
        {
            if (!String.Equals(itemName, "staff_scythe", StringComparison.OrdinalIgnoreCase))
                return visual;
            float roll = MathHelper.Clamp(45f - 55f * (projectionX - .84f), 18f, 45f);
            visual *= Matrix.CreateFromAxisAngle(Vector3.Normalize(grip.Up), MathHelper.ToRadians(roll));
            visual.Translation = grip.Translation;
            return visual;
        }

        private static Matrix HeldItem(Item item, Vector3 anchor, Vector3 target,
            NativeFirstPersonAnimationTransform pose, float scale)
        {
            Matrix itemSpace = item.Transform;
            Vector3 axis = item.AttachAbsoluteTransform.Translation - itemSpace.Translation;
            itemSpace.Translation = Vector3.Zero;
            if (axis.LengthSquared() < .0025f) axis = itemSpace.Up;
            // Recover the native long axis in object space. Player yaw must
            // not spin the staff around its shaft, or turn the blade edge-on.
            axis = Vector3.TransformNormal(axis, Matrix.Invert(itemSpace));
            return Matrix.CreateScale(scale) * AimAxis(axis, target) *
                NativeFirstPersonAnimation.CameraRotation(pose.Rotation) *
                Matrix.CreateTranslation(anchor + pose.Translation);
        }

        private static void RenderNative(Avatar avatar, GraphicsDevice device,
            Item weapon, Item staff)
        {
            UpdateAnimation(avatar,weapon);
            if (!sReady || ProbeOnly || sViewmodelHidden ||
                sViewmodelVisibility <= 0.0001f)
                return;
            Viewport viewport = device.Viewport;
            if (viewport.Width < 320 || viewport.Height < 240) return;

            Matrix projection;
            string projectionFailure;
            if (!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                ViewmodelFovRadians, (float)viewport.Width / viewport.Height,
                ViewmodelNearPlane, ViewmodelFarPlane,
                out projection, out projectionFailure))
            {
                Fail("Invalid viewmodel depth projection: " + projectionFailure);
                return;
            }
            float strike = sAnimationPose.AttackAmount;
            float cast = sAnimationPose.CastAmount;
            float self = sAnimationPose.SelfAmount;
            Vector3 leftAnchor = new Vector3(-.84f + .27f*cast - .12f*stroke.Reach,
                -.57f + .10f*cast - .08f*stroke.Reach, -1.24f - .16f*cast);
            leftAnchor += new Vector3(.35f,-.020f,.06f)*self;
            pistolHand = sWeapon != null && weapon != null && sRight.PistolGrip;
            swordHand = sWeapon != null && weapon != null && !pistolHand && !avatar.WieldingGun;
            Vector3 rightAnchor = new Vector3(.84f,-.57f,-1.24f) +
                new Vector3(-.16f*strike,.08f*strike,-.18f*strike);
            Matrix leftView;
            Matrix rightView;
            Matrix staffVisual = Matrix.Identity;
            Matrix weaponVisual = Matrix.Identity;
            Matrix itemInGrip = Matrix.Identity;
            NativeFirstPersonAnimationTransform swordMotion = sAnimationPose.RightHand;
            if (sStaff != null && staff != null)
            {
                Vector3 staffAxis = new Vector3(.12f+.20f*cast,.96f-.45f*cast,-.24f-.64f*cast);
                staffAxis = Vector3.Lerp(staffAxis,new Vector3(.46f,.81f,-.23f),self);
                staffVisual = HeldItem(staff,leftAnchor + sAnimationPose.LeftHand.Translation,
                    staffAxis,
                    sAnimationPose.Staff,StaffVisualScale);
                // Follow the same shaft and sway while casting. Keep the
                // original item's transform and the projected spell ray.
                Matrix grip = Matrix.CreateRotationY(-1.06f-.65f*cast+.14f*self) *
                    AimAxis(Vector3.Up,staffAxis) *
                    NativeFirstPersonAnimation.CameraRotation(sAnimationPose.Staff.Rotation);
                grip.Translation = staffVisual.Translation;
                staffVisual = OrientScythe(staff.Name, staffVisual, grip, projection.M11);
                leftView = sLeft.GripSpace * grip;
                RememberTip(avatar,staff,staffVisual,projection);
            }
            else leftView = Sleeve(sLeft,leftAnchor,-1,sAnimationPose.LeftHand);
            if (swordHand)
            {
                // One socket for hilt and fingers, including bob and sway.
                // A separate item sway would let the pommel cut the wrist.
                // The wrist, weapon and edge agree even while strafing.
                float sway = releaseSway * SwordStroke.Sway(sweepClock,contactTime);
                swordMotion.Rotation *= sway;
                swordMotion.Translation *= sway;
                Matrix grip = stroke.Transform(
                    NativeFirstPersonAnimation.CameraRotation(swordMotion.Rotation),
                    swordMotion.Translation);
                if (IsGungnir(weapon)) RuntimeHooks.GungnirGlow.Remember(weapon, grip, projection.M22);
                rightView = sRight.GripSpace * grip;
                Matrix model = weapon.Transform;
                Vector3 axis = weapon.AttachAbsoluteTransform.Translation - model.Translation;
                model.Translation = Vector3.Zero;
                axis = axis.LengthSquared() < .0025f ? Vector3.Up :
                    Vector3.TransformNormal(axis,Matrix.Invert(model));
                // The long burning blade clips the upper edge even at rest
                // with the short sword's magnification. Keep the shared grip
                // and attack timing, and fit its tip above the guard.
                float magnification = String.Equals(weapon.Name, "weapon_blade_of_surt",
                    StringComparison.OrdinalIgnoreCase) ? 1.035f : 1.14f;
                itemInGrip = Matrix.CreateScale(WeaponVisualScale*magnification) *
                    // Gungnir has its point on -Y and attach0 near the palm.
                    (IsGungnir(weapon) ? Matrix.CreateRotationX(MathHelper.Pi) :
                        AimAxis(axis,Vector3.Up));
                weaponVisual = itemInGrip * grip;
                if (RuntimeHooks.GungnirGlow.IsSaber(weapon))
                    RuntimeHooks.GungnirGlow.Remember(weapon, weaponVisual, projection.M22);
            }
            else if (pistolHand)
            {
                // The right hand already carries recoil. Keep the muzzle,
                // trigger and fingers rigidly attached through both passes.
                Matrix grip = pistolSocket.Grip(sAnimationPose.RightHand,projection);
                rightView = sRight.GripSpace * grip;
                weaponVisual = pistolSocket.ItemToGrip * grip;
            }
            else
            {
                rightView = Sleeve(sRight,rightAnchor,1,sAnimationPose.RightHand);
                if (sWeapon != null && weapon != null)
                    weaponVisual = HeldItem(weapon,rightAnchor + sAnimationPose.RightHand.Translation,
                        new Vector3(-.18f,.13f,-1f),sAnimationPose.Weapon,WeaponVisualScale);
            }
            int now = Environment.TickCount;
            if (EnablePoseDiagnostics && unchecked(now - sLastPoseLogTick) > 1500)
            {
                sLastPoseLogTick = now;
                NativeGeometryProbe.Log(NativePoseDiagnostics.Describe(
                    avatar, weapon, staff, leftView, rightView, projection) +
                    " cameraStaffScale=" + StaffVisualScale +
                    " cameraWeaponScale=" + WeaponVisualScale +
                    " animation=" + sAnimationPose.State +
                    " visibility=" + sAnimationPose.Visibility.ToString(
                        System.Globalization.CultureInfo.InvariantCulture));
            }

            // RenderScene has already composed the backbuffer. A private depth
            // surface is populated first, then the SAME near/far projection is
            // used for colour. Scene/world depth is never sampled or copied, so
            // it cannot occlude the camera-near viewmodel. Depth testing remains
            // enabled for both passes: staff/weapon/hands occlude one another.
            RenderState render = device.RenderState;
            // Never switch color targets. XNA 3.1 discards the scene on rebind.
            sSavedViewport = viewport;
            CaptureStreams(device);
            sIndices = device.Indices;
            sDeclaration = device.VertexDeclaration;
            bool oldDepth = render.DepthBufferEnable;
            bool oldDepthWrite = render.DepthBufferWriteEnable;
            CompareFunction oldDepthFunc = render.DepthBufferFunction;
            bool oldBlend = render.AlphaBlendEnable;
            BlendFunction oldBlendFunction = render.BlendFunction;
            bool oldAlphaTest = render.AlphaTestEnable;
            bool oldScissor = render.ScissorTestEnable;
            Rectangle oldScissorRect = device.ScissorRectangle;
            Blend oldSourceBlend = render.SourceBlend;
            Blend oldDestBlend = render.DestinationBlend;
            CullMode oldCull = render.CullMode;
            FillMode oldFill = render.FillMode;
            ColorWriteChannels oldColorWrite = render.ColorWriteChannels;
            bool oldSeparateAlpha = render.SeparateAlphaBlendEnabled;
            bool oldStencil = render.StencilEnable;
            CompareFunction oldStencilFunc = render.StencilFunction;
            StencilOperation oldStencilFail = render.StencilFail;
            StencilOperation oldStencilDepthFail = render.StencilDepthBufferFail;
            StencilOperation oldStencilPass = render.StencilPass;
            int oldStencilRef = render.ReferenceStencil;
            int oldStencilMask = render.StencilMask;
            int oldStencilWriteMask = render.StencilWriteMask;
            bool oldTwoSidedStencil = render.TwoSidedStencilMode;
            CompareFunction oldCcwStencilFunc = render.CounterClockwiseStencilFunction;
            StencilOperation oldCcwStencilFail = render.CounterClockwiseStencilFail;
            StencilOperation oldCcwStencilDepthFail = render.CounterClockwiseStencilDepthBufferFail;
            StencilOperation oldCcwStencilPass = render.CounterClockwiseStencilPass;
            float oldDepthBias = render.DepthBias;
            float oldSlopeBias = render.SlopeScaleDepthBias;
            bool oldMultiSampleAA = render.MultiSampleAntiAlias;
            int oldMultiSampleMask = render.MultiSampleMask;
            int textureCount = Math.Max(1, Math.Min(16,
                device.GraphicsDeviceCapabilities.MaxSimultaneousTextures));
            if (sSavedTextures == null || sSavedTextures.Length < textureCount)
                sSavedTextures = new Texture[textureCount];
            for (int i = 0; i < textureCount; i++)
                sSavedTextures[i] = device.Textures[i];
            VertexShader oldVertexShader = device.VertexShader;
            PixelShader oldPixelShader = device.PixelShader;
            bool stateCaptured = false;
            try
            {
                stateCaptured = true;
                sSavedDepthBuffer = device.DepthStencilBuffer;
                EnsureDepthTarget(device);
                sTargetsActive = true;
                device.DepthStencilBuffer = sViewmodelDepthBuffer;
                SetColorPassState(render, device.ScissorRectangle, false);
                Viewport depthViewport = viewport;
                depthViewport.MinDepth = ViewmodelNearDepth;
                depthViewport.MaxDepth = ViewmodelFarDepth;
                device.Viewport = depthViewport;
                device.Clear(ClearOptions.DepthBuffer, Color.Black,
                    ViewmodelFarDepth, 0);
                DrawViewmodelGeometry(device, projection, staffVisual,
                    weaponVisual, leftView, rightView, staff, weapon,
                    sAnimationPose.Visibility);

                // The color pass tests against the same private Z surface.
                SetColorPassState(render, oldScissorRect, true);
                DrawViewmodelGeometry(device, projection, staffVisual,
                    weaponVisual, leftView, rightView, staff, weapon,
                    sAnimationPose.Visibility);
                if (swordHand && weapon != null && !avatar.Dead && avatar.NormalizedHitPoints > 0f &&
                    (!IsGungnir(weapon) || weapon.Visible))
                {
                    sWeapon.DrawCharge(weapon, weaponVisual, projection, sAnimationPose.Visibility,
                        groundGlow,groundTint);
                    if (sweepClock > 0f)
                        sWeapon.DrawSweep(weapon,itemInGrip,projection,swordMotion,
                            sAnimationPose.Visibility,sweepClock,contactTime,cut);
                }
            }
            finally
            {
                if (stateCaptured)
                {
                    RestoreDeviceState(device, render,
                        textureCount, oldDepth, oldDepthWrite, oldDepthFunc,
                        oldBlend, oldBlendFunction, oldAlphaTest, oldScissor,
                        oldScissorRect, oldSourceBlend, oldDestBlend, oldCull,
                        oldFill, oldColorWrite, oldSeparateAlpha, oldStencil,
                        oldStencilFunc, oldStencilFail, oldStencilDepthFail,
                        oldStencilPass, oldStencilRef, oldStencilMask,
                        oldStencilWriteMask, oldTwoSidedStencil,
                        oldCcwStencilFunc, oldCcwStencilFail,
                        oldCcwStencilDepthFail, oldCcwStencilPass,
                        oldDepthBias, oldSlopeBias, oldMultiSampleAA,
                        oldMultiSampleMask, oldVertexShader, oldPixelShader);
                }
            }
        }

        private static void SetColorPassState(RenderState render,
            Rectangle scissorRectangle, bool color)
        {
            render.DepthBufferEnable = true;
            render.DepthBufferWriteEnable = !color;
            render.DepthBufferFunction = CompareFunction.LessEqual;
            render.DepthBias = 0f;
            render.SlopeScaleDepthBias = 0f;
            render.StencilEnable = false;
            render.TwoSidedStencilMode = false;
            // The opaque equipment maps store material data in alpha.
            // Use the alpha channel only for viewmodel fade animations.
            render.AlphaBlendEnable = color && sViewmodelVisibility < .999f;
            render.BlendFunction = BlendFunction.Add;
            render.SourceBlend = Blend.SourceAlpha;
            render.DestinationBlend = Blend.InverseSourceAlpha;
            render.SeparateAlphaBlendEnabled = false;
            render.AlphaTestEnable = false;
            render.ScissorTestEnable = false;
            render.ColorWriteChannels = color ? ColorWriteChannels.All :
                ColorWriteChannels.None;
            render.CullMode = CullMode.None;
            render.FillMode = FillMode.Solid;
            render.MultiSampleAntiAlias = false;
            render.MultiSampleMask = -1;
        }

        private static void DrawViewmodelGeometry(GraphicsDevice device,
            Matrix projection, Matrix staffVisual, Matrix weaponVisual,
            Matrix leftView, Matrix rightView, Item staff, Item weapon,
            float visibility)
        {
            // Drawing order is irrelevant to visible depth; every part writes
            // the private depth in the prepass and tests it in the colour pass.
            if (sStaff != null && staff != null)
                sStaff.Draw(staffVisual, projection, visibility);
            // Item hides Gungnir during the native missile's flight.
            if (sWeapon != null && weapon != null && (!IsGungnir(weapon) || weapon.Visible))
                sWeapon.Draw(weaponVisual, projection, visibility);
            sLeft.Draw(leftView, projection, visibility, true, sAnimationPose.CastAmount,
                sStaff != null && staff != null);
            sRight.Draw(rightView, projection, visibility, true,
                pistolHand ? 1f : stroke.Reach, swordHand || pistolHand);
        }



        private static void CaptureStreams(GraphicsDevice device)
        {
            // Native arm/item submissions use stream zero only. XNA 3.1 has no
            // GetSource API, so preserve the incoming stream zero exactly and
            // avoid speculative reads of unused stream slots.
            sStreamBuffers = new VertexBuffer[1];
            sStreamOffsets = new int[1];
            sStreamStrides = new int[1];
            sStreamCount = 1;
            sStreamBuffers[0] = device.Vertices[0].VertexBuffer;
            sStreamOffsets[0] = device.Vertices[0].OffsetInBytes;
            sStreamStrides[0] = device.Vertices[0].VertexStride;
        }

        private static void EnsureDepthTarget(GraphicsDevice device)
        {
            RenderTarget2D target = device.GetRenderTarget(0) as RenderTarget2D;
            PresentationParameters pp = device.PresentationParameters;
            int width = target != null ? target.Width : pp.BackBufferWidth;
            int height = target != null ? target.Height : pp.BackBufferHeight;
            MultiSampleType samples = target != null ? target.MultiSampleType : pp.MultiSampleType;
            int quality = target != null ? target.MultiSampleQuality : pp.MultiSampleQuality;
            DepthStencilBuffer saved = device.DepthStencilBuffer;
            DepthFormat format = saved == null ? DepthFormat.Depth24Stencil8 : saved.Format;
            if (sViewmodelDepthBuffer != null && !sViewmodelDepthBuffer.IsDisposed &&
                !sViewmodelDepthBuffer.IsContentLost &&
                sViewmodelDepthBuffer.Width == width &&
                sViewmodelDepthBuffer.Height == height &&
                sViewmodelDepthBuffer.Format == format &&
                sViewmodelDepthBuffer.MultiSampleType == samples &&
                sViewmodelDepthBuffer.MultiSampleQuality == quality &&
                Object.ReferenceEquals(sViewmodelDepthBuffer.GraphicsDevice, device))
                return;
            ReleaseDepthTarget();
            sViewmodelDepthBuffer = new DepthStencilBuffer(device, width,
                height, format, samples, quality);
            sDepthTargetOwned = true;
        }

        private static void DisableDepth(string reason)
        {
            // Unavailable foreground depth. Retry after one second.
            sDepthDisabled = true;
            sDepthBlockedUntilTick = unchecked(Environment.TickCount +
                (int)DepthRetryMilliseconds);
            sNextAttemptTick = sDepthBlockedUntilTick;
            sLastError = reason;
            ReleasePrepared();
            NativeGeometryProbe.Log("NATIVE DEPTH BLOCKED: " + reason);
        }

        private static void RestoreDeviceState(GraphicsDevice device,
            RenderState render,
            int textureCount, bool depth, bool depthWrite,
            CompareFunction depthFunction, bool blend, BlendFunction blendFunction,
            bool alphaTest, bool scissor, Rectangle scissorRect,
            Blend sourceBlend, Blend destBlend, CullMode cull, FillMode fill,
            ColorWriteChannels colorWrite, bool separateAlpha, bool stencil,
            CompareFunction stencilFunction, StencilOperation stencilFail,
            StencilOperation stencilDepthFail, StencilOperation stencilPass,
            int stencilReference, int stencilMask, int stencilWriteMask,
            bool twoSidedStencil, CompareFunction ccwStencilFunction,
            StencilOperation ccwStencilFail, StencilOperation ccwStencilDepthFail,
            StencilOperation ccwStencilPass, float depthBias, float slopeBias,
            bool multiSampleAA, int multiSampleMask, VertexShader vertexShader,
            PixelShader pixelShader)
        {
            Exception firstError = null;
            TryRestore(delegate { device.VertexShader = vertexShader; }, ref firstError);
            TryRestore(delegate { device.PixelShader = pixelShader; }, ref firstError);
            TryRestore(delegate { device.DepthStencilBuffer = sSavedDepthBuffer; },
                ref firstError);
            sSavedDepthBuffer = null;
            TryRestore(delegate { device.Viewport = sSavedViewport; }, ref firstError);
            TryRestore(delegate { device.ScissorRectangle = scissorRect; }, ref firstError);
            TryRestore(delegate { render.DepthBufferEnable = depth; }, ref firstError);
            TryRestore(delegate { render.DepthBufferWriteEnable = depthWrite; }, ref firstError);
            TryRestore(delegate { render.DepthBufferFunction = depthFunction; }, ref firstError);
            TryRestore(delegate { render.DepthBias = depthBias; }, ref firstError);
            TryRestore(delegate { render.SlopeScaleDepthBias = slopeBias; }, ref firstError);
            TryRestore(delegate { render.AlphaBlendEnable = blend; }, ref firstError);
            TryRestore(delegate { render.BlendFunction = blendFunction; }, ref firstError);
            TryRestore(delegate { render.SourceBlend = sourceBlend; }, ref firstError);
            TryRestore(delegate { render.DestinationBlend = destBlend; }, ref firstError);
            TryRestore(delegate { render.SeparateAlphaBlendEnabled = separateAlpha; }, ref firstError);
            TryRestore(delegate { render.AlphaTestEnable = alphaTest; }, ref firstError);
            TryRestore(delegate { render.ScissorTestEnable = scissor; }, ref firstError);
            TryRestore(delegate { render.CullMode = cull; }, ref firstError);
            TryRestore(delegate { render.FillMode = fill; }, ref firstError);
            TryRestore(delegate { render.ColorWriteChannels = colorWrite; }, ref firstError);
            TryRestore(delegate { render.StencilEnable = stencil; }, ref firstError);
            TryRestore(delegate { render.StencilFunction = stencilFunction; }, ref firstError);
            TryRestore(delegate { render.StencilFail = stencilFail; }, ref firstError);
            TryRestore(delegate { render.StencilDepthBufferFail = stencilDepthFail; }, ref firstError);
            TryRestore(delegate { render.StencilPass = stencilPass; }, ref firstError);
            TryRestore(delegate { render.ReferenceStencil = stencilReference; }, ref firstError);
            TryRestore(delegate { render.StencilMask = stencilMask; }, ref firstError);
            TryRestore(delegate { render.StencilWriteMask = stencilWriteMask; }, ref firstError);
            TryRestore(delegate { render.TwoSidedStencilMode = twoSidedStencil; }, ref firstError);
            TryRestore(delegate { render.CounterClockwiseStencilFunction = ccwStencilFunction; }, ref firstError);
            TryRestore(delegate { render.CounterClockwiseStencilFail = ccwStencilFail; }, ref firstError);
            TryRestore(delegate { render.CounterClockwiseStencilDepthBufferFail = ccwStencilDepthFail; }, ref firstError);
            TryRestore(delegate { render.CounterClockwiseStencilPass = ccwStencilPass; }, ref firstError);
            TryRestore(delegate { render.MultiSampleAntiAlias = multiSampleAA; }, ref firstError);
            TryRestore(delegate { render.MultiSampleMask = multiSampleMask; }, ref firstError);
            for (int i = 0; i < textureCount; i++)
            {
                int slot = i;
                TryRestore(delegate { device.Textures[slot] = sSavedTextures[slot]; }, ref firstError);
            }
            TryRestore(delegate { device.Indices = sIndices; }, ref firstError);
            TryRestore(delegate { device.VertexDeclaration = sDeclaration; }, ref firstError);
            for (int i = 0; i < sStreamCount; i++)
            {
                int slot = i;
                TryRestore(delegate { device.Vertices[slot].SetSource(
                    sStreamBuffers[slot], sStreamOffsets[slot], sStreamStrides[slot]); },
                    ref firstError);
            }
            sTargetsActive = false;
            if (firstError != null)
            {
                NativeGeometryProbe.Log("Device state restore failed:\n" +
                    firstError.ToString());
                Fail("Device state restore failed: " + firstError.GetType().Name +
                    ": " + firstError.Message);
            }
        }



        private delegate void RestoreOperation();
        private static void TryRestore(RestoreOperation operation,
            ref Exception firstError)
        {
            try { operation(); }
            catch (Exception error) { if (firstError == null) firstError = error; }
        }

        private static void ReleaseDepthTarget()
        {
            DepthStencilBuffer depth = sViewmodelDepthBuffer;
            sViewmodelDepthBuffer = null;
            sDepthTargetOwned = false;
            sTargetsActive = false;
            if (depth != null && sDevice != null && !sDevice.IsDisposed &&
                Object.ReferenceEquals(sDevice.DepthStencilBuffer, depth))
                sDevice.DepthStencilBuffer = sSavedDepthBuffer;
            DisposeSafely(depth, "viewmodel depth buffer");
        }

        private static void Fail(string reason)
        {
            sReady = false;
            sAttempted = false;
            sNextAttemptTick = unchecked(Environment.TickCount +
                (int)DepthRetryMilliseconds);
            sLastError = reason;
            NativeGeometryProbe.Log("NATIVE BLOCKED: " + reason);
            ReleasePrepared();
            sAnimation.Reset();
            sAnimationPose = sAnimation.Pose;
            sViewmodelVisibility = 1f;
            sViewmodelHidden = false;
            ResetAnimationSample();
        }

        private static void DisposeSafely(IDisposable resource, string name)
        {
            if (resource == null) return;
            try { resource.Dispose(); }
            catch (Exception error)
            {
                NativeGeometryProbe.Log("Dispose failed for " + name + ": " +
                    error.GetType().Name + ": " + error.Message);
            }
        }

        private static void ReleasePrepared()
        {
            sReady = false;
            ReleaseDepthTarget();
            NativeArmSubsetTrial left = sLeft;
            NativeArmSubsetTrial right = sRight;
            NativeStaffTrial staff = sStaff;
            NativeStaffTrial weapon = sWeapon;
            sLeft = null;
            sRight = null;
            timedClip = null;
            spellCutClip = null;
            recoilStart = null;
            lock (tipLock) { tipOwner = null; tipItem = null; }
            sStaff = null;
            sWeapon = null;
            sPreparedStaffItem = null;
            sPreparedWeaponItem = null;
            DisposeSafely(left, "left arm subset");
            DisposeSafely(right, "right arm subset");
            DisposeSafely(staff, "staff viewmodel");
            DisposeSafely(weapon, "weapon viewmodel");
        }

        // Render thread only; called when exiting FPS/game or before device
        // reset by an explicit integrator. Original game objects are not owned.
        public static void Reset()
        {
            ProbeOnly = DefaultProbeOnly;
            ReleasePrepared();
            sAvatar = null;
            sDevice = null;
            sCamera = null;
            sDataChannel = DataChannel.None;
            sAvatarModel = null;
            sItemModel = null;
            sWeaponModel = null;
            sDepthDisabled = false;
            sDepthBlockedUntilTick = 0;
            sAttempted = false;
            sNextAttemptTick = 0;
            sLastPoseLogTick = 0;
            sLastError = null;
            sAnimation.Reset();
            sAnimationPose = sAnimation.Pose;
            sViewmodelVisibility = 1f;
            sViewmodelHidden = false;
            ResetAnimationSample();
            NativeGeometryProbe.Reset();
        }
    }
}
