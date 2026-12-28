// CPU-only camera-space rig placement. All inputs are live ORIGINAL animation
// hand attachment origins; no character, weapon or world transform is mutated.
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FirstPersonMod.Research.Hands
{
    public static class NativeViewmodelAnchor
    {
        private static bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool Finite(Vector3 value)
        {
            return Finite(value.X) && Finite(value.Y) && Finite(value.Z);
        }

        private static bool Finite(Matrix value)
        {
            return Finite(value.M11) && Finite(value.M12) && Finite(value.M13) && Finite(value.M14) &&
                Finite(value.M21) && Finite(value.M22) && Finite(value.M23) && Finite(value.M24) &&
                Finite(value.M31) && Finite(value.M32) && Finite(value.M33) && Finite(value.M34) &&
                Finite(value.M41) && Finite(value.M42) && Finite(value.M43) && Finite(value.M44);
        }

        public static bool TryBuildFromCamera(Matrix cameraView, Vector3 leftHandWorld,
            Vector3 rightHandWorld, Vector3 desiredCameraMidpoint,
            float yawRadians, out Matrix worldToCamera, out string reason)
        {
            worldToCamera = Matrix.Identity;
            reason = null;
            float det = cameraView.Determinant();
            if (!Finite(det) || Math.Abs(det) < 0.00001f ||
                !Finite(leftHandWorld) || !Finite(rightHandWorld) ||
                !Finite(desiredCameraMidpoint) || !Finite(yawRadians))
            {
                reason = "Native camera/attachment transform invalid";
                return false;
            }
            Vector3 leftCamera = Vector3.Transform(leftHandWorld, cameraView);
            Vector3 rightCamera = Vector3.Transform(rightHandWorld, cameraView);
            Vector3 middle = (leftCamera + rightCamera) * 0.5f;
            if (!Finite(middle))
            {
                reason = "Camera-space attachment midpoint became nonfinite";
                return false;
            }
            float distance = Vector3.Distance(leftCamera, rightCamera);
            if (!Finite(distance) || distance < 0.01f || distance > 20f)
            {
                reason = "Implausible original hand spacing: " + distance;
                return false;
            }
            worldToCamera = cameraView *
                Matrix.CreateTranslation(-middle) *
                Matrix.CreateRotationY(yawRadians) *
                Matrix.CreateTranslation(desiredCameraMidpoint);
            return Finite(worldToCamera);
        }

        // The native fixed-function projection already maps the near plane to
        // viewport depth 0 and the far plane to 1. Both passes use
        // MinDepth=0/MaxDepth=1 and this unmodified projection matrix.
        public static bool TryBuildViewmodelProjection(float fieldOfViewRadians,
            float aspectRatio, float nearPlane, float farPlane,
            out Matrix projection, out string reason)
        {
            projection = Matrix.Identity;
            reason = null;
            float ignoredMinDepth, ignoredMaxDepth;
            string rangeFailure;
            if (!TryBuildViewmodelViewportDepth(nearPlane, farPlane,
                out ignoredMinDepth, out ignoredMaxDepth, out rangeFailure))
            {
                reason = rangeFailure;
                return false;
            }
            if (!Finite(fieldOfViewRadians) || fieldOfViewRadians <= 0.01f ||
                fieldOfViewRadians >= (float)Math.PI - 0.01f ||
                !Finite(aspectRatio) || aspectRatio <= 0f)
            {
                reason = "Invalid viewmodel FOV or aspect ratio";
                return false;
            }
            projection = Matrix.CreatePerspectiveFieldOfView(fieldOfViewRadians,
                aspectRatio, nearPlane, farPlane);
            if (!Finite(projection))
            {
                projection = Matrix.Identity;
                reason = "Viewmodel projection became nonfinite";
                return false;
            }
            return true;
        }

        // CPU counterpart of the XNA 3.1 fixed-function viewport depth map.
        // CreateLookAt is right-handed (visible camera Z is negative), and
        // CreatePerspectiveFieldOfView emits clip W = -camera Z. Visible
        // fragments therefore have positive W and viewport depth = Z / W.
        public static float ToViewmodelDepth(float diagnosticClipZ,
            float diagnosticClipW)
        {
            if (!Finite(diagnosticClipZ) || !Finite(diagnosticClipW) ||
                diagnosticClipW <= 0.000001f)
                return float.NaN;
            return diagnosticClipZ / diagnosticClipW;
        }

        // Row-vector depth range map used by both the prepass viewport and
        // colour viewport. Keeping this pure makes the near/far contract
        // testable without creating a GraphicsDevice.
        public static bool TryBuildViewmodelViewportDepth(float nearPlane,
            float farPlane, out float minDepth, out float maxDepth, out string reason)
        {
            minDepth = 0f;
            maxDepth = 1f;
            reason = null;
            if (!Finite(nearPlane) || nearPlane <= 0f ||
                !Finite(farPlane) || farPlane <= nearPlane)
            {
                reason = "Invalid viewmodel near/far planes";
                return false;
            }
            return true;
        }

        // XNA row-vector convention: world vertex * inverse(avatar root) *
        // translate(-centerOfNativeAnimatedHands) * yaw * target camera pose.
        // Keeps original relative bone poses and native Item.Transform.
        public static bool TryBuild(Matrix avatarWorld, Vector3 leftHandWorld,
            Vector3 rightHandWorld, Vector3 desiredCameraMidpoint,
            float yawRadians, out Matrix worldToCamera, out string reason)
        {
            worldToCamera = Matrix.Identity;
            reason = null;
            float det = avatarWorld.Determinant();
            if (!Finite(det) || Math.Abs(det) < 0.00001f ||
                !Finite(leftHandWorld) || !Finite(rightHandWorld) ||
                !Finite(desiredCameraMidpoint) || !Finite(yawRadians))
            {
                reason = "Native attachment/actor transform invalid";
                return false;
            }
            Matrix worldToActor = Matrix.Invert(avatarWorld);
            Vector3 leftActor = Vector3.Transform(leftHandWorld, worldToActor);
            Vector3 rightActor = Vector3.Transform(rightHandWorld, worldToActor);
            Vector3 middle = (leftActor + rightActor) * 0.5f;
            if (!Finite(middle))
            {
                reason = "Attachment midpoint became nonfinite";
                return false;
            }
            float distance = Vector3.Distance(leftActor, rightActor);
            if (!Finite(distance) || distance < 0.01f || distance > 20f)
            {
                reason = "Implausible original hand spacing: " + distance;
                return false;
            }
            worldToCamera = worldToActor *
                Matrix.CreateTranslation(-middle) *
                Matrix.CreateRotationY(yawRadians) *
                Matrix.CreateTranslation(desiredCameraMidpoint);
            return true;
        }

        // FPS-only visual offsets; the underlying live skeleton and native
        // attachment sockets are never written or detached. Apply the SAME
        // group matrix to both one native forearm and its equipped item.
        public static Matrix ShiftRig(Matrix worldToCamera, Vector3 cameraShift)
        {
            if (!Finite(cameraShift)) throw new ArgumentException("Nonfinite camera shift");
            return worldToCamera * Matrix.CreateTranslation(cameraShift);
        }

        // Original item mesh origin remains welded to its native attachment
        // even when the weapon geometry is scaled for near-camera FOV.
        // XNA row vectors: local mesh * scale * originalItemWorld * FPS rig.
        public static Matrix EquipVisual(Matrix itemWorld, Matrix groupCamera,
            float scale)
        {
            if (!Finite(scale) || scale < 0.4f || scale > 1.0f)
                throw new ArgumentOutOfRangeException("scale");
            return Matrix.CreateScale(scale) * itemWorld * groupCamera;
        }
    }
}
