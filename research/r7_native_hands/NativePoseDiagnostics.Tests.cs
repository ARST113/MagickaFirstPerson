using System;
using FirstPersonMod.Research.Hands;
using Microsoft.Xna.Framework;

internal class NativePoseDiagnosticsTests
{
    private static int count;
    private static void Check(bool valid, string message)
    {
        count++;
        if (!valid) throw new Exception("Test " + count + ": " + message);
    }
    public static int Main()
    {
        try
        {
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(
                MathHelper.PiOver2, 1f, 0.025f, 20f);
            Vector3 front = NativePoseDiagnostics.ProjectWorld(
                new Vector3(0f, 0f, -2f), Matrix.Identity, projection);
            Check(NativePoseDiagnostics.IsInsideFrustum(front), "forward point visible");
            Check(front.X == 0f && front.Y == 0f, "centered");
            Vector3 back = NativePoseDiagnostics.ProjectWorld(
                new Vector3(0f, 0f, 2f), Matrix.Identity, projection);
            Check(!NativePoseDiagnostics.IsInsideFrustum(back), "behind viewer clipped");
            Vector3 side = NativePoseDiagnostics.ProjectWorld(
                new Vector3(9f, 0f, -2f), Matrix.Identity, projection);
            Check(!NativePoseDiagnostics.IsInsideFrustum(side), "outside FOV");
            Vector3 atNear = NativePoseDiagnostics.ProjectWorld(
                new Vector3(0f, 0f, -0.1f), Matrix.Identity, projection);
            Check(NativePoseDiagnostics.IsInsideFrustum(atNear), "inside near bound");
            Vector3 tooNear = NativePoseDiagnostics.ProjectWorld(
                new Vector3(0f, 0f, -0.01f), Matrix.Identity, projection);
            Check(!NativePoseDiagnostics.IsInsideFrustum(tooNear), "near clipping");
            Vector3 moveRoot = NativePoseDiagnostics.ProjectWorld(
                new Vector3(0f, 0f, 0f),
                Matrix.CreateTranslation(0f, 0f, -2f), projection);
            Check(NativePoseDiagnostics.IsInsideFrustum(moveRoot), "world-to-model translation");
            Console.WriteLine("PASS native camera pose CPU math scenarios=" + count);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.ToString());
            return 1;
        }
    }
}
