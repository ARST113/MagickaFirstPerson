using System;
using JigLibX.Geometry;
using Microsoft.Xna.Framework;
namespace MagickaFirstPerson {
public static class RuntimeHooks {
    private static bool sButtonRoute = true, sRemapped = true;
    private static object sController = new object();
    private static FpsButtons sButtons = new FpsButtons();
    private static bool FpsLayout { get {return true;} }
    // INSERT_RUNTIME
    // Signatures only, required to run the pre-existing IL router.
    public static void NativeMouseDirection(object avatar, Vector2 v, bool b) {}
    public static void NativeMouseMove(object avatar) {}
    public static void NativeMouseVisible(object game, bool visible) {}
    public static void NativeMouseWarp(int x,int y,object controller) {}
    public static int BoostButtonIcon(int icon,int none){return icon;}
    public static void BeforeInput(object source) {}
    public static void AfterInput(object source,float delta) {}
    static int n;
    static void Check(bool ok,string reason){n++; if (!ok) throw new Exception(reason);}
    static void Tick(bool l,bool r,bool self,bool use,bool shift,bool cursor){
        sRearTrigger=false;
        sButtons.Update(l,r,self,use,shift,cursor);
    }
    static void Idle(){ Tick(false,false,false,false,false,false); }
    static float Dist(Vector3 p,Segment ray){return TriggerDistance(p,ray,sController,2f);}
    static void Main(){
        Segment h1=new Segment(new Vector3(-66.0725555f,27.1233902f,-358.4686279f), new Vector3(-0.9848433f,-0.1045285f,-0.1384107f) * 100f);
        Segment h2=new Segment(new Vector3(-67.9899902f,27.1239281f,-358.7722778f), new Vector3(-0.9157687f,-0.3746066f,-0.1450435f) * 100f);
        Segment h3=new Segment(new Vector3(-67.9899902f,27.1239281f,-358.7722778f), new Vector3(0.9846578f,-0.0174524f,0.1736218f) * 100f);
        Segment h4=new Segment(new Vector3(-45.9794388f,27.2338619f,-381.7545166f), new Vector3(0.0690776f,-0.1391731f,-0.9878559f) * 100f);
        Vector3 p = new Vector3(-69.3449f,26.1958f,-358.9839f);
        Idle();
        Segment[] captures={h1,h2,h3,h4};
        for(int i=0;i<captures.Length;i++){
            Idle();
            Segment ray=captures[i];
            float d=Distance.PointSegmentDistanceSq(p,ray), result=Dist(p,ray);
            Console.WriteLine("H{0} ray distance {1:F4} / 2.0, rejected {2}",i+1,Math.Sqrt(d),sRearTrigger);
            Check(i==2?float.IsPositiveInfinity(result):result==d,"H"+(i+1));
        }
        // Current click sees a stale positive aim cursor when the player turns.
        Tick(true,false,false,false,false,true);
        Check(!RouteButton(false,13,0),"native use branch expected before picking");
        Dist(p,h3);
        Check(ResolveRearPress(false,false)&&sButtons.Attacking,"fresh turn must swing");
        Check(RouteButton(false,11,1),"Move press reaches Attack()");
        Tick(true,false,false,false,false,true);
        Check(RouteButton(false,13,0)&&!RouteButton(false,11,1),"hold melee without repeat press");
        Idle();
        Check(RouteButton(false,13,0)&&RouteButton(false,11,2),"release stays melee");
        Idle();
        Tick(true,false,false,false,false,true); Dist(p,h3);
        Check(!ResolveRearPress(false,true)&&!sButtons.Attacking,"front target wins");
        Tick(true,false,false,false,false,true); Dist(p,h3);
        Check(!ResolveRearPress(false,false)&&!sButtons.Attacking,"held interaction must not switch");
        Idle(); Idle();
        Tick(false,false,false,true,false,false);
        Check(Dist(p,h3)<4f&&!sRearTrigger&&RouteUse(false,true)&&!sButtons.UseFallback,"explicit V remains available");
        Check(!ResolveRearPress(false,false),"V never attacks");
        Idle();
        Tick(false,false,false,true,false,false);
        Check(!RouteUse(false,false)&&sButtons.UseFallback&&Dist(p,h4)>4f,"ordinary V fallback and no extended reach");
        Idle();
        Tick(false,true,false,false,true,true); Dist(p,h3);
        Check(ResolveRearPress(RouteButton(false,13,0),false)&&!sButtons.Attacking,"area preserved");
        Idle(); Idle();
        Tick(false,false,true,false,false,true); Dist(p,h3);
        Check(!ResolveRearPress(false,false)&&RouteButton(false,9,1),"self preserved");
        Idle();
        Check(TriggerDistance(p,h3,new object(),2f)<4f,"another controller");
        sButtonRoute=false; Check(Dist(p,h3)<4f,"stock layout");
        sButtonRoute=true; sRemapped=false; Check(Dist(p,h3)<4f,"inactive");
        sRemapped=true;
        for(int y=-75;y<=75;y+=15) for(int x=-180;x<=180;x+=5){
            Idle();
            double a=x*Math.PI/180.0,b=y*Math.PI/180.0;
            Vector3 dir=new Vector3((float)(Math.Sin(a)*Math.Cos(b)),(float)Math.Sin(b),(float)(Math.Cos(a)*Math.Cos(b)));
            Segment ray=new Segment(Vector3.Zero,dir*100f);
            Vector3 t=new Vector3(0,-.8f,1);
            float d=Distance.PointSegmentDistanceSq(t,ray);
            Check(d<4f,"fixture radius");
            Check((Math.Abs(x)>90)?float.IsPositiveInfinity(Dist(t,ray)):Dist(t,ray)==d,"hemisphere");
            Check(Dist(Vector3.Zero,ray)==0,"standing on origin");
        }
        Console.WriteLine("PASS {0} checks with native JigLibX, real captures, turn, hold, release, V, other targets, casting",n);
    }
}
}
