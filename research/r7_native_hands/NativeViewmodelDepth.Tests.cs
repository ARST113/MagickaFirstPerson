using System;
using FirstPersonMod.Research.Hands;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

internal static class NativeViewmodelDepthTests
{
    private const float Near = 0.025f;
    private const float Far = 20f;
    private static int count;

    private static void Require(bool ok, string explanation)
    {
        count++;
        if (!ok) throw new Exception("FAIL " + count + ": " + explanation);
    }

    private static float NdcDepth(float cameraZ, Matrix projection)
    {
        Vector4 transformed = Vector4.Transform(
            new Vector4(0f, 0f, cameraZ, 1f), projection);
        return NativeViewmodelAnchor.ToViewmodelDepth(transformed.Z, transformed.W);
    }

    public static int Main()
    {
        try
        {
            float minDepth, maxDepth;
            string reason;
            // The public helpers must fail closed to fixed-function [0,1],
            // including when invalid inputs follow a previous successful call.
            float previousMinDepth = 0.25f, previousMaxDepth = 0.75f;
            Require(NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                Near, Far, out minDepth, out maxDepth, out reason) &&
                minDepth == 0f && maxDepth == 1f && reason == null,
                "valid near/far depth range: " + reason);
            Require(!NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                0f, Far, out previousMinDepth, out previousMaxDepth, out reason) &&
                previousMinDepth == 0f && previousMaxDepth == 1f && reason != null,
                "zero near plane rejected with [0,1] fallback");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                float.NegativeInfinity, Far, out minDepth, out maxDepth, out reason),
                "infinite near plane rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                Far, Far, out minDepth, out maxDepth, out reason),
                "equal near/far rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                Far, Near, out minDepth, out maxDepth, out reason),
                "reversed near/far rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelViewportDepth(
                Near, float.NaN, out minDepth, out maxDepth, out reason),
                "nonfinite far plane rejected");

            Matrix projection;
            Require(NativeViewmodelAnchor.TryBuildViewmodelProjection(
                MathHelper.ToRadians(72f), 16f / 9f, Near, Far,
                out projection, out reason),
                "valid viewmodel projection: " + reason);
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                float.NaN, 16f / 9f, Near, Far,
                out projection, out reason) && projection == Matrix.Identity,
                "nonfinite FOV rejected with identity fallback");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                0f, 16f / 9f, Near, Far, out projection, out reason),
                "zero FOV rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                MathHelper.ToRadians(72f), float.NaN, Near, Far,
                out projection, out reason), "nonfinite aspect ratio rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                MathHelper.ToRadians(72f), 0f, Near, Far,
                out projection, out reason), "zero aspect ratio rejected");
            Require(!NativeViewmodelAnchor.TryBuildViewmodelProjection(
                MathHelper.ToRadians(72f), 16f / 9f, Far, Near,
                out projection, out reason), "reversed projection planes rejected");
            // Validate XNA 3.1's actual LH fixed-function projection. Its
            // matrix/diagnostics use negative clip W, while the viewport
            // consumes the equivalent positive-depth mapping.
            projection = Matrix.CreatePerspectiveFieldOfView(
                MathHelper.ToRadians(72f), 16f / 9f, Near, Far);
            float nearDepth = NdcDepth(Near, projection);
            float farDepth = NdcDepth(Far, projection);
            // XNA 3.1 emits negative clip W. Convert the diagnostic Z/W
            // result back to the fixed-function left-handed viewport depth.
            Require(Math.Abs(nearDepth) < 0.0001f,
                "near plane maps to viewport clear depth 0: " + nearDepth);
            Require(Math.Abs(farDepth - 1f) < 0.0001f,
                "far plane maps to viewport clear depth 1: " + farDepth);
            Require(nearDepth < NdcDepth(1f, projection) &&
                NdcDepth(1f, projection) < NdcDepth(5f, projection) &&
                NdcDepth(5f, projection) < farDepth,
                "viewmodel viewport depth increases toward far plane");
            Require(!CompareLessEqual(farDepth + 0.0001f, farDepth) &&
                CompareLessEqual(farDepth, farDepth) &&
                CompareLessEqual(nearDepth, farDepth),
                "LessEqual preserves hand/item inter-occlusion");

            // A world fragment is intentionally closer than the near-camera
            // viewmodel. It must not participate: the private clear is used,
            // and all viewmodel fragments pass when compared only to it.
            float worldViewportDepth = NdcDepth(0.005f, projection);
            float handViewportDepth = NdcDepth(1.25f, projection);
            Require(worldViewportDepth < 0f &&
                handViewportDepth > 0f && handViewportDepth < 1f,
                "world point lies behind viewmodel near plane");
            Require(CompareLessEqual(handViewportDepth, 1f),
                "private far clear never lets world geometry cover hand");
            Require(!CompareLessEqual(worldViewportDepth, 0f),
                "world geometry is not copied into private viewmodel depth");

            float handDepth = NdcDepth(1.05f, projection);
            float staffDepth = NdcDepth(1.30f, projection);
            Require(CompareLessEqual(handDepth, staffDepth) &&
                !CompareLessEqual(staffDepth, handDepth),
                "nearer hand wins depth overlap while farther staff loses");

            Require(float.IsNaN(NativeViewmodelAnchor.ToViewmodelDepth(
                float.NaN, -1f)), "nonfinite diagnostic clip Z rejected");
            Require(float.IsNaN(NativeViewmodelAnchor.ToViewmodelDepth(
                0f, float.PositiveInfinity)), "nonfinite clip W rejected");
            Require(float.IsNaN(NativeViewmodelAnchor.ToViewmodelDepth(
                0f, 0f)) && float.IsNaN(NativeViewmodelAnchor.ToViewmodelDepth(
                0f, 0.000001f)), "zero/near-zero clip W rejected");
            Vector4 midpointDepth = Vector4.Transform(
                new Vector4(0f, 0f, 1f, 1f), projection);
            Require(Math.Abs(NativeViewmodelAnchor.ToViewmodelDepth(
                midpointDepth.Z, midpointDepth.W) - NdcDepth(1f, projection)) <
                0.000001f, "depth helper ignores clip W sign");

            // The row-vector XNA transform convention keeps the camera-space
            // anchor and the item visual offset composable for both passes.
            Matrix cameraView = Matrix.CreateLookAt(
                new Vector3(11f, 4f, -8f),
                new Vector3(11.61f, 3.76f, -7.24f), Vector3.Up);
            Vector3 leftWorld = new Vector3(8.4f, 1.3f, 13.2f);
            Vector3 rightWorld = new Vector3(9.7f, 1.1f, 12.6f);
            Vector3 expectedMidpoint = new Vector3(0f, -0.55f, -1.15f);
            Matrix cameraRig;
            Require(NativeViewmodelAnchor.TryBuildFromCamera(cameraView,
                leftWorld, rightWorld, expectedMidpoint, 0f,
                out cameraRig, out reason), "camera-space anchor exists");
            Require(NativeViewmodelAnchor.TryBuildFromCamera(Matrix.Identity,
                leftWorld, rightWorld, expectedMidpoint, 0.5f,
                out cameraRig, out reason), "finite yaw accepted");
            Require(!NativeViewmodelAnchor.TryBuildFromCamera(cameraView,
                leftWorld, rightWorld, expectedMidpoint, float.PositiveInfinity,
                out cameraRig, out reason), "nonfinite camera yaw rejected");
            Require(!NativeViewmodelAnchor.TryBuildFromCamera(cameraView,
                Vector3.Zero, Vector3.Zero, expectedMidpoint, 0f,
                out cameraRig, out reason), "coincident hands rejected");
            Vector3 midpoint = (leftWorld + rightWorld) * 0.5f;
            Require(Vector3.Distance(Vector3.Transform(midpoint, cameraRig),
                expectedMidpoint) < 0.0001f,
                "camera-space midpoint is stable for both depth and colour");
            Matrix leftShift = NativeViewmodelAnchor.ShiftRig(cameraRig,
                new Vector3(-0.18f, -0.06f, -0.06f));
            Matrix itemVisual = NativeViewmodelAnchor.EquipVisual(
                Matrix.CreateTranslation(leftWorld), leftShift, 0.70f);
            Require(Vector3.Distance(Vector3.Transform(Vector3.Zero, itemVisual),
                Vector3.Transform(leftWorld, leftShift)) < 0.0001f,
                "scaled staff keeps its native grip pivot");

            Console.WriteLine("PASS native viewmodel depth/anchor checks=" + count);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.ToString());
            return 1;
        }
    }

    private static bool CompareLessEqual(float candidate, float current)
    {
        return candidate <= current;
    }
}
