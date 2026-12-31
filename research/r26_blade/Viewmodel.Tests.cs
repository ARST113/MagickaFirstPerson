using System;
using FirstPersonMod.Research.Hands;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

class ViewmodelTests
{
    static int checks;
    static void Check(bool condition,string error)
    {
        if (!condition) throw new Exception(error);
        ++checks;
    }

    // Test the actual open rim after all transforms. A wrist/shoulder
    // endpoint check alone missed two frames of the previous backhand.
    static void CheckSleeve()
    {
        RobeSleeve.Shape mesh = new RobeSleeve.Shape(false,Vector3.One);
        Vector3 socket=new Vector3(.890f,1.358f,-.087f),wrist=new Vector3(.793f,1.358f,-.065f),
            shaft=new Vector3(-.222f,0f,-.975f),shoulder=new Vector3(.287f,1.358f,-.039f);
        Matrix bind=SwordStroke.GripSpace(socket,wrist,shaft);
        foreach (float fov in new float[]{55f,72f,90f})
        for (int motion=0;motion<10;++motion)
        for (int i=0;i<=500;++i)
        {
            float proj=1f/(float)Math.Tan(MathHelper.ToRadians(fov)*.5);
            float t=i/500f;
            SwordCut cut=(SwordCut)(motion%4);
            SwordStroke guard=SwordStroke.Sample(0f,.4f);
            SwordStroke s=motion<4 ? SwordStroke.Sample(t,.365f,cut) :
                motion<6 ? SwordStroke.Hammer(t,motion==5) :
                motion<8 ? SwordStroke.Recover(guard,SwordStroke.Hammer(0f,motion==7),t) :
                SwordStroke.Recover(SwordStroke.Hammer(1f,motion==9),motion==9 ?
                    SwordStroke.Hammer(0f,false) : guard,t);
            Matrix view = bind*s.Transform(Matrix.Identity,Vector3.Zero);
            Matrix fabric = SwordStroke.Forearm(view,socket,wrist,shoulder,proj,s.Reach);
            Matrix frame = RobeSleeve.Frame(fabric,wrist,shoulder);
            bool right=true,below=true,behind=true;
            for (int j=mesh.V.Count-RobeSleeve.Sides;j<mesh.V.Count;++j)
            {
                Vector3 p=Vector3.Transform(mesh.V[j].Position,frame);
                right &= p.X*proj > -p.Z*2.39f;
                below &= p.Y*proj < p.Z;
                behind &= p.Z>=0f;
            }
            Check(right || below || behind,"open sleeve "+motion+" "+fov+" "+i);
        }
    }

    static void Main()
    {
        CheckSleeve();
        foreach(bool second in new bool[]{false,true})
        {
            Vector3 face=new Vector3(-.00081f,.96841f,-.3282f);
            SwordStroke prev=SwordStroke.Hammer(0,second);
            for(int j=1;j<=1000;++j)
            {
                float t=j*.001f;
                SwordStroke s=SwordStroke.Hammer(t,second);
                Matrix m=s.Transform(Matrix.Identity,Vector3.Zero);
                Vector3 p=Vector3.Transform(face,m);
                Check(p.Z<-.4f && (s.Grip-prev.Grip).Length()<.021f &&
                    (s.Blade-prev.Blade).Length()<.04f,"continuous hammer "+j);
                if(j==535) Check(Math.Abs(p.X)<.035f && Math.Abs(p.Y)<.05f,"hammer contact");
                if(j>=615) Check(p.Y<-.88f,"low until blend");
                prev=s;
            }
        }
        Check(SwordStroke.Hammer(1f,false).Grip==SwordStroke.Hammer(1f,true).Grip,"hammer end pose");
        foreach (bool left in new bool[]{false,true})
        {
            RobeSleeve.Shape s = new RobeSleeve.Shape(left,new Vector3(.02f,.6f,.06f));
            foreach (short i in s.I) Check(i>=0 && i<s.V.Count,"sleeve indices");
            float bottom=0f, top=0f, radius=0f;
            for (int i=RobeSleeve.Sides*5; i<RobeSleeve.Sides*6; i++)
            {
                Vector3 p = s.V[i].Position;
                bottom=Math.Min(p.Y,bottom); top=Math.Max(p.Y,top);
                radius=Math.Max(radius,Math.Abs(p.X));
            }
            Check(bottom < -.19f && top>.1f && radius>.11f && -bottom>top*1.5f,"drape");
        }
        Check(SwordStroke.CanPlant("weapon_blunt_blade") && SwordStroke.CanPlant("weapon_broken_sword"),"swords");
        foreach (string name in new string[]{"weapon_space_wizard_gun","weapon_fryingpan","weapon_gungnr",
            "weapon_knife_of_counterstriking","weapon_warhammer","weapon_broken_bottle",null})
            Check(!SwordStroke.CanPlant(name),"non sword area swing");
        foreach(bool broken in new bool[]{false,true})
        {
            SwordStroke guard = SwordStroke.Sample(0f,.4f);
            SwordStroke high = SwordStroke.Plant(guard,.62f,broken);
            SwordStroke low = SwordStroke.Plant(guard,1f,broken);
            Check(low.Blade.Y<-.8f && high.Grip.Y-low.Grip.Y>.36f,"plant");
            for(int j=0;j<=100;++j)
            {
                SwordStroke s = SwordStroke.Plant(guard,.62f+.38f*j/100f,broken);
                Check(Vector3.Dot(s.Blade,low.Blade)>.99999f,"point tilted on descent");
                Check(s.Grip.Z<-.8f && s.Grip.Y>=low.Grip.Y-.001f,"floating grip");
            }
            Check(SwordStroke.Unplant(low,guard,1f).Grip==guard.Grip,"area return");
        }
        HandgunSocket pistol;
        Check(HandgunSocket.TryFit("weapon_space_wizard_gun",1.02f,out pistol),"pistol");
        Check(!HandgunSocket.TryFit("weapon_broken_sword",1.02f,out pistol),"unknown item");
        ClosedGrip.Shape glove = new ClosedGrip.Shape(false,true);
        foreach (short i in glove.I) Check(i>=0 && i<glove.V.Count,"glove indices");

        Matrix sway = Matrix.CreateRotationY(.13f);
        Vector3 offset = new Vector3(.02f,-.015f,.003f);
        using (SwordSweep trail = new SwordSweep())
        {
            foreach (short i in trail.I) Check(i>=0 && i<trail.V.Length,"trail indices");
            foreach (SwordCut cut in new SwordCut[]{SwordCut.Forehand,SwordCut.Return,SwordCut.Chop})
            foreach (float contact in new float[]{.15f,.256f,.259f,.395f,.417f,.452f,.550f,.589f,.72f})
            foreach (string name in new string[]{"weapon_broken_sword","weapon_blunt_blade"})
            {
                float length=SwordSweep.EdgeLimit(name)*1.1628f;
                Vector3 local=Vector3.Up*length;
                Check(!trail.Fill(0,contact,cut,local,sway,offset),"early trail");
                Check(!trail.Fill(1,contact,cut,local,sway,offset),"stale trail");
                Check(!trail.Fill(contact,contact,SwordCut.Thrust,local,sway,offset),"thrust");
                Check(trail.Fill(contact,contact,cut,local,sway,offset),"missing trail");
                foreach (VertexPositionColor v in trail.V)
                    Check(v.Position.Z<-.09f && v.Position.LengthSquared()<36f,"trail position");
                Vector3 edge = Vector3.Transform(local,SwordStroke.Sample(contact,contact,cut).Transform(sway,offset));
                Check(Vector3.Distance(edge,trail.V[trail.V.Length-1].Position)<.00001f,"trail detached");
                SwordStroke up = SwordStroke.Sample(SwordStroke.Wind(contact,cut),contact,cut);
                SwordStroke hit = SwordStroke.Sample(contact,contact,cut);
                if(cut!=SwordCut.Chop)
                {
                    Vector3 wide=up.Grip+.76f*up.Blade;
                    float lateral=wide.X/-wide.Z;
                    Check(cut==SwordCut.Return ? lateral<-.90f : lateral>.80f,"side sweep width");
                }
                Check(up.Grip.Y>hit.Grip.Y+.25f && up.Blade.Y>hit.Blade.Y+.1f,"downstroke");
                float start = SwordStroke.Wind(contact,cut);
                Vector3 centre = (up.Grip+hit.Grip)*.5f;
                float radius = Vector3.Distance(centre,up.Grip);
                Vector3 normal = hit.Transform(Matrix.Identity,Vector3.Zero).Right;
                for (int i=0;i<101;i++)
                {
                    float time = MathHelper.Lerp(start,contact,i/100f);
                    Matrix pose = SwordStroke.Sample(time,contact,cut).Transform(Matrix.Identity,Vector3.Zero);
                    Check(Math.Abs(Vector3.Distance(centre,pose.Translation)-radius)<.00001f,"arc radius");
                    Check(Vector3.Dot(pose.Right,normal)>.99999f,"flat turned into the cut");
                    Check(Math.Abs(Vector3.Dot(pose.Translation-hit.Grip,normal))<.00001f,"hilt left cutting plane");
                    Check(Math.Abs(Vector3.Dot(pose.Up*length+pose.Translation-hit.Grip,normal))<.00001f,"point left cutting plane");
                    Check(SwordStroke.Sway(time,contact)==0f,"walk moved cutting plane");
                }
                float release = SwordStroke.Release(contact);
                for (int i=0;i<20;i++)
                {
                    float time = MathHelper.Lerp(contact,release,i/20f);
                    SwordStroke pinned = SwordStroke.Sample(time,contact,cut);
                    Check(pinned.Grip==hit.Grip && pinned.Blade==hit.Blade && pinned.Roll==hit.Roll &&
                        pinned.Reach==hit.Reach && SwordStroke.Sway(time,contact)==0f,"impact drift");
                    if (trail.Fill(time,contact,cut,local,sway,offset))
                        Check(Vector3.Distance(edge,trail.V[trail.V.Length-1].Position)<.00001f,"trail overshoot");
                }
                Check(!trail.Fill(release+.002f,contact,cut,local,sway,offset),"trail at recovery");
                for (int i=1;i<=100;i++)
                {
                    float time = MathHelper.Lerp(release,1f,i/100f);
                    SwordStroke returning = SwordStroke.Sample(time,contact,cut);
                    Check(returning.Blade.Y >= hit.Blade.Y-.0001f,"tip rolled below impact angle");
                }
            }
        }
        Console.WriteLine("PASS robe, pistol and downward blade sweep: "+checks+" checks");
    }
}
