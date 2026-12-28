using System;
using System.IO;
using Microsoft.Xna.Framework;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using FirstPersonMod.Research.Hands;
internal static partial class BladeProbe {

    static ModelData head;
    static Vector3 end;
    static List<int> blade=new List<int>();
    static int[] indices;
    static void ReadScythe(string root) {
        byte[] file=Payload(Path.Combine(root,"Data","Items","Wizard","staff_scythe.xnb"));
        string id,label;string kind=ReadItem(file,out id,out label);
        Check(id=="staff_scythe" && kind=="Staff" && Encoding.ASCII.GetString(file).Contains("Models\\Items_Wizard\\scythe_of_maleviolence_0"),"wrong asset");
        string name=Path.Combine(root,"Models","Items_Wizard","scythe_of_maleviolence_0.xnb");
        head=new ModelData();head.ReadModel(name);
        Check(head.meshName=="Box01" && head.coords.Count==172 && head.idx.Count==426 && head.diffuse=="scythe_of_maleviolence_1","geometry");
        end=head.coords.OrderBy(v=>v.Z).First();
        Vector3 u=Vector3.Normalize(head.attach);
        for(int i=0;i<head.idx.Count;i+=3) {
            var tri=head.idx.Skip(i).Take(3).ToArray();
            if(tri.Min(v=>head.coords[v].Y)>1f && tri.Max(v=>Vector3.Cross(head.coords[v],u).Length())>.2f)
                { blade.AddRange(tri); bladeTriangles.Add(i); }
        }
        indices=blade.Distinct().OrderBy(v=>v).ToArray();
        Check(blade.Count==150 && indices.Contains(head.coords.IndexOf(end)),"blade triangle classification");
        Matrix dummy=Matrix.CreateTranslation(.1f,.2f,.3f);
        int others=0;
        foreach(string other in Directory.GetFiles(Path.Combine(root,"Data","Items","Wizard"),"staff*.xnb")){
            string stem=Path.GetFileNameWithoutExtension(other);
            if(String.Equals(stem,"staff_scythe",StringComparison.OrdinalIgnoreCase))continue;
            Check(OrientScythe(stem,dummy,Matrix.Identity,.774f)==dummy,"other staff "+stem);
            others++;
        }
        Check(others>10,"other staff");
        Console.WriteLine("Unchanged transforms for {0} other staff file names",others);
        Console.WriteLine("staff_scythe {0}, {1} vertices, {2} triangles, attach={3}, tip={4}, blade triangles={5}",
            head.meshName,head.coords.Count,head.idx.Count/3,head.attach,end,blade.Count/3);
    }

    static Vector2 Screen(Vector3 local,Matrix visual,float fy,float width) {
        Vector3 p=Vector3.Transform(local,visual);
        Check(p.Z<-.05f,"near clipping");
        return new Vector2(width*.5f+fy*p.X/-p.Z,225f-fy*p.Y/-p.Z);
    }
    static Vector3 Target(float cast){ return new Vector3(.12f+.20f*cast,.96f-.45f*cast,-.24f-.64f*cast); }
    static Vector3 Left(float cast,float reach){ return new Vector3(-.84f+.27f*cast-.12f*reach,-.57f+.1f*cast-.08f*reach,-1.24f-.16f*cast); }
    static Matrix Sample(float cast,float reach,float radians,NativeFirstPersonAnimationPose pose) {
        Vector3 target=Target(cast);
        Matrix spin=Matrix.CreateFromAxisAngle(Vector3.Normalize(target),radians);
        return Matrix.CreateScale(.82f) * Rotation(head.attach,target) * spin *
            NativeFirstPersonAnimation.CameraRotation(pose.Staff.Rotation) *
            Matrix.CreateTranslation(Left(cast,reach)+pose.LeftHand.Translation+pose.Staff.Translation);
    }
    static float Area(Matrix visual,float fy,float width) {
        float total=0f;
        for(int i=0;i<blade.Count;i+=3) {
            Vector2 a=Screen(head.coords[blade[i]],visual,fy,width);
            Vector2 b=Screen(head.coords[blade[i+1]],visual,fy,width)-a;
            Vector2 c=Screen(head.coords[blade[i+2]],visual,fy,width)-a;
            total+=.5f*Math.Abs(b.X*c.Y-b.Y*c.X);
        }
        return total;
    }    // TEST_AimAxis
    // TEST_HeldItem
    // TEST_OrientScythe
    class Item { public Matrix Transform,AttachAbsoluteTransform; }
    static int Visible(Matrix visual,float fy,int width) {
        // CPU-only, double sided, opaque depth buffer, untextured scythe only.
        float[] depth = new float[width*450];
        bool[] mask = new bool[depth.Length];
        Vector2[] pixel = head.coords.Select(p=>Screen(p,visual,fy,width)).ToArray();
        float[] z = head.coords.Select(p=>-1f/Vector3.Transform(p,visual).Z).ToArray();
        for(int i=0;i<head.idx.Count;i+=3) {
            int ia=head.idx[i],ib=head.idx[i+1],ic=head.idx[i+2];
            Vector2 a=pixel[ia],b=pixel[ib],c=pixel[ic],ab=b-a,ac=c-a;
            float den=ab.X*ac.Y-ac.X*ab.Y;
            if(Math.Abs(den)<.00001f)continue;
            int x0=Math.Max(0,(int)Math.Min(a.X,Math.Min(b.X,c.X)));
            int x1=Math.Min(width-1,(int)Math.Max(a.X,Math.Max(b.X,c.X)));
            int y0=Math.Max(0,(int)Math.Min(a.Y,Math.Min(b.Y,c.Y)));
            int y1=Math.Min(449,(int)Math.Max(a.Y,Math.Max(b.Y,c.Y)));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                float dx=x+.5f-a.X,dy=y+.5f-a.Y;
                float wb=(dx*ac.Y-dy*ac.X)/den,wc=(ab.X*dy-ab.Y*dx)/den,wa=1-wb-wc;
                if(wa<0 || wb<0 || wc<0)continue;
                int index=x+y*width;
                float inv=wa*z[ia]+wb*z[ib]+wc*z[ic];
                if(depth[index]<inv) { depth[index]=inv; mask[index]=bladeTriangles.Contains(i); }
            }
        }
        return mask.Count(on=>on);
    }
    static HashSet<int> bladeTriangles = new HashSet<int>();
    static int count=0;
    static float maxPointDrift=0;
    static void Case(float cast,float reach,float yaw,NativeFirstPersonAnimationPose pose,ref Metrics m,bool sample) {
        Matrix world=Matrix.CreateRotationX(.04f)*Matrix.CreateRotationY(yaw)*Matrix.CreateTranslation(new Vector3(80f,2f,-135f));
        Item staff = new Item{Transform=world,AttachAbsoluteTransform=Matrix.CreateTranslation(head.attach)*world};
        Matrix visual=HeldItem(staff,Left(cast,reach)+pose.LeftHand.Translation,Target(cast),pose.Staff,.82f);
        Matrix grip=Matrix.CreateRotationY(-1.06f-.65f*cast)*AimAxis(Vector3.Up,Target(cast))*NativeFirstPersonAnimation.CameraRotation(pose.Staff.Rotation);
        grip.Translation=visual.Translation;
        Matrix corrected=OrientScythe("staff_scythe",visual,grip,m.m11);
        Check(corrected.Translation==grip.Translation,"Grip moved");
        Check(OrientScythe("STAFF_SCYTHE",visual,grip,m.m11)==corrected,"case");
        Check(OrientScythe(null,visual,grip,m.m11)==visual && OrientScythe("staff_scythe_alt",visual,grip,m.m11)==visual && OrientScythe("staff_of_life",visual,grip,m.m11)==visual,"Modified another staff");
        Check(Math.Abs(corrected.Determinant()-visual.Determinant())<1e-5,"volume");
        Vector3 socket=Vector3.Transform(staff.AttachAbsoluteTransform.Translation,Matrix.Invert(staff.Transform));
        Vector2 p0=Screen(socket,visual,m.fy,m.width),p1=Screen(socket,corrected,m.fy,m.width);
        float drift=Vector2.Distance(p0,p1);
        Check(drift<.01f,"Projected attach0 moved by "+drift);
        maxPointDrift=Math.Max(maxPointDrift,drift);
        foreach(int j in indices) {
            var v=Screen(head.coords[j],corrected,m.fy,m.width);
            m.left=Math.Min(m.left,v.X);
            m.top=Math.Min(m.top,v.Y);
            m.bottom=Math.Min(m.bottom,450-v.Y);
            m.gap=Math.Min(m.gap,.5f*m.width-v.X);
        }
        if(sample) {
            Vector2 before=Screen(end,visual,m.fy,m.width),after=Screen(end,corrected,m.fy,m.width);
            int oldCount=Visible(visual,m.fy,(int)m.width),newCount=Visible(corrected,m.fy,(int)m.width);
            Console.WriteLine("Cast {0}, tip ({1:F1},{2:F1}) -> ({3:F1},{4:F1}), attach ({5:F1},{6:F1}), visible blade mask {7} -> {8} px",cast,before.X,before.Y,after.X,after.Y,p1.X,p1.Y,oldCount,newCount);
            Check(newCount>oldCount*2 && newCount>1000,"Blade area too small");
        }
        count++;
    }
    struct Metrics { public float fy,m11,width,left,top,bottom,gap; }
    static void CheckPoses(){
        Console.WriteLine("All margins in pixels at 450 px height. Gap = distance left of screen centre line.");
        foreach(float aspect in new float[]{16f/9f,16f/10f,4f/3f,5f/4f,21f/9f})foreach(float fov in new float[]{72,62,80}){
            Matrix proj=Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(fov),aspect,.025f,20f);
            var m=new Metrics{fy=225f*proj.M22,m11=proj.M11,width=aspect*450f,left=2000f,top=450f,bottom=450f,gap=2000f};
            for(int i=0;i<=10;i++)for(int j=0;j<=10;j++)
                Case(i*.1f,j*.1f,i*.63f,new NativeFirstPersonAnimationPose(),ref m,aspect==16f/9f && fov==72f && j==0 && i%5==0);
            foreach(string path in new[]{"idle","walk","run","cast","turn","jump","swing","rush"}){
                var sim=new NativeFirstPersonAnimation();
                var input=new NativeFirstPersonAnimationInput{Grounded=true,DeltaSeconds=1f/60f};
                var pose=new NativeFirstPersonAnimationPose();
                input.HorizontalSpeed=path=="idle"?0f:path=="walk"?2f:path=="run"?9f:5f;
                for(int i=0;i<480;i++){
                    int t=i%120;
                    if(path=="cast"||path=="rush")input.Casting=t<70;
                    if(path=="turn"||path=="jump"||path=="rush"){
                        input.Strafe=(float)Math.Sin(.03f*i);
                        input.ViewYaw=(float)Math.Sin(i*.086f)*2f;
                        input.ViewPitch=(float)Math.Cos(i*.07f)*1.12f;
                    }
                    if(path=="jump"){
                        input.Grounded=t>=48;
                        input.Jumping=t<48;
                        input.VerticalVelocity=t<48?7.84f-19.6f*t/60f:0;
                    }
                    float reach=0;
                    if(path=="swing"){
                        input.Attacking=i%36<24;
                        reach=SwordStroke.Sample((i%36)/36f,.42f,(SwordCut)((i/36)%4)).Reach;
                    }
                    Check(sim.Update(ref input,ref pose),"animation");
                    Case(pose.CastAmount,reach,i*.037f,pose,ref m,false);
                }
            }
            Check(m.left>10f && m.top>65f && m.bottom>120f,"blade outside reserved frame");
            Check(m.gap>25f,"blade overlaps crosshair");
            Console.WriteLine("{0:F3} FOV {1}, M11 {2:F3}, left {3:F1}, top {4:F1}, bottom {5:F1}, gap {6:F1}",aspect,fov,m.m11,m.left,m.top,m.bottom,m.gap);
        }
        Check(count==59415 && maxPointDrift<.005f,"pose count or drift");
        Console.WriteLine("PASS {0} poses, maximum projected attach0 drift {1:F6} px",count,maxPointDrift);
    }

    static int Main(string[] args){
        try {
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            ReadScythe(args[0]);
            using(var output=new StreamWriter(Path.Combine(args[1],"angles.tsv"))) {
                output.WriteLine("angle\tcast\treach\ttipX\ttipY\tattachX\tattachY\tlength\tarea\tcrosshair\tminX\tminY\tmaxX\tmaxY");
                foreach(float cast in new float[]{0f,.4f,.76f,1f})foreach(float reach in new float[]{0f,1f})
                for(int d=-180;d<=180;d+=5){
                    Matrix v=Sample(cast,reach,MathHelper.ToRadians(d),new NativeFirstPersonAnimationPose());
                    float fy=225f/(float)Math.Tan(MathHelper.ToRadians(36f));
                    var pts=indices.Select(i=>Screen(head.coords[i],v,fy,800)).ToArray();
                    var tip=Screen(end,v,fy,800);
                    var attach=Screen(head.attach,v,fy,800);
                    output.WriteLine("{0}\t{1:F2}\t{2:F2}\t{3:F1}\t{4:F1}\t{5:F1}\t{6:F1}\t{7:F1}\t{8:F0}\t{9:F1}\t{10:F1}\t{11:F1}\t{12:F1}\t{13:F1}",d,cast,reach,tip.X,tip.Y,
                        attach.X,attach.Y,(tip-attach).Length(),Area(v,fy,800),pts.Min(p=>Vector2.Distance(p,new Vector2(400f,225f))),pts.Min(p=>p.X),pts.Min(p=>p.Y),pts.Max(p=>p.X),pts.Max(p=>p.Y));
                }
            }
            CheckPoses();
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
