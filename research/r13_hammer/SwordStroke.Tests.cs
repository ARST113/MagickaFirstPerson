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
        Check(SwordStroke.Select(-1,true)==SwordCut.Forehand && SwordStroke.Select(1,false)==SwordCut.Return,"strafe");
        Check(SwordStroke.Select(2,true)==SwordCut.Chop && SwordStroke.Select(-2,false)==SwordCut.Thrust,"depth");
        Check(SwordStroke.Select(0,false)!=SwordStroke.Select(0,true),"repeat");
        // Bind points measured on the local wizard.
        Vector3 socket = new Vector3(.890f,1.358f,-.087f);
        Vector3 shaft = new Vector3(-.222f,0f,-.975f);
        wrist = new Vector3(.793f,1.358f,-.065f);
        shoulder = new Vector3(.287f,1.358f,-.039f);
        Matrix inverse = SwordStroke.GripSpace(socket,wrist,shaft);
        Vector3 left = new Vector3(-.891f,1.358f,-.087f);
        Vector3 leftWrist = new Vector3(-.793f,1.358f,-.065f);
        Vector3 leftShoulder = new Vector3(-.287f,1.358f,-.039f);
        Matrix staffSpace = SwordStroke.GripSpace(left,leftWrist,new Vector3(.222f,0f,-.975f));
        for (int step=0; step<=100; ++step)
        {
            float cast = step*.01f;
            Matrix staff = Matrix.CreateRotationY(-1.06f-.65f*cast)*Matrix.CreateRotationX(-.24f-.8f*cast);
            staff.Translation = new Vector3(-.84f+.27f*cast,-.57f+.1f*cast,-1.24f-.16f*cast);
            Matrix palm = staffSpace*staff;
            Matrix arm = SwordStroke.Forearm(palm,left,leftWrist,leftShoulder,1.376f,cast);
            Check((Vector3.Transform(left,palm)-staff.Translation).Length()<.0001f,"staff slipped");
            Check((Vector3.Transform(leftWrist,palm)-Vector3.Transform(leftWrist,arm)).Length()<.0001f,"left wrist detached");
            Check(Vector3.Transform(leftShoulder,arm).X < -.8f,"left arm crosses camera");
        }
        int count=0;
        foreach (SwordCut cut in Enum.GetValues(typeof(SwordCut)))
        foreach (float contact in new float[] { .15f,.23f,.365f,.395f,.40f,.54f,.72f })
        {
            SwordStroke start = SwordStroke.Sample(0f,contact,cut);
            SwordStroke end = SwordStroke.Sample(1f,contact,cut);
            Check(start.Grip == end.Grip && start.Blade == end.Blade && start.Roll == end.Roll,"idle mismatch");
            SwordStroke impact = SwordStroke.Sample(contact,contact,cut);
            float length = cut == SwordCut.Thrust ? .93f : .76f;
            Vector3 point = impact.Grip + impact.Blade*length;
            Check(Math.Abs(point.X)<.01f && Math.Abs(point.Y)<.01f,"missed sight line "+cut);
            bool inside = false;
            int passes = 0;
            for (int n=0;n<=1000;n++)
            {
                SwordStroke s = SwordStroke.Sample(n*.001f,contact,cut);
                ++count;
                Check(Math.Abs(s.Blade.LengthSquared()-1)<.0001f && s.Grip.Z < -.7f,"invalid weapon axes");
                Check((s.Grip-start.Grip).Length()<.032f,"hand discontinuity "+cut);
                Check((s.Blade-start.Blade).Length()<.058f,"blade discontinuity "+cut);
                Matrix grip = s.Transform(Matrix.Identity,Vector3.Zero);
                Matrix hand = inverse*grip;
                Check((Vector3.Transform(socket,hand)-s.Grip).Length()<.0001f,"grip slid");
                Check((Vector3.TransformNormal(Vector3.Normalize(shaft),hand)-s.Blade).Length()<.0001f,"hilt rotated out of palm");
                Matrix cuff = SwordStroke.Forearm(hand,socket,wrist,shoulder,1.376f,s.Reach);
                Check((Vector3.Transform(wrist,hand)-Vector3.Transform(wrist,cuff)).Length()<.0001f,"wrist seam");
                Vector3 heel = Vector3.Normalize(Vector3.TransformNormal(wrist-socket,hand));
                Vector3 forearm = Vector3.Normalize(Vector3.TransformNormal(shoulder-wrist,cuff));
                Check(Vector3.Dot(heel,forearm) > .45f,"sleeve folds over palm");
                Vector3 pommel = s.Grip - s.Blade*.227f;
                Vector3 relative = pommel-Vector3.Transform(wrist,hand);
                float gap = (relative-forearm*Math.Max(0f,Vector3.Dot(relative,forearm))).Length();
                Check(gap > .17f,"pommel inside sleeve "+cut+" "+n+" "+gap);
                Vector3 edge = s.Grip + s.Blade*length;
                bool near = edge.X*edge.X + edge.Y*edge.Y < .08f*.08f;
                if (near && !inside) ++passes;
                inside = near;
                start = s;
            }
            Check(passes==1,"unexpected passes "+cut+" "+passes);
        }
        Console.WriteLine("PASS sword stroke: four attacks, seven timings, "+count+" samples, shared socket, wrist seam, pommel clearance, single contact, sleeve fit at 3 FOVs, 101 staff poses");
    }
}
