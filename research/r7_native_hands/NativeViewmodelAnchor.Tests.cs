using System;
using FirstPersonMod.Research.Hands;
using Microsoft.Xna.Framework;

internal static class NativeViewmodelAnchorTests
{
    private static int count;
    private static void Require(bool ok, string explanation)
    {
        count++;
        if (!ok) throw new Exception("FAIL " + count + ": " + explanation);
    }

    public static int Main()
    {
        try
        {
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(
                MathHelper.ToRadians(72f), 16f/9f, 0.025f, 20f);
            Matrix root = Matrix.CreateTranslation(7f, 0f, 15f);
            Vector3 left = new Vector3(7.9f, 1f, 22f);
            Vector3 right = new Vector3(9.1f, 1f, 22f);
            Matrix view;
            string reason;
            bool ok = NativeViewmodelAnchor.TryBuild(
                root, left, right, new Vector3(0f,-0.55f,-1.15f),
                0f, out view, out reason);
            Require(ok, "Realistic offset transform exists: " + reason);
            Vector3 lp = NativePoseDiagnostics.ProjectWorld(left,view,projection);
            Vector3 rp = NativePoseDiagnostics.ProjectWorld(right,view,projection);
            Require(NativePoseDiagnostics.IsInsideFrustum(lp), "left native hand inside camera");
            Require(NativePoseDiagnostics.IsInsideFrustum(rp), "right native hand inside camera");
            Require(lp.X < -0.3f && rp.X > 0.3f, "native left and right separated");
            Require(lp.Y < -0.3f && rp.Y < -0.3f, "both hands near bottom");
            Require(Math.Abs((lp.X + rp.X)/2f)<0.02f, "rig anchored symmetrically");
            Matrix leftShift = NativeViewmodelAnchor.ShiftRig(view,
                new Vector3(-0.18f,-0.06f,-0.06f));
            Matrix rightShift = NativeViewmodelAnchor.ShiftRig(view,
                new Vector3(0.12f,-0.08f,-0.06f));
            Vector3 leftNew = NativePoseDiagnostics.ProjectWorld(left,leftShift,projection);
            Vector3 rightNew = NativePoseDiagnostics.ProjectWorld(right,rightShift,projection);
            Require(leftNew.X < lp.X && rightNew.X > rp.X,
                "native forearm sockets move away from reticle");
            Require(leftNew.Y < lp.Y && rightNew.Y < rp.Y,
                "native hand sockets lowered in screen");
            Matrix staffWorld = Matrix.CreateTranslation(left);
            Matrix scaledStaff = NativeViewmodelAnchor.EquipVisual(
                staffWorld,leftShift,0.70f);
            Vector3 staffSocket = Vector3.Transform(Vector3.Zero,scaledStaff);
            Vector3 expectedSocket = Vector3.Transform(left,leftShift);
            Require(Vector3.Distance(staffSocket,expectedSocket)<0.0001f,
                "native staff grip origin preserved after scale");
            Matrix gunWorld = Matrix.CreateTranslation(right);
            Matrix scaledGun = NativeViewmodelAnchor.EquipVisual(
                gunWorld,rightShift,0.83f);
            Require(Vector3.Distance(Vector3.Transform(Vector3.Zero,scaledGun),
                Vector3.Transform(right,rightShift))<0.0001f,
                "native weapon grip origin preserved after scale");
            try
            {
                NativeViewmodelAnchor.EquipVisual(Matrix.Identity,Matrix.Identity,0.1f);
                throw new Exception("invalid staff scale accepted");
            }
            catch (ArgumentOutOfRangeException)
            {
                Require(true,"implausible visual scale rejected");
            }
            Matrix view2;
            ok = NativeViewmodelAnchor.TryBuild(Matrix.Identity,
                Vector3.Zero, Vector3.Zero,
                new Vector3(0f,-0.55f,-1.15f),0f,out view2,out reason);
            Require(!ok,"same hand attachment rejected");
            ok = NativeViewmodelAnchor.TryBuild(Matrix.CreateScale(0f),
                left,right, Vector3.Zero,0f,out view2,out reason);
            Require(!ok,"singular actor transform rejected");
            ok = NativeViewmodelAnchor.TryBuild(root,left,right,
                new Vector3(float.NaN,0f,-1f),0f,out view2,out reason);
            Require(!ok,"nonfinite midpoint rejected");

            Vector3 cameraPosition = new Vector3(11f, 4f, -8f);
            Vector3 cameraTarget = cameraPosition + new Vector3(0.61f, -0.24f, 0.76f);
            Matrix cameraView = Matrix.CreateLookAt(cameraPosition,
                cameraTarget, Vector3.Up);
            Vector3 worldLeft = new Vector3(8.4f, 1.3f, 13.2f);
            Vector3 worldRight = new Vector3(9.7f, 1.1f, 12.6f);
            Vector3 midpointWorld = (worldLeft + worldRight) * 0.5f;
            Vector3 expectedMidpoint = new Vector3(0f, -0.55f, -1.15f);
            Matrix cameraRig;
            ok = NativeViewmodelAnchor.TryBuildFromCamera(cameraView,
                worldLeft, worldRight, expectedMidpoint, 0f,
                out cameraRig, out reason);
            Require(ok, "real camera-view rig exists: " + reason);
            Vector3 midpointCamera = Vector3.Transform(midpointWorld, cameraRig);
            Require(Vector3.Distance(midpointCamera, expectedMidpoint) < 0.0001f,
                "camera-space midpoint ignores actor-world orientation");
            Vector3 leftNdc = NativePoseDiagnostics.ProjectWorld(worldLeft,
                cameraRig, projection);
            Vector3 rightNdc = NativePoseDiagnostics.ProjectWorld(worldRight,
                cameraRig, projection);
            Require(NativePoseDiagnostics.IsInsideFrustum(leftNdc) &&
                NativePoseDiagnostics.IsInsideFrustum(rightNdc),
                "camera yaw/pitch/position hands remain in frustum");
            Require(Math.Abs(leftNdc.X - rightNdc.X) > 0.5f,
                "real camera yaw/pitch keeps native hands separated LEFT=" +
                    leftNdc + " RIGHT=" + rightNdc);
            Require(Math.Abs(cameraRig.M11-cameraView.M11)<0.0001f &&
                Math.Abs(cameraRig.M12-cameraView.M12)<0.0001f &&
                Math.Abs(cameraRig.M13-cameraView.M13)<0.0001f &&
                Math.Abs(cameraRig.M21-cameraView.M21)<0.0001f &&
                Math.Abs(cameraRig.M22-cameraView.M22)<0.0001f &&
                Math.Abs(cameraRig.M23-cameraView.M23)<0.0001f &&
                Math.Abs(cameraRig.M31-cameraView.M31)<0.0001f &&
                Math.Abs(cameraRig.M32-cameraView.M32)<0.0001f &&
                Math.Abs(cameraRig.M33-cameraView.M33)<0.0001f,
                "camera-space anchor preserves real camera rotation basis");
            ok = NativeViewmodelAnchor.TryBuildFromCamera(Matrix.CreateScale(0f),
                worldLeft, worldRight, expectedMidpoint, 0f,
                out cameraRig, out reason);
            Require(!ok, "singular real camera-view rejected");
            ok = NativeViewmodelAnchor.TryBuildFromCamera(cameraView,
                worldLeft, worldRight, new Vector3(0f, float.NaN, -1f), 0f,
                out cameraRig, out reason);
            Require(!ok, "nonfinite camera-space offset rejected");
            ok = NativeViewmodelAnchor.TryBuildFromCamera(cameraView,
                worldLeft, worldRight, expectedMidpoint, float.PositiveInfinity,
                out cameraRig, out reason);
            Require(!ok && cameraRig == Matrix.Identity,
                "nonfinite camera yaw rejected with identity fallback");
            ok = NativeViewmodelAnchor.TryBuildFromCamera(cameraView,
                new Vector3(float.NegativeInfinity, 1f, 2f), worldRight,
                expectedMidpoint, 0f, out cameraRig, out reason);
            Require(!ok && cameraRig == Matrix.Identity,
                "nonfinite camera-space hand rejected");
            ok = NativeViewmodelAnchor.TryBuildFromCamera(cameraView,
                worldLeft, worldRight, expectedMidpoint, 0f,
                out cameraRig, out reason);
            Require(ok, "valid camera rig restored for translation contract");
            Vector3 cameraMidpoint = Vector3.Transform(midpointWorld, cameraView);
            Vector3 expectedLeftCamera = expectedMidpoint +
                Vector3.Transform(worldLeft, cameraView) - cameraMidpoint;
            Require(Vector3.Distance(Vector3.Transform(worldLeft, cameraRig),
                expectedLeftCamera) < 0.0001f,
                "camera translation preserves the native hand offset");

            const float nearPlane = 0.025f;
            const float farPlane = 20f;
            Matrix depthProjection;
            float minDepth, maxDepth;
            Require(NativeViewmodelAnchor.TryBuildViewmodelProjection(
                MathHelper.ToRadians(72f), 16f / 9f, nearPlane, farPlane,
                out depthProjection, out reason),
                "valid viewmodel projection exists: " + reason);
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                float.NaN, 16f / 9f, nearPlane, farPlane,
                out depthProjection, out reason) &&
                depthProjection == Matrix.Identity && reason != null,
                "nonfinite projection FOV rejected with identity fallback");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                MathHelper.ToRadians(72f), float.PositiveInfinity,
                nearPlane, farPlane, out depthProjection, out reason),
                "nonfinite projection aspect rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                MathHelper.ToRadians(72f), 16f / 9f, 0f, farPlane,
                out depthProjection, out reason),
                "zero projection near plane rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                MathHelper.ToRadians(72f), 16f / 9f, farPlane, farPlane,
                out depthProjection, out reason),
                "equal projection near/far planes rejected");
            Require(NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                nearPlane, farPlane, out minDepth, out maxDepth, out reason) &&
                minDepth == 0f && maxDepth == 1f && reason == null,
                "valid viewport depth range is [0,1]");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                float.NegativeInfinity, farPlane, out minDepth, out maxDepth,
                out reason) && minDepth == 0f && maxDepth == 1f && reason != null,
                "invalid viewport near plane fails closed to [0,1]");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                nearPlane, float.NaN, out minDepth, out maxDepth, out reason) &&
                minDepth == 0f && maxDepth == 1f,
                "nonfinite viewport far plane rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                farPlane, nearPlane, out minDepth, out maxDepth, out reason),
                "reversed viewport near/far planes rejected");

            depthProjection = Matrix.CreatePerspectiveFieldOfView(
                MathHelper.ToRadians(72f), 16f / 9f, nearPlane, farPlane);
            Vector4 nearClip = Vector4.Transform(
                new Vector4(0f, 0f, -nearPlane, 1f), depthProjection);
            Vector4 middleClip = Vector4.Transform(
                new Vector4(0f, 0f, -1f, 1f), depthProjection);
            Vector4 farClip = Vector4.Transform(
                new Vector4(0f, 0f, -farPlane, 1f), depthProjection);
            Require(nearClip.W > 0f && middleClip.W > 0f && farClip.W > 0f,
                "XNA 3.1 visible right-handed camera points have positive clip W");
            float nearDepth = NativeViewmodelAnchor.ToViewmodelDepth(
                nearClip.Z, nearClip.W);
            float middleDepth = NativeViewmodelAnchor.ToViewmodelDepth(
                middleClip.Z, middleClip.W);
            float farDepth = NativeViewmodelAnchor.ToViewmodelDepth(
                farClip.Z, farClip.W);
            Require(Math.Abs(nearDepth) < 0.0001f &&
                Math.Abs(farDepth - 1f) < 0.0001f,
                "XNA 3.1 near/far planes map to viewport depth 0/1");
            Require(nearDepth < middleDepth && middleDepth < farDepth,
                "viewmodel depth increases toward the far plane");
            Require(Math.Abs(NativeViewmodelAnchor.ToViewmodelDepth(
                0.25f, 1f) - 0.25f) < 0.000001f,
                "depth mapping is Z/W without an OpenGL offset");
            Require(float.IsNaN(NativeViewmodelAnchor.ToViewmodelDepth(
                float.NaN, 1f)) &&
                float.IsNaN(NativeViewmodelAnchor.ToViewmodelDepth(
                0f, float.PositiveInfinity)) &&
                float.IsNaN(NativeViewmodelAnchor.ToViewmodelDepth(0f, 0f)) &&
                float.IsNaN(NativeViewmodelAnchor.ToViewmodelDepth(0f, -1f)),
                "nonfinite, zero and behind-camera clip depth rejected");
            Console.WriteLine("PASS real native hand anchor camera placement scenarios="+count+
                " LEFT="+lp+" RIGHT="+rp);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.ToString());
            return 1;
        }
    }
}
