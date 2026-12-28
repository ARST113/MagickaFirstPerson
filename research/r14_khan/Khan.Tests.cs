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
    static Vector3 player=new Vector3(-.22407542f,1.5656189f,-17.667675f);
    static Vector3 faceDir;
    static Vector3 entry;
    static void SetStatic(Type t, string name,object value){Find(t,name).SetValue(null,value);}
    static object Trigger(int key,bool fired) {
        object item=Raw(typeof(Magicka.Levels.Triggers.Trigger));
        Set(item,"mHasTriggered",fired);
        ((Magicka.Levels.GameScene)scene).Triggers.Add(key,(Magicka.Levels.Triggers.Trigger)item);
        return item;
    }
    static void Init(string root) {
        state=Raw(typeof(PlayState));
        scene=Child(Child(state,"mLevel"),"mCurrentScene");
        Set(scene,"mName","bf_s4BF"); Set(state,"mCutscene",true);
        Set(scene,"mTriggers",Activator.CreateInstance(Find(scene.GetType(),"mTriggers").FieldType));
        camera=Raw(typeof(MagickCamera));
        Set(camera,"mCurrentBehaviour",Enum.Parse(Find(camera.GetType(),"mCurrentBehaviour").FieldType,"FollowPlayers"));
        object model=Child(scene,"mModel");
        Set(model,"mAnimatedLevelParts",Activator.CreateInstance(Find(model.GetType(),"mAnimatedLevelParts").FieldType));
        Set(model,"mForceFields",Array.CreateInstance(Find(model.GetType(),"mForceFields").FieldType.GetElementType(),0));
        CollisionSkin walls=new CollisionSkin(null);
        List<Vector3> v=new List<Vector3>();
        List<TriangleVertexIndices> f=new List<TriangleVertexIndices>();
        foreach(string row in File.ReadAllLines(root+"/physics.txt")){
            string[] p=row.Split(' ');
            if(p[0]=="v")v.Add(new Vector3(float.Parse(p[1]),float.Parse(p[2]),float.Parse(p[3])));
            if(p[0]=="f"){TriangleVertexIndices tri=new TriangleVertexIndices();tri.I0=int.Parse(p[1])-1;tri.I1=int.Parse(p[2])-1;tri.I2=int.Parse(p[3])-1;f.Add(tri);}
        }
        TriangleMesh mesh=new TriangleMesh();
        mesh.CreateMesh(v,f,16,2f);
        walls.AddPrimitive(mesh,1,new MaterialProperties(1f,1f,1f));
        walls.ApplyLocalTransform(JigLibX.Math.Transform.Identity);
        Set(model,"mCollisionSkin",walls);
        boss=Raw(typeof(NonPlayerCharacter));
        Set(boss,"mPlayState",state);
        body=new Body();
        CollisionSkin skin=new CollisionSkin(body);
        skin.AddPrimitive(new Capsule(Vector3.Zero,Matrix.Identity,.95f,.01f),1,new MaterialProperties(0f,0f,0f));
        body.CollisionSkin=skin;
        Set(boss,"mBody",body);
        Set(boss,"mCollision",skin);
        Dictionary<int,Entity> dict=new Dictionary<int,Entity>();
        dict.Add(-749879664,(Entity)boss);
        SetStatic(typeof(Entity),"mUniqueEntities",dict);
        SetStatic(hooks,"sYaw",2.330512f);SetStatic(hooks,"sPitch",-.05292128f);
    }
    static void Move(Vector3 p,float yaw){
        Matrix turn=Matrix.CreateRotationY(yaw);
        body.MoveTo(p,turn);
        faceDir=turn.Forward;
    }
    static Vector3 Frame(Vector3 input,bool changed){
        object[] args=new object[]{state,camera,input,1f/60f,Vector3.Zero};
        frame.Invoke(null,args);
        Vector3 eye=(Vector3)args[2],look=(Vector3)args[4];
        if(!changed){
            Check(eye==input && look==Vector3.Zero,"unexpected camera takeover");
        } else {
            Check(eye!=input && Math.Abs(look.Length()-1)<.0001f,"no farewell shot");
            Check(Vector3.Dot(look,Vector3.Normalize(body.Position+Vector3.Up*.32f-eye))>.9999f,"bad focus");
            Check(RuntimeHooks.ViewYaw==2.330512f && RuntimeHooks.ViewPitch==-.05292128f,"angles changed");
        }
        return eye;
    }
    static string V(Vector3 p){return p.X.ToString("R")+" "+p.Y.ToString("R")+" "+p.Z.ToString("R");}
    public static void Main(string[] args){
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        string root=args[0];
        Init(root);
        Move(player+new Vector3(.82f,-.61f,-.78f),-.81f+MathHelper.Pi);
        object talk=Trigger(851823126,false),done=Trigger(-1340885846,false),skip=Trigger(220428229,false);
        Frame(player,false);
        Set(talk,"mHasTriggered",true);
        entry=Frame(player,true);
        Check(Frame(new Vector3(-10,1.8f,-37),true)==entry,"near/far");
        Set(skip,"mHasTriggered",true); Frame(player,false); Set(skip,"mHasTriggered",false);
        Set(done,"mHasTriggered",true); Frame(player,false); Set(done,"mHasTriggered",false);
        Set(scene,"mName","bf_s3"); Frame(player,false);Set(scene,"mName","bf_s4bf");
        Set(state,"mCutscene",false);Frame(player,false);Set(state,"mCutscene",true);
        Set(boss,"mDead",true);Frame(player,false);Set(boss,"mDead",false);
        Set(boss,"mPlayState",null);Frame(player,false);Set(boss,"mPlayState",state);
        Console.WriteLine("PASS intro, near/far, skip, Vlad, other room, gameplay, dead, stale actor; yaw and pitch preserved");
        int count=0,alt=0;
        using(StreamWriter w=new StreamWriter(root+"/shots.txt")){
            foreach(string row in File.ReadAllLines(root+"/positions.txt")){
                string[] p=row.Split(' ');
                Vector3 pos=new Vector3(float.Parse(p[0]),float.Parse(p[1]),float.Parse(p[2]));
                foreach(float fov in new float[]{55,78,110}){
                    SetStatic(hooks,"sFov",MathHelper.ToRadians(fov));
                    for(int i=0;i<16;i++){
                        Move(pos,MathHelper.Pi*i/8f);
                        Vector3 eye=Frame(player,true);
                        if(Vector3.Dot(Vector3.Normalize(eye-pos),faceDir)<.9f)alt++;
                        count++;
                        w.WriteLine(V(pos)+" "+V(faceDir)+" "+fov+" "+V(eye));
                    }
                }
            }
        }
        Console.WriteLine("PASS {0} native GameScene.SegmentIntersect shots, {1} significantly angled",count,alt);
    }
}
