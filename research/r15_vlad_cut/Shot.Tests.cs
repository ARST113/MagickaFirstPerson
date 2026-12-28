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
    public static void Main(){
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
    }
}


