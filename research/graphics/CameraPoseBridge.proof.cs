// Build-only interop proof; this is not an installed mod or a loader.
// To have an effect, a verified patch site must call ApplyPose immediately
// before PolygonHead.Camera.Update(DataChannel,float) refreshes state buffers.
using Microsoft.Xna.Framework;
using PolygonHead;

namespace FirstPersonResearch
{
    public static class CameraPoseBridge
    {
        public static void ApplyPose(
            Camera camera, Vector3 eye, Vector3 forward,
            float fovRadians, float nearPlane, float farPlane)
        {
            camera.Position = eye;
            camera.Direction = forward;
            camera.Up = Vector3.Up;
            camera.Fov = fovRadians;
            camera.NearPlaneDistance = nearPlane;
            camera.FarPlaneDistance = farPlane;
        }
    }
}
