// Deterministic, CPU-only diagnostics for actual native attachment poses.
// This is not a camera calibration and never mutates Magicka objects.
using System;
using System.Globalization;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.Items;
using Microsoft.Xna.Framework;

namespace FirstPersonMod.Research.Hands
{
    public static class NativePoseDiagnostics
    {
        public static Vector3 ProjectWorld(Vector3 worldPosition,
            Matrix worldToViewmodel, Matrix projection)
        {
            Vector4 clip = Vector4.Transform(
                Vector4.Transform(new Vector4(worldPosition, 1f), worldToViewmodel),
                projection);
            if (float.IsNaN(clip.W) || float.IsInfinity(clip.W) ||
                clip.W <= 0.00001f)
                return new Vector3(float.NaN);
            return new Vector3(clip.X / clip.W, clip.Y / clip.W, clip.Z / clip.W);
        }

        public static bool IsInsideFrustum(Vector3 ndc)
        {
            return !float.IsNaN(ndc.X) && !float.IsNaN(ndc.Y) &&
                !float.IsNaN(ndc.Z) &&
                ndc.X >= -1f && ndc.X <= 1f &&
                ndc.Y >= -1f && ndc.Y <= 1f &&
                ndc.Z >= 0f && ndc.Z <= 1f;
        }

        private static string Joint(string label, Vector3 world,
            Matrix viewmodel, Matrix projection)
        {
            Vector3 ndc = ProjectWorld(world, viewmodel, projection);
            return String.Format(CultureInfo.InvariantCulture,
                "{0}: world=({1:F2},{2:F2},{3:F2}) ndc=({4:F2},{5:F2},{6:F2}) inFrustum={7}",
                label, world.X, world.Y, world.Z, ndc.X, ndc.Y, ndc.Z,
                IsInsideFrustum(ndc));
        }

        public static string Describe(Avatar avatar, Item weapon, Item staff,
            Matrix leftView, Matrix rightView, Matrix projection)
        {
            if (avatar == null) return "POSE avatar=null";
            string result = "POSE " +
                Joint("LEFT", avatar.GetLeftAttachOrientation().Translation,
                    leftView, projection) + " " +
                Joint("RIGHT", avatar.GetRightAttachOrientation().Translation,
                    rightView, projection);
            if (weapon != null)
                result += " " + Joint("WEAPON", weapon.Transform.Translation,
                    rightView, projection);
            if (staff != null)
                result += " " + Joint("STAFF", staff.Transform.Translation,
                    leftView, projection);
            return result;
        }
    }
}
