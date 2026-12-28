using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

using Microsoft.Xna.Framework;
using FirstPersonMod.Research.Hands;
using System.Linq;
internal static partial class BladeProbe {

    class Item { public string Name; }
    static SwordCut cut;
    static float ViewmodelFovRadians;
    // BLADE_MOTION

    static readonly Vector3 socket=new Vector3(.890f,1.358f,-.087f),wrist=new Vector3(.793f,1.358f,-.065f),
            shoulder=new Vector3(.287f,1.358f,-.039f),shaft=Vector3.Normalize(new Vector3(-.222f,0f,-.975f));
    static readonly Matrix inv=SwordStroke.GripSpace(socket,wrist,shaft);
    static Vector3[] mesh;
    static List<int> idx;
    static bool[] stone;
    static Item exc=new Item{Name="weapon_excalibur"};
    static int poses;
    static Vector3 centre;
    static float f;
    static int errors;
    static void Expect(bool a,string err) {if(!a){if(errors<10)Console.WriteLine("ERROR "+err);errors++;}}
    static Vector3[] view=new Vector3[222];
    static Vector2[] proj=new Vector2[222];
    struct Box {
        public float minX,maxX,minY,maxY;
        public static Box Init(){return new Box{minX=9999,minY=9999,maxX=-9999,maxY=-9999};}
        public void Add(float x,float y){minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);}
        public void Add(Box other){Add(other.minX,other.minY);Add(other.maxX,other.maxY);}
        public override string ToString(){return string.Format("x{0:F1}..{1:F1} y{2:F1}..{3:F1}",minX+400,maxX+400,minY+225,maxY+225);}
    }
    static void LoadModel(string content){
        var model=GetModels(content).Single(m=>m.id=="weapon_excalibur");
        var points=model.Oriented().ToArray();
        Check(model.category=="Crush_Slow"&&points.Length==222,"model changed");
        int[] labels=Enumerable.Range(0,points.Length).ToArray();
        for(int i=0;i<points.Length;i++) for(int j=0;j<i;j++)
            if((points[i]-points[j]).LengthSquared()<.000001f) labels[i]=labels[j];
        for(int i=0;i<model.idx.Count;i+=3)for(int j=1;j<=2;j++){
            int old=labels[model.idx[i+j]], label=labels[model.idx[i]];
            if(old==label)continue;
            for(int k=0;k<labels.Length;k++)if(labels[k]==old)labels[k]=label;
        }
        int g=labels.GroupBy(l=>l).Single(v=>v.Count()==102).Key;
        stone=labels.Select(l=>l==g).ToArray();
        mesh=points.Select(p=>p*(1.02f*1.14f)).ToArray();
        idx=model.idx;
        Vector3 min=new Vector3(99),max=-min;
        for(int i=0;i<points.Length;i++)if(stone[i]){min=Vector3.Min(min,mesh[i]);max=Vector3.Max(max,mesh[i]);}
        centre=(min+max)*.5f;
        Console.WriteLine("Stone bounds centre: {0}",centre);
    }
    static float cross(Vector2 a,Vector2 b){return a.X*b.Y-a.Y*b.X;}
    static bool Covered(){
        for(int j=0;j<idx.Count;j+=3){
            if(!stone[idx[j]])continue;
            Vector2 a=proj[idx[j]],b=proj[idx[j+1]],c=proj[idx[j+2]];
            float x=cross(a,b),y=cross(b,c),z=cross(c,a);
            if((x>=0&&y>=0&&z>=0)||(x<=0&&y<=0&&z<=0))return true;
        }
        return false;
    }
    static Box Project(Matrix grip,out Box rock){
        Box all=Box.Init();rock=Box.Init();
        Vector3.Transform(mesh,ref grip,view);
        for(int i=0;i<mesh.Length;i++){
            Vector3 p=view[i];
            float k=f/-p.Z;float x=p.X*k,y=-p.Y*k;
            proj[i]=new Vector2(x,y);
            Check(p.Z<-.1f,"near plane");
            all.Add(x,y);
            if(stone[i])rock.Add(x,y);
        }
        return all;
    }
    // Count exact occupied pixels of the stone on the 800x450 reference framing. No image output.
    static int Area(){
        bool[] pixels=new bool[800*450];
        int n=0;
        for(int j=0;j<idx.Count;j+=3){
            if(!stone[idx[j]])continue;
            Vector2 a=proj[idx[j]],b=proj[idx[j+1]],c=proj[idx[j+2]];
            Vector2 min=Vector2.Min(Vector2.Min(a,b),c),max=Vector2.Max(Vector2.Max(a,b),c);
            for(int y=Math.Max(-225,(int)Math.Floor(min.Y));y<=Math.Min(224,(int)Math.Ceiling(max.Y));y++)
             for(int x=Math.Max(-400,(int)Math.Floor(min.X));x<=Math.Min(399,(int)Math.Ceiling(max.X));x++){
                Vector2 v=new Vector2(x+.5f,y+.5f);
                float r=cross(a-v,b-v),s=cross(b-v,c-v),t=cross(c-v,a-v);
                int ix=(y+225)*800+x+400;
                if(!pixels[ix]&&((r>=0&&s>=0&&t>=0)||(r<=0&&s<=0&&t<=0))){n++;pixels[ix]=true;}
             }
        }
        return n;
    }
    static void Fov(float degrees) { ViewmodelFovRadians=MathHelper.ToRadians(degrees);f=225f/(float)Math.Tan(ViewmodelFovRadians/2); }
    static void Stance(float deg,NativeFirstPersonAnimationTransform[] paths,StreamWriter report) {
        Fov(deg);
        SwordStroke prev=SwordStroke.Sample(0f,.583f),newPose=BladeMotion(exc,0f,.583f);
        Box b,r,a,q;
        b=Project(prev.Transform(Matrix.Identity,Vector3.Zero),out r);int oldPixels=Area();
        a=Project(newPose.Transform(Matrix.Identity,Vector3.Zero),out q);int pixels=Area();
        float oldHeight=Height(Highest(mesh,prev.Transform(Matrix.Identity,Vector3.Zero)),deg);
        Console.WriteLine("FOV {0} rest before stone {1} {2}px, after {3} {4}px, tip {5:F1}->{6:F1}",deg,r,oldPixels,q,pixels,oldHeight,a.minY+225);
        Box range=Box.Init(),rocks=Box.Init(),palm=Box.Init();
        int cuts=0,now=0;
        float oldRockMin=999f;
        foreach(var pose in paths) {
            Matrix sway=NativeFirstPersonAnimation.CameraRotation(pose.Rotation);
            Matrix src=prev.Transform(sway,pose.Translation),dst=newPose.Transform(sway,pose.Translation);
            Box beforeRock,afterRock;
            Project(src,out beforeRock);oldRockMin=Math.Min(oldRockMin,beforeRock.minY);
            range.Add(Project(dst,out afterRock));rocks.Add(afterRock);
            palm.Add(f*dst.Translation.X/-dst.Translation.Z,-f*dst.Translation.Y/-dst.Translation.Z);
            if(beforeRock.minY< -225)cuts++;
            if(afterRock.minY< -225 || afterRock.maxX>281.25f || afterRock.minX<0)now++;
        }
        Console.WriteLine("motion stone {0}, all {1}, palm {2}, cuts {3}->{4}/{5}",rocks,range,palm,cuts,now,paths.Length);
        report.WriteLine("{0}\t{1}\t{2:F1}\t{3}\t{4}\t{5:F1}\t{6:F1}\t{7:F1}\t{8:F1}\t{9:F1}\t{10:F1}\t{11:F1}\t{12}\t{13}",
             deg,oldPixels,oldHeight,pixels,cuts,rocks.minX+400,rocks.maxX+400,rocks.minY+225,rocks.maxY+225,range.minY+225,range.maxX+400,oldRockMin+225,now,paths.Length);
        Expect(now==0&&range.minY> -225,"stone/tip cut");
        Expect(range.maxX<281.25f,"5:4 guard cut");
        Expect(rocks.minX>30,"sight clearance");
        Expect(palm.maxY<218,"grip gone");
    }
    static void Stroke(float deg,StreamWriter trace) {
        Fov(deg);
        float worst=-1f,minCos=1f,minGap=9f,maxStep=0f,maxSleeve=-999f,maxGrip=0,maxRoll=0,maxSpeed=0;
        Box arm=Box.Init(),stoneRange=Box.Init(),palmRange=Box.Init();
        foreach(SwordCut direction in Enum.GetValues(typeof(SwordCut))) {
            cut=direction;
            foreach(float contact in new float[]{.15f,.23f,.365f,.395f,.40f,.54f,.583f,.72f}) {
                SwordStroke start=BladeMotion(exc,0f,contact),last=start;
                Vector3 previous=Vector3.Transform(centre,start.Transform(Matrix.Identity,Vector3.Zero));
                bool inside=false,occupied=false;
                int passes=0,covers=0;float enter=0,exit=0;
                for(int k=0;k<=1000;k++) {
                    float t=k/1000f;
                    SwordStroke now=BladeMotion(exc,t,contact);
                    maxStep=Math.Max(maxStep,(now.Blade-last.Blade).Length());
                    maxGrip=Math.Max(maxGrip,(now.Grip-last.Grip).Length());
                    Matrix grip=now.Transform(Matrix.Identity,Vector3.Zero),hand=inv*grip;
                    Check((Vector3.Transform(socket,hand)-now.Grip).Length()<.0001f,"grip slipped");
                    Check((Vector3.TransformNormal(shaft,hand)-now.Blade).Length()<.0001f,"shaft");
                    Matrix cuff=SwordStroke.Forearm(hand,socket,wrist,shoulder,f/225f,now.Reach);
                    Check(Vector3.Distance(Vector3.Transform(wrist,cuff),Vector3.Transform(wrist,hand))<.0001f,"seam");
                    Vector3 heel=Vector3.Normalize(Vector3.TransformNormal(wrist-socket,hand));
                    Vector3 forearm=Vector3.Normalize(Vector3.TransformNormal(shoulder-wrist,cuff));
                    minCos=Math.Min(minCos,Vector3.Dot(heel,forearm));
                    Vector3 end=Vector3.Transform(shoulder,cuff);
                    if (end.Y-end.Z*225/f>maxSleeve) worst=t; maxSleeve=Math.Max(maxSleeve,end.Y-end.Z*225/f);
                    foreach(float dist in new float[]{.19f,.25f,.31f}) {
                        Vector3 relative=now.Grip-now.Blade*dist-Vector3.Transform(wrist,hand);
                        minGap=Math.Min(minGap,(relative-forearm*Math.Max(0f,Vector3.Dot(relative,forearm))).Length());
                    }
                    Box rock;
                    arm.Add(Project(grip,out rock));stoneRange.Add(rock);
                    palmRange.Add(f*now.Grip.X/-now.Grip.Z,-f*now.Grip.Y/-now.Grip.Z);
                    Vector3 point=Vector3.Transform(centre,grip);
                    maxRoll=Math.Max(maxRoll,Math.Abs(now.Roll-last.Roll));
                    maxSpeed=Math.Max(maxSpeed,Vector3.Distance(previous,point));
                    previous=point;
                    if(k==1000) Check(now.Blade==start.Blade&&now.Roll==start.Roll&&now.Grip==start.Grip,"idle mismatch");
                    bool near=point.X*point.X+point.Y*point.Y<.08f*.08f;
                    if(!inside&&near)passes++;
                    inside=near;
                    bool centreHit=Covered();
                    if(!occupied&&centreHit){covers++;enter=t;}
                    if(occupied&&!centreHit)exit=t;
                    occupied=centreHit;
                    if(t==contact)Check(Math.Abs(point.X)<.0001f&&Math.Abs(point.Y)<.0001f&&centreHit,"miss");
                    if(deg==72&&contact==.583f&&(k%5==0||k==583))
                         trace.WriteLine("{0}\t{1:F3}\t{2:F1}\t{3:F2}\t{4:F2}\t{5:F2}\t{6:F2}\t{7:F2}\t{8:F2}\t{9}",
                             direction,t,t*833,400+f*point.X/-point.Z,225-f*point.Y/-point.Z,400+rock.minX,400+rock.maxX,225+rock.minY,225+rock.maxY,centreHit?1:0);
                    last=now;poses++;
                }
                if(deg==72&&contact==.583f)
                    Console.WriteLine("{0} crossings {1}, cover {2} {3:F1}..{4:F1}ms",direction,passes,covers,833*enter,833*exit);
                Expect(passes==1&&covers==1,"repeated contact "+direction+" "+contact);
            }
        }
        Console.WriteLine("FOV {0} attacks stone {1} all {2} palm {3}, cos {4:F3}, gap {5:F3}, cuff {6:F3}, step {7:F4}, grip {8:F4} worst t {9:F3}",deg,stoneRange,arm,palmRange,minCos,minGap,maxSleeve,maxStep,maxGrip,worst);
        Expect(minCos>.45f&&minGap>.17f&&maxSleeve<-.24f,"wrist or forearm");
        Console.WriteLine("FOV {0} roll delta {1:F5} speed {2:F5}",deg,maxRoll,maxSpeed);
        Expect(maxStep<.01745f&&maxGrip<.018f&&maxRoll<.008f&&maxSpeed<.026f,"blade step");
        Expect(arm.minY>-225f&&arm.maxX<281.25f,"guard or tip out of 5:4 frame");
    }
    static void Flight(float deg,NativeFirstPersonAnimationTransform[] paths){
        Fov(deg);
        float drift=0;
        var hit=BladeMotion(exc,.583f,.583f);
        foreach(var pose in paths) {
            var grip=hit.Transform(NativeFirstPersonAnimation.CameraRotation(pose.Rotation),pose.Translation);
            Box rock; Project(grip,out rock);
            var point=Vector3.Transform(centre,grip);
            drift=Math.Max(drift,f*(float)Math.Sqrt(point.X*point.X+point.Y*point.Y)/-point.Z);
            Check(Covered(),"moving impact miss");
        }
        Box range=Box.Init(),rocks=Box.Init(),palm=Box.Init();
        int n=0,clips=0,more=0;
        var anonymous=new Item{Name="weapon_excalibur_2"};
        var upper=new Item{Name="WEAPON_EXCALIBUR"};
        for(int i=0;i<=100;i++){
            float t=i*.01f;
            Check(BladeMotion(null,t,.583f).Equals(SwordStroke.Sample(t,.583f,cut)),"empty hand route");
            Check(BladeMotion(anonymous,t,.583f).Equals(BladeMotion(null,t,.583f)),"prefix overlap");
            Check(BladeMotion(upper,t,.583f).Equals(BladeMotion(exc,t,.583f)),"case sensitivity");
        }
        foreach(SwordCut direction in Enum.GetValues(typeof(SwordCut))) {
            cut=direction;
            for(int path=0;path<6;path++)for(int start=0;start<546;start+=48){
                bool occupied=false;int count=0;
                for(int k=0;k<=100;k++){
                    var pose=paths[600*path+start+k/2];
                    var now=BladeMotion(exc,k*.01f,.583f);
                    Matrix grip=now.Transform(NativeFirstPersonAnimation.CameraRotation(pose.Rotation),pose.Translation);
                    Box rock;
                    range.Add(Project(grip,out rock));rocks.Add(rock);
                    bool covered=Covered();
                    if(covered&&!occupied)count++;
                    occupied=covered;
                    if(rock.minY< -225f||rock.maxY>225f||rock.maxX>281.25f||rock.minX< -281.25f)clips++;
                    palm.Add(f*grip.Translation.X/-grip.Translation.Z,-f*grip.Translation.Y/-grip.Translation.Z);
                    n++;
                }
                if(count!=1)more++;
            }
        }
        Console.WriteLine("FOV {0} moving stone {1} all {2} palm {3}, impact drifts up to {4:F1}px, clips {5}/{6}, repeated {7}/288",deg,rocks,range,palm,drift,clips,n,more);
        Expect(more==0&&clips==0&&palm.maxY<225&&range.maxX<281.25f&&range.minX> -281.25f,"moving swings");
        foreach(float aspect in new[]{5f/4f,4f/3f,16f/10f,16f/9f,21f/9f,32f/9f}) {
            float edge=225*aspect;
            Expect(rocks.maxX<edge&&rocks.minX> -edge&&rocks.minY> -225&&rocks.maxY<225,"aspect "+aspect);
        }
    }
    static void Main(string[] args){
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        LoadModel(args[0]);
        var paths=new[]{"idle","walk","run","turn","cast","jump"}.SelectMany(s=>Motion(s,600)).ToArray();
        using(StreamWriter report=new StreamWriter(Path.Combine(args[1],"motion.tsv")))
        using(StreamWriter trace=new StreamWriter(Path.Combine(args[1],"swing.tsv"))){
            report.WriteLine("fov\tpixelsOld\ttipOld\tpixelsNew\tclippedOld\tstoneLeft\tstoneRight\tstoneTop\tstoneBottom\ttipTop\tguardRight\tstoneTopOld\tclippedNew\tsamples");
            trace.WriteLine("cut\tt\tms\tx800\ty450\tminX\tmaxX\tminY\tmaxY\tinSight");
            foreach(float v in new[]{62f,65f,68f,70f,72f,74f,76f,78f,80f}){Stance(v,paths,report);Stroke(v,trace); Flight(v,paths);}
        }
        Console.WriteLine("attack poses="+poses+" errors="+errors);Environment.ExitCode=errors==0?0:1;
    }
}
