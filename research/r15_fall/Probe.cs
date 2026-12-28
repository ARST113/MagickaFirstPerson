// Isolated test doubles for the code extracted from the patched source by Verify.ps1.
// Build references XNA only. No output library, mod hooks or game assembly are loaded.
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Magicka.GameLogic.Entities.CharacterStates;
using Magicka.Levels;
using Magicka.Graphics;
using Magicka.Network;
namespace Magicka.GameLogic.Entities.CharacterStates
{
    class IdleState {}
    class MoveState {}
    class PushedState {}
    class DeadState {}
}
namespace Magicka.Network
{
    public enum NetworkState { Offline,Client }
    public class NetworkManager
    {
        static readonly NetworkManager instance = new NetworkManager();
        public static NetworkManager Instance {get {return instance;}}
        public NetworkState Mode;
        public NetworkState State {get {return Mode;}}
    }
}
namespace Magicka.Levels
{
    class Skin
    {
        public BoundingBox WorldBoundingBox;
        public Skin(Vector3 lo,Vector3 hi){WorldBoundingBox=new BoundingBox(lo,hi);}
    }
    class Model
    {
        public Dictionary<int,AnimatedLevelPart> AnimatedLevelParts=new Dictionary<int,AnimatedLevelPart>();
    }
    class AnimatedLevelPart
    {
        public Skin CollisionSkin;
        public AnimatedLevelPart(Skin skin) { CollisionSkin=skin; }
    }
    class GameScene
    {
        public string Name="mi_s4";
        public Model LevelModel=new Model();
        public Skin CollisionSkin=new Skin(new Vector3(-64.47f,-21.58985f,-193.71f),new Vector3(93.91f,16.58f,32.74f));
        public GameScene()
        {
            LevelModel.AnimatedLevelParts.Add(0,new AnimatedLevelPart(null));
            LevelModel.AnimatedLevelParts.Add(1,new AnimatedLevelPart(new Skin(
                new Vector3(19.38f,-24.674f,-80.977f),new Vector3(30.735f,-.023f,-68.63f))));
        }
    }
}
namespace Magicka.Graphics
{
    class MagickCamera : Camera
    {
        public bool CollisionEnabled, LockInput;
        public object TargetEntity;
    }
}
class Camera
{
    public Vector3 Position,Direction,Up;
    public float NearPlaneDistance, FarPlaneDistance,Fov;
}
class Body { public Vector3 Velocity; }
class ContactBody : Body
{
    public Vector3 Last=new Vector3(11.33959f,7.87461f,-78.47355f);
    public bool Ground,Fly,Water,Push;
    public Vector3 LastPositionOnGround { get {return Last;} }
    public bool IsTouchingGround { get {return Ground;} }
    public bool IsFlying { get {return Fly;} }
    public bool IsInWater { get {return Water;} }
    public bool IsPushed { get {return Push;} }
}
class Capsule { public float Length=1.2f, Radius=.4f; }
class Avatar
{
    public Vector3 Position=new Vector3(14.152013f,-22.801687f,-82.15335f);
    public bool Dead,IsLevitating,IsInAEvent;
    public object CurrentState=new IdleState();
    public Capsule Capsule=new Capsule();
    public Body Body=new ContactBody();
    public Avatar() {Body.Velocity=new Vector3(18.87012f,-34.83078f,-7.70287f);}
}
class Game
{
    public static Game Instance=new Game();
    public bool Focused=true;
    public int PlayerCount=1;
}
class Level { public GameScene CurrentScene=new GameScene(); }
class PlayState
{
    public Camera Camera;
    public Level Level=new Level();
    public bool IsInCutscene, IsPaused, Initialized=true;
}
class GameStateManager
{
    public static GameStateManager Instance=new GameStateManager();
    public object CurrentState;
}
enum DataChannel { First }
class FairyGlow { public static void Bind(Avatar a){} }
class GungnirGlow { public static void Bind(Avatar a){} }
class FallProbe
{
    static bool sEnabled=true,sRemapped=true,sMineFallView,sCaptureMouse=true,sLecture,
        sOriginalCameraCollision,sDrawActive,sRenderActive;
    static Camera sSavedCamera;
    static Avatar sAvatar;
    static Vector3 sOriginalCameraDirection,sOriginalCameraUp,LectureLean;
    static float sOriginalNear,sOriginalFar,sEyeOffsetFromHead=-.24f,sFov=1.36135685f,
        sPitch=-.08726646f,sYaw=-2.07694197f;
    static bool IsLectureHall(PlayState state) {return false;}
    static void FrameCutscene(PlayState s,MagickCamera c,ref Vector3 p,float d,ref Vector3 v) {}
    static void LogError(Exception error){throw new Exception("Test hook exception",error);}
    static class SpireView
    {
        internal static void Frame(PlayState s,ref Vector3 p,ref Vector3 v,float d) {}
        // LOCAL_BODY
    }
    // HIDE_BODY
    // POSE_BODY
    static int checks;
    static void Check(bool cond,string what)
    {
        ++checks;
        if(!cond) throw new InvalidOperationException(what);
    }
    static readonly Vector3 origDir=new Vector3(0f,-.6427876f,-.7660444f);
    static readonly Vector3 origUp=new Vector3(0f,.7660444f,-.6427876f);
    static MagickCamera camera;
    static PlayState state;
    static ContactBody body;
    static GameScene scene;
    static void Init(bool originalCollision)
    {
        camera=new MagickCamera();
        camera.Direction=origDir;camera.Up=origUp;
        camera.NearPlaneDistance=3; camera.FarPlaneDistance=420;
        camera.CollisionEnabled=originalCollision;
        sMineFallView=sDrawActive=sRenderActive=false;
        sSavedCamera=null;
        sEnabled=sRemapped=sCaptureMouse=true;
        Game.Instance=new Game();
        NetworkManager.Instance.Mode=NetworkState.Offline;
        state=new PlayState();
        state.Camera=camera;
        scene=state.Level.CurrentScene;
        GameStateManager.Instance.CurrentState=state;
        sAvatar=new Avatar();
        body=(ContactBody)sAvatar.Body;
    }
    static void Frame(bool fall,bool fps,bool expectCollision,string why)
    {
        Vector3 p=sAvatar.Position,velocity=body.Velocity,ground=body.Last;
        Vector3 nativePos=new Vector3(22f,130f,85f);
        const float nativeFov=.08128f;
        sDrawActive=true; // AfterInput
        camera.Position=nativePos;camera.Fov=nativeFov; // MagickCamera.Update before hook
        CameraPose(camera,DataChannel.First,1f/60f);
        Check(sMineFallView==fall && sRenderActive==fps && sDrawActive==fps,why+" render/hands");
        Check(camera.CollisionEnabled==expectCollision,why+" screen planes");
        Check((sSavedCamera==camera)==(fall||fps),why+" restore state");
        Check(!HideThirdPersonBody(new Avatar()),why+" other avatar");
        if(fall||fps) Check(HideThirdPersonBody(sAvatar)==fps,why+" local body");
        Check(sAvatar.Position==p && body.Velocity==velocity && body.Last==ground,why+" physics");
        Check(sYaw==-2.07694197f && sPitch==-.08726646f,why+" look");
        if(fps)
        {
            Check(camera.Position==p+Vector3.Up*.76f && camera.Fov==sFov,why+" eye/FOV");
            Check(camera.NearPlaneDistance==.15f && camera.FarPlaneDistance==500f,why+" FPS frustum");
        }
        else
        {
            Check(camera.Position==nativePos && camera.Fov==nativeFov,why+" native position/FOV");
            Check(camera.Direction==origDir && camera.Up==origUp,why+" orientation");
            Check(camera.NearPlaneDistance==3 && camera.FarPlaneDistance==420,why+" native frustum");
        }
    }
    static void Sequence(bool initial)
    {
        Init(initial);
        // CAPTURE_BODY
    }
    delegate void Set();
    static void Guard(string name, Set change)
    {
        Init(true);change(); Frame(false,true,false,name);
    }
    static void Main()
    {
        Sequence(true);Sequence(false);
        Console.WriteLine("PASS lockI20..24 replay x2: tracking, native, death, respawn; both screen-plane defaults.");
        Guard("tutorial",delegate {scene.Name="wc_s2";});
        Guard("airship",delegate {scene.Name="hl_s2";});
        Guard("other mine",delegate {scene.Name="mi_s3";});
        Guard("moving island",delegate {scene.Name="ew_s2";});
        Guard("ground",delegate {body.Ground=true;});
        Guard("levitating",delegate {sAvatar.IsLevitating=true;});
        Guard("flight",delegate {body.Fly=true;});
        Guard("water",delegate {body.Water=true;});
        Guard("knockback",delegate {body.Push=true;});
        Guard("pushed state",delegate {sAvatar.CurrentState=new PushedState();});
        Guard("script",delegate {sAvatar.IsInAEvent=true;});
        Guard("cutscene",delegate {state.IsInCutscene=true;});
        Guard("no control",delegate {sCaptureMouse=false;});
        Guard("co-op",delegate {Game.Instance.PlayerCount=2;});
        Guard("network",delegate {NetworkManager.Instance.Mode=NetworkState.Client;});
        Guard("slow",delegate {body.Velocity.Y=-20;});
        Guard("rise",delegate {body.Velocity.Y=21;});
        Guard("level changed",delegate {scene.CollisionSkin.WorldBoundingBox.Min.Y=-35;});
        Guard("head still visible",delegate {sAvatar.Position.Y=-22.55f;});
        Guard("lower X",delegate {body.Last.X=3;});
        Guard("higher X",delegate {body.Last.X=19;});
        Guard("lower Z",delegate {body.Last.Z=-90;});
        Guard("higher Z",delegate {body.Last.Z=-60;});
        Guard("lower Y",delegate {body.Last.Y=1;});
        Guard("higher Y",delegate {body.Last.Y=12;});
        Guard("dynamic below",delegate {sAvatar.Position.X=21;sAvatar.Position.Z=-78;});
        Guard("dynamic ahead",delegate {sAvatar.Position.X=17;sAvatar.Position.Z=-80;});
        Guard("no body",delegate {sAvatar.Body=null;});
        Guard("unknown body",delegate {sAvatar.Body=new Body();sAvatar.Body.Velocity=body.Velocity;});
        Guard("loading",delegate {state.Initialized=false;});
        Guard("no level",delegate {state.Level=null;});
        Guard("no scene",delegate {state.Level.CurrentScene=null;});
        Guard("no collision",delegate {scene.CollisionSkin=null;});
        Guard("no model",delegate {scene.LevelModel=null;});
        Guard("no anim",delegate {scene.LevelModel.AnimatedLevelParts=null;});
        Guard("no ground bounds",delegate {scene.CollisionSkin.WorldBoundingBox.Min.Y=float.NaN;});
        Console.WriteLine("PASS 36 exclusions including flight, tutorial, levitation, push, co-op, full capsule, moving bridge.");
        Init(true);scene.Name="MI_S4";sAvatar.CurrentState=new MoveState();
        Frame(true,false,false,"moving fall");
        sAvatar.Position.X=22;sAvatar.Position.Z=-78;
        Frame(false,true,false,"landing possible");
        sAvatar.Position.Y=-26;
        Frame(true,false,false,"below lower bridge");
        state.IsPaused=true;
        Frame(false,false,true,"paused");
        state.IsPaused=false;
        Frame(true,false,false,"resume");
        Game.Instance.Focused=false;
        Frame(false,false,true,"focus");
        Game.Instance.Focused=true;
        Frame(true,false,false,"focus back");
        sEnabled=false;
        Frame(false,false,true,"F8");
        sEnabled=true;scene.Name="wc_s2";
        Frame(false,true,false,"tutorial after fall");
        Console.WriteLine("PASS dynamic exclusion and recovery, focus, pause, F8 and scene reset.");
        foreach(int hz in new int[]{30,60,144,240})
        {
            Init(true);
            Vector3 x=sAvatar.Position,v=body.Velocity;
            for(int i=0;i<=(int)(hz*.62);i++)
            {
                float t=i/(float)hz;
                sAvatar.Position=x+v*t-Vector3.Up*10f*t*t;
                body.Velocity=v-Vector3.Up*20f*t;
                Frame(true,false,false,"trajectory");
            }
        }
        Console.WriteLine("PASS swept descent from I22 for 620 ms at 30/60/144/240 Hz. Assertions: "+checks);
    }
}
