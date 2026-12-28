using System;
using Microsoft.Xna.Framework;
using FirstPersonMod.Research.Hands;

class SwordStrokeTests
{
    static void Check(bool ok,string detail)
    {
        if (!ok) throw new Exception(detail);
    }

    static void Main()
    {
        // A typical extended right arm has its shoulder inside the frame.
        // The fit must never move the wrist or widen the sleeve.
        Matrix view = Matrix.CreateTranslation(.47f,-.21f,-1.62f);
        Vector3 wrist = new Vector3(.06f,-.08f,.055f);
        Vector3 shoulder = new Vector3(.37f,-.49f,.31f);
        Vector3 across = Vector3.Normalize(Vector3.Cross(shoulder-wrist,Vector3.UnitZ));
        Check(SwordStroke.FitSleeve(view,wrist,shoulder,1.376f,0f)==view,"arm moved at rest");
        foreach (float fov in new float[] { 62f,72f,80f })
        {
            float projY = 1f/(float)Math.Tan(MathHelper.ToRadians(fov)*.5);
            Matrix fitted = SwordStroke.FitSleeve(view,wrist,shoulder,projY,1f);
            Vector3 end = Vector3.Transform(shoulder,fitted);
            Check(end.Y < end.Z/projY-.25f,"sleeve floats");
            Check((Vector3.Transform(wrist,fitted)-Vector3.Transform(wrist,view)).Length()<.0001f,"wrist detached");
            Check(Math.Abs(Vector3.TransformNormal(across,fitted).Length()-1f)<.0001f,"sleeve width");
        }
        foreach (float contact in new float[] { .15f,.23f,.40f,.54f,.72f })
        {
            SwordStroke start = SwordStroke.Sample(0f,contact);
            SwordStroke end = SwordStroke.Sample(1f,contact);
            Check(start.Grip == end.Grip && start.Blade == end.Blade,"idle mismatch");
            SwordStroke cut = SwordStroke.Sample(contact,contact);
            Vector3 point = cut.Grip + Vector3.Normalize(cut.Blade)*.76f;
            Check(Math.Abs(point.X)<.06f && Math.Abs(point.Y)<.06f,"missed sight line");
            int crossing = 0;
            float previous = 1f;
            for (int n=0;n<=1000;n++)
            {
                SwordStroke s = SwordStroke.Sample(n*.001f,contact);
                Check(s.Blade.LengthSquared()>.24f && s.Grip.Z < -1f,"invalid weapon axes");
                Check((s.Grip-start.Grip).Length()<.025f,"hand discontinuity");
                Check((s.Blade-start.Blade).Length()<.034f,"blade discontinuity");
                Vector3 edge = s.Grip + Vector3.Normalize(s.Blade)*.82f;
                if (previous>0 && edge.X<=0 && Math.Abs(edge.Y)<.15f) crossing++;
                previous = edge.X;
                start = s;
            }
            Check(crossing==1,"unexpected number of cuts");
        }
        Console.WriteLine("PASS sword stroke: 5 timings, 5005 samples, one cut per attack, sleeve fit at 3 FOVs");
    }
}
