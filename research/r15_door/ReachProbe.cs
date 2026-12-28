// Test doubles isolate the exact reach hook from the game process.
using System;
using Microsoft.Xna.Framework;
using JigLibX.Geometry;
using Magicka;
using Magicka.Levels.Triggers;
namespace Magicka {
    public enum InteractType {None,Examine,Talk,Activate}
}
namespace Magicka.Levels.Triggers {
    public sealed class Interactable {
        public int ID=-1929426305;
        public InteractType InteractType=InteractType.Examine;
    }
}
namespace MagickaFirstPerson {
    public sealed class Avatar {
        public bool Dead;
        public Vector3 Position;
        public PlayState PlayState=new PlayState();
    }
    public sealed class PlayState {
        public bool Initialized=true, IsPaused, IsInCutscene;
        public SceneLevel Level=new SceneLevel();
    }
    public sealed class SceneLevel {
        public bool Busy;
        public GameScene CurrentScene=new GameScene();
    }
    public sealed class GameScene { public string Name="sw_s4"; }
    internal static class SpireView { internal static bool Allowed=true; internal static bool Local(){return Allowed;} }
    public static class RuntimeHooks {
        static Avatar sAvatar=new Avatar();
        static bool sButtonRoute=true,sRemapped=true,sCaptureMouse=true,RenderActive=true;
        // INSERT_HOOK
        static int tests;
        static Vector3 point=new Vector3(55.9401512f,.752118766f,3.00217795f);
        static Vector3 face=new Vector3(55.3718201f,.752118766f,3.51681752f);
        static Interactable target=new Interactable();
        static void Assert(bool ok,string name){tests++; if(!ok)throw new Exception(name);}
        static Vector3 Get(){return DoorReachPoint(point,sAvatar,false,target);}
        static void Stock(string label){Assert(Get()==point,label);}
        static bool InRange(Vector3 p, Vector3 goal){
            p.Y=goal.Y=0;
            float d=Vector3.DistanceSquared(p,goal);
            return d<=.75f*.75f || d<=1f;
        }
        static void Main(){
            Vector3[] player=new Vector3[24];
            Segment[] ray=new Segment[24];
            // CAPTURES
            for(int i=13;i<=23;i++){
                sAvatar.Position=player[i];
                Vector3 p=Get();
                bool picked=Distance.PointSegmentDistanceSq(point,ray[i])<=1f;
                bool reach=InRange(sAvatar.Position,p);
                Assert(!InRange(sAvatar.Position,point),"stock reach "+i);
                Assert(reach==(i==16 || i==17 || i==21 || i==22),"reach N"+i);
                Assert(picked==(i==17 || i==18 || i==21),"picker N"+i);
                Assert((reach&&picked)==(i==17 || i==21),"cursor N"+i);
                Assert(sAvatar.Position==player[i],"position changed");
                Console.WriteLine("N{0} ray={1}, reach={2}, active V={3}",i,picked,reach,picked&&reach);
            }
            sAvatar.Position=player[17];
            Avatar a=sAvatar;
            PlayState state=a.PlayState;
            SceneLevel level=state.Level;
            GameScene room=level.CurrentScene;
            Vector3 result=Get();
            Assert(Vector3.Distance(face,result)<.000022f && result.Y==point.Y,"door collision projection");
            Assert(DoorReachPoint(point,a,true,target)==point,"facing test retained");
            Assert(DoorReachPoint(point,null,false,target)==point,"missing player");
            Assert(DoorReachPoint(point,new Avatar(),false,target)==point,"other avatar");
            Assert(DoorReachPoint(point,a,false,null)==point,"missing locator");
            sAvatar=null;Stock("no active player");sAvatar=a;
            sRemapped=false;Stock("stock controls");sRemapped=true;
            RenderActive=false;Stock("F8");RenderActive=true;
            sButtonRoute=false;Stock("not in input");sButtonRoute=true;
            sCaptureMouse=false;Stock("no capture");sCaptureMouse=true;
            a.Dead=true;Stock("death");a.Dead=false;
            a.PlayState=null;Stock("no state");a.PlayState=state;
            state.Initialized=false;Stock("loading");state.Initialized=true;
            state.IsPaused=true;Stock("menu");state.IsPaused=false;
            state.IsInCutscene=true;Stock("cinematic");state.IsInCutscene=false;
            state.Level=null;Stock("no level");state.Level=level;
            level.Busy=true;Stock("busy");level.Busy=false;
            level.CurrentScene=null;Stock("no scene");level.CurrentScene=room;
            room.Name="sw_s3";Stock("other scene");
            room.Name="SW_S4";Assert(Get()==result,"case insensitive");
            SpireView.Allowed=false;Stock("multiplayer");SpireView.Allowed=true;
            target.InteractType=InteractType.Talk;Stock("another action");target.InteractType=InteractType.Examine;
            foreach(int id in new int[]{-363342364,-1526141778,-1806088518
                }){target.ID=id;Stock("other door");}
            target.ID=-1929426305;
            Vector3 old=point;
            point=new Vector3(7.1285f,.7521f,-10.5347f);Stock("locked0");
            point=new Vector3(77.3433f,.7521f,-33.2228f);Stock("locked2");
            point=old;point.Y+=.0011f;Stock("changed level");
            point=old;
            Vector3 outward=Vector3.Normalize(new Vector3(-.74125f,0,.67123f));
            Vector3 tangent=Vector3.Cross(Vector3.Up,outward);
            a.Position=face-outward*.7f;Stock("inside");
            for(int i=0;i<200;i++){
                float s=.749f+i*.01f;
                for(int j=-130;j<=130;j++){
                    float l=j*.01f;
                    a.Position=face+outward*s+tangent*l;
                    if(Math.Abs(s*s+l*l-1f)<.0001f) continue;
                    Assert(InRange(a.Position,Get())==(s*s+l*l<1f),"1m radius");
                }
            }
            Console.WriteLine("PASS {0} checks including captured positions, controls, scene guards, exact reach",tests);
        }
    }
}
