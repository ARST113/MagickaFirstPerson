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
    static Vector3 eye=new Vector3(55.104912f,1.741488f,-24.811525f);
    const float prior=-.325326055f;
    static object state,camera,scene;
    static float Run(string room,string mode) {
        Set(scene,"mName",room);
        Set(camera,"mCurrentBehaviour",Enum.Parse(Find(camera.GetType(),"mCurrentBehaviour").FieldType,mode));
        hooks.GetField("sYaw",Flags).SetValue(null,prior);
        hooks.GetField("sPitch",Flags).SetValue(null,.0671933f);
        for(int i=0;i<90;++i) frame.Invoke(null,new object[]{state,camera,eye,1f/60f});
        return RuntimeHooks.ViewYaw;
    }
    static void Expect(string room,string mode,float value,string label) {
        float actual=Run(room,mode);
        Console.WriteLine("{0} {1} {2}: {3:F2} degrees",room,mode,label,actual*180.0/Math.PI);
        Check(Math.Abs(MathHelper.WrapAngle(actual-value))<.002f,label);
    }
    public static void Main(string[] args) {
        Assembly asm=typeof(PlayState).Assembly;
        state=Raw(typeof(PlayState));
        scene=Child(Child(state,"mLevel"),"mCurrentScene");
        camera=Raw(typeof(MagickCamera));
        Set(camera,"mCurrentPosition",new Vector3(45.3699f,2.6412f,4.0492f));
        Type dm=asm.GetType("Magicka.GameLogic.UI.DialogManager",true);
        FieldInfo singleton=Find(dm,"mSingelton");
        Check(singleton.GetValue(null)==null,"no manager on boot");
        Expect("md_s2","FollowPlayers",prior,"no dialog");
        Check(singleton.GetValue(null)==null,"must not construct UI");
        object manager=Raw(dm); singleton.SetValue(null,manager);
        object box=Child(manager,"mCutsceneText");
        Set(manager,"mDrawCutsceneText",true);
        Type interact=Find(dm,"mActiveInteracts").FieldType.GetElementType();
        Array active=Array.CreateInstance(interact,8);
        active.SetValue(Raw(interact),3);
        Set(manager,"mActiveInteracts",active);
        Set(manager,"mCutsceneInteract",3);
        Set(box,"mGrow",true);
        Expect("md_s2","MoveToTarget",prior,"no actor");
        object npc=Raw(typeof(NonPlayerCharacter));
        Set(npc,"mPlayState",state);
        Body body=new Body();
        body.MoveTo(new Vector3(60.1309f,.98f,-27.2883f), Matrix.Identity);
        CollisionSkin skin=new CollisionSkin(body);
        skin.AddPrimitive(new Capsule(Vector3.Zero,Matrix.Identity,.4f,1.2f),1,new MaterialProperties(0f,0f,0f));
        body.CollisionSkin=skin;
        Set(npc,"mBody",body);
        Set(npc,"mCollision",skin);
        Set(box,"mOwner",npc);
        float target=(float)Math.Atan2(60.1309f-eye.X,-27.2883f-eye.Z);
        if(args.Length>0) {
            Expect("md_s2","MoveToTarget",prior,"unpatched R13e still aiming at camera_lock");
            Check(Math.Abs(RuntimeHooks.ViewPitch-.067193314f)<.00001f,"recorded pitch");
            return;
        }
        Expect("md_s2","MoveToTarget",target,"active owner over stale target");
        Expect("md_s2","FollowPlayers",target,"active owner after release");
        Set(camera,"mCurrentPosition",eye+new Vector3(0,0,10));
        Expect("wc_s1","FollowPlayers",prior,"lecture unchanged");
        Expect("wc_s2","MoveToTarget",prior,"dungeon unchanged");
        Expect("wc_s5","MoveToTarget",0f,"scripted captain and troll");
        Expect("md_s2","FollowEntity",0f,"authored follow untouched");
        Set(npc,"mDead",true);
        Expect("md_s2","FollowPlayers",prior,"dead actor");
        Set(npc,"mDead",false);
        Set(manager,"mDrawCutsceneText",false);
        Expect("md_s2","MoveToTarget",0f,"dialog ended");
        Set(manager,"mDrawCutsceneText",true);
        active.SetValue(null,3);
        Expect("md_s2","FollowPlayers",prior,"EndAll fading box");
        Console.WriteLine("PASS synthetic CLR2 native state, no graphics or game entry");
    }
}



