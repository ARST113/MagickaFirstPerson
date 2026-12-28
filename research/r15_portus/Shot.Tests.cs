using System.Collections.Generic;
using System.IO;
using System;
using System.Reflection;
using System.Runtime.Serialization;
using Microsoft.Xna.Framework;
using Magicka.GameLogic.GameStates;
using Magicka.GameLogic.Entities;
using Magicka.Graphics;
using MagickaFirstPerson;
using JigLibX.Collision;
using JigLibX.Geometry;
using JigLibX.Physics;

internal static class SpeakerTest
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static Type hooks = typeof(RuntimeHooks);
    static MethodInfo frame = hooks.GetMethod("FrameCutscene", Flags);
    static object Raw(Type t) {
        object item=FormatterServices.GetUninitializedObject(t);
        GC.SuppressFinalize(item);
        return item;
    }
    static FieldInfo Find(Type type,string field) {
        while(type!=null) {
            FieldInfo info=type.GetField(field, Flags);
            if(info!=null) return info;
            type=type.BaseType;
        }
        throw new Exception(field);
    }
    static void Set(object obj,string field,object value) {
        Find(obj.GetType(),field).SetValue(obj,value);
    }
    static object Child(object parent, string field) {
        object child=Raw(Find(parent.GetType(),field).FieldType);
        Set(parent,field,child);
        return child;
    }
    static void Check(bool test, string msg) {
        if(!test) throw new Exception(msg);
    }
    static object state,camera,scene,boss;
    static Body body;
    static void SetStatic(Type t, string name,object value){Find(t,name).SetValue(null,value);}
    static object Trigger(int key,bool fired) {
        object item=Raw(typeof(Magicka.Levels.Triggers.Trigger));
        Set(item,"mHasTriggered",fired);
        ((Magicka.Levels.GameScene)scene).Triggers.Add(key,(Magicka.Levels.Triggers.Trigger)item);
        return item;
    }
    static object playerData, ending;
    static object[] leave=new object[4];
    static Magicka.StaticList<Entity> actors;
    static int checks=0;
    static Vector3 eye=new Vector3(13.983651f,1.978175f,-14.837530f);
    static Vector3 ground=new Vector3(21.2885f,.8860f,-21.5536f);
    static void Init(){
        state=Raw(typeof(PlayState));
        scene=Child(Child(state,"mLevel"),"mCurrentScene");
        Set(scene,"mName","sw_s7bf");Set(state,"mCutscene",true);
        Set(state,"mGameType",GameType.Campaign);
        Set(scene,"mTriggers",Activator.CreateInstance(Find(scene.GetType(),"mTriggers").FieldType));
        MethodInfo key = typeof(PlayState).Assembly.GetType("Magicka.Helper").GetMethod("GetHashCodeCustom");
        ending=Trigger((int)key.Invoke(null,new object[]{"boss_end"}),false);
        
        for(int i=0;i<4;i++)leave[i]=Trigger((int)key.Invoke(null,new object[]{("removePlayer"+(i+1)).ToLowerInvariant()}),false);
        camera=Raw(typeof(MagickCamera));
        Set(camera,"mCurrentBehaviour",Enum.Parse(Find(camera.GetType(),"mCurrentBehaviour").FieldType,"MoveToTarget"));
        Set(camera,"mCurrentPosition",ground);
        object manager=Child(state,"mEntityManager");
        actors=new Magicka.StaticObjectList<Entity>(12);
        Set(manager,"mEntities",actors);
        Avatar avatar=(Avatar)Raw(typeof(Avatar));playerData=Child(avatar,"mPlayer");
        Set(playerData,"mID",0);SetStatic(hooks,"sAvatar",avatar);
        boss=Raw(typeof(PlayState).Assembly.GetType("Magicka.GameLogic.Entities.Bosses.VladCharacter"));
        Set(boss,"mPlayState",state);Set(boss,"mCannotDieWithoutExplicitKill",true);Set(boss,"mHitPoints",-1f);
        body=new Body();CollisionSkin skin=new CollisionSkin(body);
        skin.AddPrimitive(new Capsule(Vector3.Zero,Matrix.Identity,.4f,.90f),1,new MaterialProperties(0f,0f,0f));
        body.CollisionSkin=skin;Set(boss,"mBody",body);Set(boss,"mCollision",skin);
        actors.Add((Entity)Raw(typeof(NonPlayerCharacter)));
        actors.Add(avatar);
        body.MoveTo(eye+new Vector3(-2,-.75f,1),Matrix.Identity);
    }
    static void Verify(string name,bool vlad,int fps){
        SetStatic(hooks,"sYaw",MathHelper.ToRadians(65));SetStatic(hooks,"sPitch",MathHelper.ToRadians(-5));
        Vector3 dst=vlad?body.Position+Vector3.Up*.61f:ground+Vector3.Up*1.15f;
        Vector3 delta=dst-eye;
        float len=(float)Math.Sqrt(delta.X*delta.X+delta.Z*delta.Z);
        float pitch=MathHelper.Clamp((float)Math.Atan2(delta.Y,len),-.52f,.52f);
        float yaw=(float)Math.Atan2(delta.X,delta.Z);
        float prev=MathHelper.ToRadians(65);
        for(int i=0;i<fps*2;i++){
            object[] a=new object[]{state,camera,eye,1f/fps,Vector3.Zero};
            frame.Invoke(null,a);
            Check((Vector3)a[2]==eye&&(Vector3)a[4]==Vector3.Zero,"moved FPS eye");
            float now=(float)Find(hooks,"sYaw").GetValue(null);
            Check(Math.Abs(MathHelper.WrapAngle(now-prev))<=2.95f/fps+.00001f,"turn speed");
            prev=now;
        }
        float endPitch=(float)Find(hooks,"sPitch").GetValue(null);
        Check(Math.Abs(MathHelper.WrapAngle(yaw-prev))<.003f&&Math.Abs(endPitch-pitch)<.003f,
            name+": target yaw/pitch "+yaw+"/"+pitch+", got "+prev+"/"+endPitch);
        ++checks;
    }
    static int Id(string name){
        return (int)typeof(PlayState).Assembly.GetType("Magicka.Helper").GetMethod("GetHashCodeCustom").Invoke(null,new object[]{name.ToLowerInvariant()});
    }
    static void Mode(string name){
        Set(camera,"mCurrentBehaviour",Enum.Parse(Find(camera.GetType(),"mCurrentBehaviour").FieldType,name));
    }
    static Vector3 seat=new Vector3(5.9021f,4.7388f,-10.2208f);
    static void Aim(Vector3 pos,float facing,bool expect,int fps){
        SetStatic(hooks,"sYaw",facing);SetStatic(hooks,"sPitch",.03490659f);
        Vector3 dst=seat+Vector3.Up*.60f;
        Vector3 d=dst-pos;
        float len=(float)Math.Sqrt(d.X*d.X+d.Z*d.Z);
        float pitch=expect?MathHelper.Clamp((float)Math.Atan2(d.Y,len),-.52f,.52f):.03490659f;
        float yaw=expect?(float)Math.Atan2(d.X,d.Z):facing;
        float prev=facing;
        for(int i=0;i<fps*2;i++){
            object[] a=new object[]{state,camera,pos,1f/fps,Vector3.Zero};
            frame.Invoke(null,a);
            Check((Vector3)a[2]==pos&&(Vector3)a[4]==Vector3.Zero,"moved FPS eye");
            float now=(float)Find(hooks,"sYaw").GetValue(null);
            Check(Math.Abs(MathHelper.WrapAngle(now-prev))<=2.95f/fps+.00001f,"turn speed");
            prev=now;
        }
        float endPitch=(float)Find(hooks,"sPitch").GetValue(null);
        Check(Math.Abs(MathHelper.WrapAngle(yaw-prev))<.003f&&Math.Abs(endPitch-pitch)<.003f,
            "death: target yaw/pitch "+yaw+"/"+pitch+", got "+prev+"/"+endPitch);
        ++checks;
    }
    static void ThroneTests(){
        int old=checks;
        Set(scene,"mName","nh_s3bf");
        object model=Child(scene,"mModel");
        Set(model,"mAnimatedLevelParts",Activator.CreateInstance(Find(model.GetType(),"mAnimatedLevelParts").FieldType));
        System.Collections.IDictionary marks=(System.Collections.IDictionary)Activator.CreateInstance(Find(model.GetType(),"mLocators").FieldType);
        Set(model,"mLocators",marks);
        object loc=Raw(typeof(PlayState).Assembly.GetType("Magicka.Levels.Locator"));
        Set(loc,"Transform",Matrix.CreateTranslation(seat));
        marks.Add(Id("dialog_death"),loc);
        object enter=Trigger(Id("Move to the throne"),false),fight=Trigger(Id("dialogDone"),false),
          outro=Trigger(Id("dialogoutro"),false),exit=Trigger(Id("ExitMove"),false);
        Vector3 q12=new Vector3(4.742424f,3.554076f,3.685150f),q13=new Vector3(4.590425f,4.197125f,-2.375494f);
        Mode("FollowPlayers");
        float face=-2.70526f;
        Aim(q12,face,false,60); // earlier Vlad
        Set(enter,"mHasTriggered",true);
        Aim(q12,face,true,60);Aim(q13,face,true,60);
        Set(state,"mGameType",GameType.Challenge);Aim(q13,face,false,60);Set(state,"mGameType",GameType.Campaign);
        marks.Clear();Aim(q13,face,false,60);marks.Add(Id("dialog_death"),loc);
        foreach(int fps in new int[]{20,30,60,120})foreach(Vector3 p in new Vector3[]{
          q12,q13,new Vector3(6.9097f,4.197f,-3.0075f),new Vector3(9.2266f,4.197f,-3.0075f),new Vector3(2.515f,4.197f,-3.0075f)}){
          for(int i=0;i<16;i++)Aim(p,MathHelper.Pi*i/8f,true,fps);
        }
        Set(fight,"mHasTriggered",true);Aim(q13,face,false,60);
        Set(state,"mCutscene",false);Aim(q13,face,false,60);Set(state,"mCutscene",true);
        Mode("Locked");Set(outro,"mHasTriggered",true);Aim(q13,face,true,60);
        Mode("MoveToTarget");
        foreach(int fps in new int[]{20,30,60,120})foreach(float dist in new float[]{1.1f,3.8f,16f})for(int i=0;i<16;i++){
            float a=i*MathHelper.Pi/8;
            Vector3 p=seat+new Vector3((float)Math.Sin(a)*dist,-.55f,(float)Math.Cos(a)*dist);
            Aim(p,a,true,fps);
        }
        Set(exit,"mHasTriggered",true);Verify("post exit fallback",false,60);
        Console.WriteLine("PASS {0} Death throne cases, Q12/Q13, all four approaches, dialogue exit, camera lock, 20/30/60/120 fps.",checks-old);
    }


static void PushFrame(Vector3 pos,float dt) {
        object[] args=new object[]{state,camera,pos,dt,Vector3.Zero};
        frame.Invoke(null,args);
        Check((Vector3)args[2]==pos&&(Vector3)args[4]==Vector3.Zero,"displaced player or camera");
    }
    static void SetAngles(float yaw,float pitch) {
        SetStatic(hooks,"sYaw",yaw);
        SetStatic(hooks,"sPitch",pitch);
    }
    static float Angle(string field){return (float)Find(hooks,field).GetValue(null);}
    static void VerifyNoJump(string name,Vector3 pos){
        SetAngles(-.46f,.33f);
        PushFrame(pos,.01f);
        Check(Math.Abs(MathHelper.WrapAngle(Angle("sYaw")+.46f))<.0296f&&Math.Abs(Angle("sPitch")-.33f)<.0296f,name+": unexpected jump");
    }
    static object Point(Vector3 pos) {
        object item=Raw(typeof(PlayState).Assembly.GetType("Magicka.Levels.Locator"));
        Set(item,"Transform",Matrix.CreateTranslation(pos));
        return item;
    }
    static void PortusTests(){
        Vector3[] start={new Vector3(-7.813700000f,0.531900000f,6.964900000f),new Vector3(-6.836300000f,0.531900000f,7.942300000f),new Vector3(-5.716300000f,0.531900000f,9.062400000f),new Vector3(-8.763000000f,0.531900000f,6.015700000f)};
        Vector3 before=new Vector3(14.014442444f,1.931812286f,-17.136930466f),arrival=new Vector3(-7.813683987f,1.980007052f,6.964941978f),after=new Vector3(-7.813683987f,1.979999065f,6.964941978f),spawn=new Vector3(25.288500000f,0.886000000f,-22.553600000f);
        Mode("MoveToTarget");
        object model=Child(scene,"mModel");
        Set(model,"mAnimatedLevelParts",Activator.CreateInstance(Find(model.GetType(),"mAnimatedLevelParts").FieldType));
        System.Collections.IDictionary pts=(System.Collections.IDictionary)Activator.CreateInstance(Find(model.GetType(),"mLocators").FieldType);
        Set(model,"mLocators",pts);
        for(int i=0;i<4;i++) pts.Add(Id("start"+i),Point(start[i]));
        pts.Add(Id("boss_spawn"),Point(spawn));
        Set(playerData,"mID",0);
        Set(leave[0],"mHasTriggered",true);
        SetAngles(-0.1970001012f,0.0185024682f);
        // Activate old clock from V12, but instantaneous position from V13.
        PushFrame(arrival,1f/60f);
        Console.WriteLine("V12 -> first V13 frame yaw {0:F6} pitch {1:F6} vs settled V14 {2:F6} {3:F6}",
            MathHelper.ToDegrees(Angle("sYaw")),MathHelper.ToDegrees(Angle("sPitch")),MathHelper.ToDegrees(2.3460628986f),MathHelper.ToDegrees(0.0013733532f));
#if BASELINE
        Check(Math.Abs(MathHelper.WrapAngle(Angle("sYaw")-2.3460628986f))>2f,"old transition not reproduced");
        SetAngles(1.6696457863f,0.0015788662f);
        PushFrame(arrival,1f/60f);
        Check(Math.Abs(MathHelper.WrapAngle(Angle("sYaw")-2.3460628986f))>.56f,"old intermediate angle not reproduced");
        Console.WriteLine("PASS reproduced obsolete rotation on R15w");
#else
        Check(Math.Abs(Angle("sYaw")-2.3460628986f)<.00001f && Math.Abs(Angle("sPitch")-0.0013733532f)<.00001f,"V13 cut");
        PushFrame(after,.05f);
        Check(Math.Abs(Angle("sYaw")-2.3460628986f)<.00001f && Math.Abs(Angle("sPitch")-0.0013733532f)<.00001f,"V14 drift");
        VerifyNoJump("prewarp",before);
        VerifyNoJump("other slot",start[1]+Vector3.Up*1.45f);
        VerifyNoJump("outside arrival radius",arrival+Vector3.UnitX*.6f);
        Set(ending,"mHasTriggered",false); VerifyNoJump("intro",arrival); Set(ending,"mHasTriggered",true);
        Set(leave[0],"mHasTriggered",false); VerifyNoJump("first line",arrival);
        Set(leave[1],"mHasTriggered",true); VerifyNoJump("other player already removed",arrival);
        Set(leave[1],"mHasTriggered",false); Set(leave[0],"mHasTriggered",true);
        Set(state,"mCutscene",false); VerifyNoJump("free camera",arrival); Set(state,"mCutscene",true);
        Set(state,"mGameType",GameType.Challenge); VerifyNoJump("challenge",arrival); Set(state,"mGameType",GameType.Campaign);
        Set(scene,"mName","sw_s6"); VerifyNoJump("wrong scene",arrival); Set(scene,"mName","sw_s7BF");
        pts.Remove(Id("boss_spawn")); VerifyNoJump("missing boss_spawn",arrival);pts.Add(Id("boss_spawn"),Point(spawn));
        pts.Remove(Id("start0")); VerifyNoJump("missing start0",arrival);pts.Add(Id("start0"),Point(start[0]));
        Set(playerData,"mID",4);VerifyNoJump("bad id",arrival);
        Set(leave[0],"mHasTriggered",false);
        int angles=0;
        for(int i=0;i<4;i++){
            Set(playerData,"mID",i);
            Set(leave[i],"mHasTriggered",true);
            foreach(string mode in new string[]{"MoveToTarget","FollowPlayers","FollowEntity"}){
              Mode(mode);
              foreach(float dt in new float[]{0f,1f/20f,1f/30f,1f/60f,1f/120f,.14f}){
                foreach(float initial in new float[]{-3.1f,0f,3.1f,-0.1970001012f,1.6696457863f}){
                   SetAngles(initial,-.45f);
                   Vector3 pos=start[i]+Vector3.Up*1.4481f;
                   Vector3 ray=ground+Vector3.Up*1.15f-pos;
                   PushFrame(pos,dt);
                   Check(Math.Abs(Angle("sYaw")-(float)Math.Atan2(ray.X,ray.Z))<.00001f&&
                       Math.Abs(Angle("sPitch")-(float)Math.Atan2(ray.Y,Math.Sqrt(ray.X*ray.X+ray.Z*ray.Z)))<.00001f,"heading after warp");
                   angles++;
                }
              }
            }
            Set(leave[i],"mHasTriggered",false);
        }
        Console.WriteLine("PASS {0} Portus shots, V12/V13/V14, 12 exclusions, 4 players, 3 camera modes, 0 to 140ms.",angles);
#endif
        Set(leave[0],"mHasTriggered",false);
        Set(playerData,"mID",0);
        Mode("MoveToTarget");
    }

    public static void Main() {
        try { VerifyAll(); }
        catch (Exception ex) { Console.WriteLine(ex.ToString()); Environment.ExitCode=1; }
    }
    static void VerifyAll(){
        Init();
        Verify("intro",false,60);
        Set(ending,"mHasTriggered",true);
        Verify("no actor",false,60);
        actors.Add((Entity)boss);Verify("P23",true,60);
        Set(state,"mGameType",GameType.Challenge);Verify("mode",false,60);Set(state,"mGameType",GameType.Campaign);
        Set(scene,"mName","sw_s6");Verify("other room",false,60);Set(scene,"mName","sw_s7BF");
        Set(boss,"mPlayState",null);Verify("stale",false,60);Set(boss,"mPlayState",state);
        Set(boss,"mCannotDieWithoutExplicitKill",false);Verify("deinitialized",false,60);Set(boss,"mCannotDieWithoutExplicitKill",true);
        Set(state,"mCutscene",false);SetStatic(hooks,"sYaw",.18f);
        frame.Invoke(null,new object[]{state,camera,eye,.05f,Vector3.Zero});
        Check((float)Find(hooks,"sYaw").GetValue(null)==.18f,"combat takeover");Set(state,"mCutscene",true);
        for(int j=0;j<4;j++){
            Set(playerData,"mID",j);
            Set(leave[(j+1)%4],"mHasTriggered",true);
            Verify("other player",true,60);Set(leave[(j+1)%4],"mHasTriggered",false);
            Set(leave[j],"mHasTriggered",true);Verify("P24/P25",false,60);Set(leave[j],"mHasTriggered",false);
        }
        Console.WriteLine("PASS intro, fight, boss_end, all 4 local exit triggers, wrong mode/room, absent and stale actors");
        Set(playerData,"mID",0);
        foreach(int fps in new int[]{20,30,60,120})foreach(float dist in new float[]{.65f,1.1f,1.5f,3.8f,16f})for(int i=0;i<16;i++){
            float a=MathHelper.ToRadians(65)+i*MathHelper.Pi/8;
            body.MoveTo(eye+new Vector3((float)Math.Sin(a)*dist,-.75f,(float)Math.Cos(a)*dist),Matrix.Identity);
            Verify("angle "+i+" d"+dist,true,fps);
        }
        Console.WriteLine("PASS {0} scenes and angular cases, no camera displacement, 20/30/60/120 FPS, all 16 directions, 0.65 to 16m, <= 2.95 rad/s.",checks);
        PortusTests();
        ThroneTests();
    }
}



