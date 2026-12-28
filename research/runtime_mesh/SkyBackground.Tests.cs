using System;
using Microsoft.Xna.Framework;
using MagickaFirstPerson;

internal static class SkyBackgroundTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    public static int Main()
    {
        Check(!SkyBackground.ShouldDraw(false, false, false), "FPS off");
        Check(!SkyBackground.ShouldDraw(true, true, false), "Indoor ceiling gaps must not turn into sky");
        Check(!SkyBackground.ShouldDraw(true, false, true), "Preserve authored sky");
        Check(SkyBackground.ShouldDraw(true, false, false), "Outdoor without sky needs fallback");
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(1.2f, 16f/9f, .15f, 500f);
        Vector3 eye = new Vector3(900f, -10f, -500f);
        Vector3 forward = Vector3.Normalize(new Vector3(.7f, .2f, -.3f));
        Matrix view = Matrix.CreateLookAt(eye, eye+forward, Vector3.Up);
        Vector3 ray = SkyBackground.ScreenRay(.5f, .5f, view, projection);
        Check(Vector3.Dot(ray, forward) > .99999f, "Sky centre must follow channel camera direction");
        Matrix translated = Matrix.CreateLookAt(Vector3.Zero, forward, Vector3.Up);
        Check(Vector3.Distance(ray, SkyBackground.ScreenRay(.5f,.5f,translated,projection)) < .001f,
            "Sky must ignore camera translation");
        Vector3 top = SkyBackground.ScreenRay(.5f, 0f, translated, projection);
        Check(top.Y > ray.Y, "Texture UV vertical direction");
        Console.WriteLine("PASS sky: FPS/indoor/authored guards, perspective rays, translation invariance");
        return 0;
    }
}
