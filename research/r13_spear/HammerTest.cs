using System;
using System.IO;
using Microsoft.Xna.Framework;
using FirstPersonMod.Research.Hands;
class HammerTest {
 static void Check(bool a,string s){if (!a) throw new Exception(s);}
 static Vector3 v(BinaryReader r){return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
 static Vector3 unit(Vector3 a){return Vector3.Normalize(a);}
 static float angle(Vector3 a,Vector3 b){return MathHelper.ToDegrees((float)Math.Acos(MathHelper.Clamp(Vector3.Dot(unit(a),unit(b)),-1,1)));}
 static void Main(){
  System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
  Vector3[] geo=new Vector3[100];
  Vector3 head=Vector3.Zero,front=Vector3.Zero;
  using (BinaryReader br=new BinaryReader(File.OpenRead("warhammer_0.bin"))){
    br.BaseStream.Position=0x2d5;
    Vector3 axis=unit(v(br));
    Matrix orient=Matrix.CreateFromAxisAngle(unit(Vector3.Cross(axis,Vector3.Up)),(float)Math.Acos(Vector3.Dot(axis,Vector3.Up)));
    br.BaseStream.Position=0x34d;
    Check(br.ReadInt32()==4000,"stride");
    Vector3 min=new Vector3(1),max=-min;
    for(int n=0;n<100;n++){
      Vector3 a=v(br); br.BaseStream.Position+=28;
      if(a.Z<-.28f){min=Vector3.Min(a,min);max=Vector3.Max(a,max);}
      geo[n]=Vector3.TransformNormal(a,orient)*1.1628f;
    }
    head=Vector3.TransformNormal((min+max)*.5f,orient)*1.1628f;
    front=Vector3.TransformNormal(Vector3.Forward,orient);
    Check((head-new Vector3(-.00081f,.96841f,-.32820f)).Length()<.0001f,"striking centre");
    Console.WriteLine("flat head {0}, +Y aligned face {1}",head,front);
  }
  Vector3 socket=new Vector3(.890f,1.358f,-.087f),wrist=new Vector3(.793f,1.358f,-.065f),shoulder=new Vector3(.287f,1.358f,-.039f);
  Matrix local=SwordStroke.GripSpace(socket,wrist,new Vector3(-.222f,0f,-.975f));
  int checks=0;
  using(StreamWriter w=new StreamWriter("track.csv")){
   w.WriteLine("contact,t,ms,hitX,hitY,hitZ,x1280,y720,roll,palmArmCos,reach");
   foreach(float contact in new float[]{.15f,.23f,.365f,.395f,.40f,.54f,.72f}) {
    SwordStroke ready=SwordStroke.Sample(0f,contact),end=SwordStroke.Hammer(1f,contact);
    Check(ready.Grip==end.Grip&&ready.Blade==end.Blade&&ready.Roll==end.Roll,"idle");
    SwordStroke prev=ready;
    Vector3 last=Vector3.Transform(head,ready.Transform(Matrix.Identity,Vector3.Zero));
    float mindot=1,mingap=9,maxangle=0,maxY=-9,maxSleeve=-9,maxshift=0,maxrot=0,maxvel=0,impactCos=1;
    float minX=1280f,maxX=0f,minY=720f,maxPy=0f;
    int passes=0;
    bool inside=false;
    for(int k=0;k<=1000;k++){
      float t=k/1000f;
      SwordStroke s=SwordStroke.Hammer(t,contact);
      Matrix grip=s.Transform(Matrix.Identity,Vector3.Zero),hand=local*grip;
      Vector3 impact=Vector3.Transform(head,grip);
      float x=640+495.5f*impact.X/-impact.Z,y=360-495.5f*impact.Y/-impact.Z;
      minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxPy=Math.Max(maxPy,y);
      Vector3 normal=Vector3.TransformNormal(front,grip);
      Vector3 pivot=Vector3.Transform(wrist,hand);
      Check((Vector3.Transform(socket,hand)-s.Grip).Length()<.0001f,"slip");
      Vector3 heel=unit(pivot-s.Grip);
      float dose=0;
      foreach(float fov in new float[]{62,72,80}){
        float projY=1/(float)Math.Tan(MathHelper.ToRadians(fov)*.5f);
        Matrix cuff=SwordStroke.Forearm(hand,socket,wrist,shoulder,projY,s.Reach);
        Vector3 arm=unit(Vector3.TransformNormal(shoulder-wrist,cuff));
        Check((Vector3.Transform(wrist,cuff)-pivot).Length()<.0001f,"wrist seam");
        dose=Vector3.Dot(arm,heel); mindot=Math.Min(mindot,dose);
        Vector3 endPt=Vector3.Transform(shoulder,cuff);
        maxSleeve=Math.Max(maxSleeve,endPt.Y-endPt.Z/projY);
        foreach(float dist in new float[]{.19f,.25f,.31f,.37f,.444f}) {
           Vector3 rel=s.Grip-dist*s.Blade-pivot;
           mingap=Math.Min(mingap,(rel-arm*Math.Max(0,Vector3.Dot(rel,arm))).Length());
        }
      }
      foreach(Vector3 pt in geo){
        Vector3 h=Vector3.Transform(pt,grip);
        maxY=Math.Max(maxY,h.Y/-h.Z);
        Check(h.Z<-.1f,"near plane");
      }
      if(k>0) {
        maxangle=Math.Max(maxangle,angle(prev.Blade,s.Blade));
        maxrot=Math.Max(maxrot,Math.Abs(prev.Roll-s.Roll));
        maxshift=Math.Max(maxshift,(prev.Grip-s.Grip).Length());
        maxvel=Math.Max(maxvel,(impact-last).Length());
      }
      if(t==contact){
        Check(Math.Abs(impact.X)<.001f&&Math.Abs(impact.Y)<.001f,"flat face misses");
        impactCos=Vector3.Dot(normal,unit(impact-last));
      }
      bool here=impact.X*impact.X+impact.Y*impact.Y<.08f*.08f;
      if (here&&!inside)++passes;
      inside=here;
      if((contact==.365f||contact==.395f)&&(k%5==0||contact==t))
       w.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10}",contact,t,t*500,impact.X,impact.Y,impact.Z,x,y,s.Roll,dose,s.Reach);
      prev=s; last=impact;
      ++checks;
    }
    Console.WriteLine("ct {0} cos impact={1:F3} wrist={2:F3} gap={3:F3} sleeve={4:F3} top={5:F3} X={6:F1}..{7:F1} Y={8:F1}..{9:F1} max blade={10:F2} shift={11:F3} roll={12:F4} speed={13:F3} passes={14}",contact,impactCos,mindot,mingap,maxSleeve,maxY,minX,maxX,minY,maxPy,maxangle,maxshift,maxrot,maxvel,passes);
    Check(passes==1 && impactCos>.96f,"striking path");
    Check(mindot>.45f && mingap>.17f && maxSleeve<-.24f,"wrist or open sleeve");
    Check(maxY<(float)Math.Tan(MathHelper.ToRadians(31)),"head above frame at FOV 62");
    Check(maxangle<1 && maxshift<.018f && maxrot<.008f && maxvel<.026f,"jerk");
    SwordStroke lift=SwordStroke.Hammer(contact*.37f,contact),pause=SwordStroke.Hammer(contact*.56f,contact);
    Check(lift.Grip==pause.Grip && lift.Blade==pause.Blade && lift.Roll==pause.Roll,"no wind hold");
    Check(minY<200 && maxPy>450 && minX>500 && maxX<915,"hammer bounds");
    Check(SwordStroke.Hammer(contact+.10f,contact).Grip.Y<-.7f,"missing overshoot");
   }
  }
  Console.WriteLine("poses="+checks);
 }
}
