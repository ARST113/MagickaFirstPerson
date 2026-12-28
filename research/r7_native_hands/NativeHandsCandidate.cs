// ISOLATED EXPERIMENT; not a production replacement and not auto-installed.
// Direct render-thread hook target:
//   call FirstPersonMod.Research.Hands.NativeHandsCandidate.Draw(object game)
// immediately after RenderManager.RenderScene in Magicka.Game.Draw.
//
// Uses only ORIGINAL living Avatar.Model/AnimationController and equipped
// Item.Model. Never creates or substitutes stylized/flat limb geometry.
// Its single-source direct hook relies on existing RuntimeHooks.sAvatar,
// inspected read-only through NativeGeometryProbe.TryResolve.
using System;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.Items;
using MagickaFirstPerson;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
        public static bool ProbeOnly = false;
#else
        public static bool ProbeOnly = true;
#endif
        public static bool RenderEnabled = true;
        public static bool RequireEquippedStaff = false;

        // Calibrated only to the confirmed 28-bone space wizard from the
        // isolated 2026-11-10 native readback. Actual attachment midpoint
        // is computed every draw; no hard-coded source-world coordinates.
        public static float ViewmodelYawRadians = 0f;
        public static Vector3 ViewmodelOffset = new Vector3(0f, -0.55f, -1.15f);
        public static float ViewmodelFovRadians = MathHelper.ToRadians(72f);
        public static float MinArmVertexWeight = 0.55f;
        // SOURCE-PRESERVING CAMERA TUNING ONLY. From stage_anchor live frame:
        // full-scale original staff wings occluded center screen at x450..650.
        // Target 30% smaller gold staff head and move left hand+staff together,
        // leaving the original grip pivot in the same visual coordinate.
        // NOTE: Requires a separate live screenshot before production use.
        public static Vector3 LeftRigOffset = new Vector3(-0.18f, -0.06f, -0.06f);
        public static Vector3 RightRigOffset = new Vector3(0.12f, -0.08f, -0.06f);
        public static float StaffVisualScale = 0.70f;
        public static float WeaponVisualScale = 0.83f;

        private static Avatar sAvatar;
        private static GraphicsDevice sDevice;
        private static SkinnedModel sAvatarModel;
        private static Model sItemModel;
        private static Model sWeaponModel;
        private static bool sAttempted;
        private static bool sReady;
        private static string sLastError;
        private static NativeArmSubsetTrial sLeft;
        private static NativeArmSubsetTrial sRight;
        private static NativeStaffTrial sStaff;
        private static NativeStaffTrial sWeapon;
        private static int sLastPoseLogTick;

        public static string LastError { get { return sLastError; } }
        public static bool Ready { get { return sReady; } }

        public static void Draw(object game)
        {
            try
            {
                // F9 controls only the isolated viewmodel. F8 or dead avatars
                // must not leave stale trial GPU resources on the next scene.
                if (!RuntimeHooks.HandsEnabled || !RuntimeHooks.RenderActive)
                {
                    if (sAvatar != null || sReady) Reset();
                    return;
                }
                // A first probe should never draw without explicit opt-in.
                // Probe logs original bone names, buffer format, readback and
                // genuine Item.Model shader type once per avatar/model change.
                NativeGeometryProbe.OnRender(game);
                if (ProbeOnly || !RenderEnabled) return;
                Avatar avatar;
                GraphicsDevice device;
                string reason;
                if (!NativeGeometryProbe.TryResolve(game, out avatar, out device,
                    out reason))
                    return;
                Draw(avatar, device);
            }
            catch (Exception error)
            {
                // Game stability wins over incomplete first-person hands.
                sReady = false;
                sLastError = "Unexpected native candidate failure: " +
                    error.GetType().Name + ": " + error.Message;
                NativeGeometryProbe.Log(sLastError);
                ProbeOnly = true;
            }
        }

        // Integration alternative if the prime already has the real local
        // avatar and graphics device. Must be called on render thread.
        public static void Draw(Avatar avatar, GraphicsDevice device)
        {
            if (ProbeOnly || !RenderEnabled || avatar == null || device == null ||
                device.IsDisposed || avatar.Dead || avatar.Model == null)
                return;
            Item staffItem = NativeGeometryProbe.StaffItem(avatar);
            Item weaponItem = NativeGeometryProbe.EquippedItem(avatar, 0);
            // Native Character.Update only animates and updates equipment
            // while attached and not thrown/detached for an action. Never
            // invent a hand-held pose for an item that has left its socket.
            if (staffItem != null &&
                (!staffItem.Attached || staffItem.AnimationDetached))
                staffItem = null;
            if (weaponItem != null &&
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
            }
            if (!sAttempted) Prepare(avatar, device, weaponItem, staffItem);
            if (!sReady || sLeft == null || sRight == null) return;
            RenderNative(avatar, device, weaponItem, staffItem);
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
                if (!NativeArmSubsetTrial.TryCreate(avatar, device, leftNames,
                    MinArmVertexWeight, out sLeft, out reason))
                {
                    Fail("Left original arm vertices: " + reason);
                    return;
                }
                if (!NativeArmSubsetTrial.TryCreate(avatar, device, rightNames,
                    MinArmVertexWeight, out sRight, out reason))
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
                sReady = true;
                NativeGeometryProbe.Log("PREPARED ORIGINAL viewmodel leftTriangles=" +
                    sLeft.TriangleCount + " rightTriangles=" +
                    sRight.TriangleCount + " weapon=" + (sWeapon != null) +
                    " staff=" + (sStaff != null) +
                    "; on-screen pose/material NOT YET VERIFIED");
            }
            catch (Exception error)
            {
                Fail("Prepare exception: " + error.GetType().Name + ": " +
                    error.Message);
                ReleasePrepared();
            }
        }

        private static void RenderNative(Avatar avatar, GraphicsDevice device,
            Item weapon, Item staff)
        {
            Viewport viewport = device.Viewport;
            if (viewport.Width < 320 || viewport.Height < 240) return;

            // Avatar skin matrices already contain the actor's world pose.
            // XNA row-vector math: skin * Inverse(actorWorld) * viewmodelRoot.
            // Never modify Avatar, CharacterBody, animation or live Item.
            Matrix actorWorld = avatar.GetOrientation();
            float determinant = actorWorld.Determinant();
            if (float.IsNaN(determinant) || float.IsInfinity(determinant) ||
                Math.Abs(determinant) < 0.00001f)
            {
                Fail("Invalid original world transform (noninvertible)");
                ProbeOnly = true;
                return;
            }
            Matrix worldToOverlay;
            string placementFailure;
            if (!NativeViewmodelAnchor.TryBuild(actorWorld,
                avatar.GetLeftAttachOrientation().Translation,
                avatar.GetRightAttachOrientation().Translation,
                ViewmodelOffset, ViewmodelYawRadians,
                out worldToOverlay, out placementFailure))
            {
                Fail("Invalid camera attachment pose: " + placementFailure);
                ProbeOnly = true;
                return;
            }
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(
                ViewmodelFovRadians, (float)viewport.Width / viewport.Height,
                0.025f, 20f);
            Matrix leftView = NativeViewmodelAnchor.ShiftRig(
                worldToOverlay, LeftRigOffset);
            Matrix rightView = NativeViewmodelAnchor.ShiftRig(
                worldToOverlay, RightRigOffset);

            // Report actual screen-space hand attachment positions from live
            // animated bones; no hand, arm or item transform is changed here.
            int now = Environment.TickCount;
            if (unchecked(now - sLastPoseLogTick) > 1500)
            {
                sLastPoseLogTick = now;
                NativeGeometryProbe.Log(NativePoseDiagnostics.Describe(
                    avatar, weapon, staff, leftView, rightView, projection) +
                    " cameraStaffScale=" + StaffVisualScale +
                    " cameraWeaponScale=" + WeaponVisualScale);
            }

            // This method never switches render targets. The hook must occur
            // after original RenderScene has composed the backbuffer.
            // Depth test/write is disabled for this isolated calibration.
            // Real staff/hand inter-occlusion still needs an isolated depth pass.
            RenderState render = device.RenderState;
            bool oldDepth = render.DepthBufferEnable;
            bool oldDepthWrite = render.DepthBufferWriteEnable;
            CompareFunction oldDepthFunc = render.DepthBufferFunction;
            bool oldBlend = render.AlphaBlendEnable;
            bool oldAlphaTest = render.AlphaTestEnable;
            bool oldScissor = render.ScissorTestEnable;
            Blend oldSourceBlend = render.SourceBlend;
            Blend oldDestBlend = render.DestinationBlend;
            CullMode oldCull = render.CullMode;
            FillMode oldFill = render.FillMode;
            ColorWriteChannels oldColorWrite = render.ColorWriteChannels;
            Texture oldTexture0 = device.Textures[0];
            Texture oldTexture1 = device.Textures[1];
            VertexDeclaration oldDeclaration = device.VertexDeclaration;
            IndexBuffer oldIndices = device.Indices;
            VertexBuffer oldVertexBuffer = null;
            int oldStreamOffset = 0;
            int oldStride = 0;
            // XNA 3.1 VertexStream exposes read-only properties (VertexBuffer,
            // OffsetInBytes, VertexStride); it has NO GetSource(out,...) API.
            oldVertexBuffer = device.Vertices[0].VertexBuffer;
            oldStreamOffset = device.Vertices[0].OffsetInBytes;
            oldStride = device.Vertices[0].VertexStride;
            try
            {
                render.DepthBufferEnable = false;
                render.DepthBufferWriteEnable = false;
                render.AlphaBlendEnable = true;
                render.AlphaTestEnable = false;
                render.ScissorTestEnable = false;
                render.ColorWriteChannels = ColorWriteChannels.All;
                render.SourceBlend = Blend.SourceAlpha;
                render.DestinationBlend = Blend.InverseSourceAlpha;
                render.CullMode = CullMode.None;
                render.FillMode = FillMode.Solid;

                // Draw native staff BEFORE hands so its grip can remain in
                // front; proper mutual occlusion is pending depth-pass QA.
                if (sStaff != null && staff != null)
                    sStaff.Draw(NativeViewmodelAnchor.EquipVisual(
                        staff.Transform, leftView, StaffVisualScale), projection);
                if (sWeapon != null && weapon != null)
                    sWeapon.Draw(NativeViewmodelAnchor.EquipVisual(
                        weapon.Transform, rightView, WeaponVisualScale), projection);
                sLeft.Draw(leftView, projection);
                sRight.Draw(rightView, projection);
            }
            finally
            {
                try
                {
                    render.DepthBufferEnable = oldDepth;
                    render.DepthBufferWriteEnable = oldDepthWrite;
                    render.DepthBufferFunction = oldDepthFunc;
                    render.AlphaBlendEnable = oldBlend;
                    render.AlphaTestEnable = oldAlphaTest;
                    render.ScissorTestEnable = oldScissor;
                    render.SourceBlend = oldSourceBlend;
                    render.DestinationBlend = oldDestBlend;
                    render.CullMode = oldCull;
                    render.FillMode = oldFill;
                    render.ColorWriteChannels = oldColorWrite;
                    device.Textures[0] = oldTexture0;
                    device.Textures[1] = oldTexture1;
                    device.Indices = oldIndices;
                    device.VertexDeclaration = oldDeclaration;
                    device.Vertices[0].SetSource(oldVertexBuffer, oldStreamOffset,
                        oldStride);
                }
                catch (Exception error)
                {
                    NativeGeometryProbe.Log("Device state restore FAILED: " +
                        error.GetType().Name + ": " + error.Message);
                    ProbeOnly = true;
                }
            }
        }

        private static void Fail(string reason)
        {
            sReady = false;
            sLastError = reason;
            NativeGeometryProbe.Log("NATIVE BLOCKED: " + reason);
        }

        private static void ReleasePrepared()
        {
            sReady = false;
            if (sLeft != null) { sLeft.Dispose(); sLeft = null; }
            if (sRight != null) { sRight.Dispose(); sRight = null; }
            if (sStaff != null) { sStaff.Dispose(); sStaff = null; }
            if (sWeapon != null) { sWeapon.Dispose(); sWeapon = null; }
        }

        // Render thread only; called when exiting FPS/game or before device
        // reset by an explicit integrator. Original game objects are not owned.
        public static void Reset()
        {
            ReleasePrepared();
            sAvatar = null;
            sDevice = null;
            sAvatarModel = null;
            sItemModel = null;
            sWeaponModel = null;
            sAttempted = false;
            sLastPoseLogTick = 0;
            sLastError = null;
            NativeGeometryProbe.Reset();
        }
    }
}
