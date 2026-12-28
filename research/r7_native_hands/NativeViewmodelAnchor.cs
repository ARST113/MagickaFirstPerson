// CPU-only camera-space rig placement. All inputs are live ORIGINAL animation
// hand attachment origins; no character, weapon or world transform is mutated.
using System;
using Microsoft.Xna.Framework;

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
