using System;
using Microsoft.Xna.Framework;
using Magicka;
using Game = Magicka.Game;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.GameStates;

#if !API
namespace Magicka.Network {
    public enum NetworkState { Offline, Server }
    internal class NetworkManager {
        static readonly NetworkManager instance = new NetworkManager();
        public static NetworkManager Instance {get {return instance;}}
        public NetworkState Value;
        public NetworkState State {get {return Value;}}
    }
}
namespace Magicka {
    internal class Game { public static Game Instance = new Game(); public int PlayerCount=1; }
}
namespace Magicka.Levels {
    internal struct SpawnPoint {
        public string scene,origin;
        public bool spawn;
        public SpawnPoint(string s,string o,bool b){scene=s;origin=o;spawn=b;}
    }
    internal class Level {
        public GameScene CurrentScene = new GameScene();
        public SpawnPoint NextSceneSpawnPoint;
    }
    internal class GameScene { public string Name; }
}
namespace Magicka.GameLogic.GameStates {
    internal class PlayState {
        public bool IsInCutscene;
        public Magicka.Levels.Level Level=new Magicka.Levels.Level();
    }
}
namespace Magicka.GameLogic.Entities {
    internal class Avatar {
        public bool IsInAEvent;
        public Vector3 Position;
    }
}
#endif

namespace MagickaFirstPerson {
internal static class CameraProbe {
    static Avatar sAvatar;
    static float sYaw, sPitch;
    static bool sHaveYaw;
    static void LogError(Exception e) {throw e;}
    // INSERT_RUNTIME
#if !API
    static int checks;
    static void Check(bool valid,string msg){++checks;if (!valid)throw new Exception(msg);}
    static float D(float angle){return MathHelper.ToDegrees(angle);}
    static float R(float angle){return MathHelper.ToRadians(angle);}
    static PlayState Load(string scene) {
        PlayState state = new PlayState();
        state.Level.CurrentScene.Name = scene;
        state.Level.NextSceneSpawnPoint=new Magicka.Levels.SpawnPoint("ew_s3","start",true);
        return state;
    }
    static void Main(){
        PlayState s=Load("ew_s2");
        sAvatar=new Avatar();
        sYaw=R(-175);sPitch=R(5);
        sAvatar.Position = new Vector3(-93.6814f,29.85189f,-524.76868f);
        Vector3 eye=sAvatar.Position+Vector3.Up*.76f, shot=Vector3.Zero;
        Vector3 orig=eye, body=sAvatar.Position;
        s.Level.NextSceneSpawnPoint=new Magicka.Levels.SpawnPoint("ew_s2","start",true);
        SpireView.Frame(s,ref eye,ref shot,.016f);
        Check(eye==orig && shot==Vector3.Zero, "must not correct a regular fall");
        s.Level.NextSceneSpawnPoint=new Magicka.Levels.SpawnPoint("ew_s3","start",true);
        Magicka.Network.NetworkManager.Instance.Value=Magicka.Network.NetworkState.Server;
        SpireView.Frame(s,ref eye,ref shot,.016f);
        Check(eye==orig,"network");
        Magicka.Network.NetworkManager.Instance.Value=Magicka.Network.NetworkState.Offline;
        Game.Instance.PlayerCount=2;
        SpireView.Frame(s,ref eye,ref shot,.016f);
        Check(eye==orig,"multiple players");
        Game.Instance.PlayerCount=1;
        s.IsInCutscene=true;
        SpireView.Frame(s,ref eye,ref shot,.016f);
        Check(eye==orig,"other cutscene");
        s.IsInCutscene=false;
        SpireView.Frame(s,ref eye,ref shot,.016f);
        Check(eye.Y>35f && eye.Y<35.3f && eye.X>-91f && eye.X< -90f,"H2 fade");
        Check(sAvatar.Position==body && sYaw==R(-175) && sPitch==R(5),"exit is visual only");
        Check(Math.Abs(shot.Length()-1)<1e-5f,"shot unit length");
        Console.WriteLine("Stair15b eye {0} -> {1}, yaw {2:F2}, pitch {3:F2}",orig,eye,D((float)Math.Atan2(shot.X,shot.Z)),D((float)Math.Asin(shot.Y)));
        s.Level.CurrentScene.Name="ew_s3";
        sAvatar.IsInAEvent=true;
        sAvatar.Position=new Vector3(-77.4529f,-11.72f,-35.9747f);
        eye=sAvatar.Position+Vector3.Up*.76f; shot=Vector3.Zero;
        SpireView.Frame(s,ref eye,ref shot,.016f);
        Check(sHaveYaw && D(sYaw)>120f && D(sYaw)<127f,"walk starts");
        SpireView.Resume(s,sAvatar);
        sAvatar.Position=new Vector3(-73.42025f,-10.247f,-40.755f);
        sAvatar.IsInAEvent=false;
        // A paused camera may have restored an old angle just before this call.
        sYaw=R(-175); sPitch=R(5);
        SpireView.Resume(s,sAvatar);
        Check(D(sYaw)>111f && D(sYaw)<113f && Math.Abs(D(sPitch)-7f)<.1f,"first playable tick");
        Console.WriteLine("Spire15a yaw {0:F2}, pitch {1:F2}",D(sYaw),D(sPitch));
        sYaw=R(-63); sPitch=R(51);
        for(int i=0;i<60;i++){
            SpireView.Resume(s,sAvatar);
            SpireView.Frame(s,ref eye,ref shot,.016f);
            Check(sYaw==R(-63) && sPitch==R(51),"do not follow free look");
        }
        foreach(bool skip in new bool[]{false,true}) foreach(int hz in new int[]{20,30,60,144}){
            s=Load("ew_s3");
            s.IsInCutscene=true;
            sAvatar.Position=skip ? new Vector3(-42.8267f,.5025f,-109.5476f) :
                new Vector3(-42.6485f,.8598f,-109.0911f);
            sYaw=R(15.9156f);sPitch=R(.53f);
            eye=sAvatar.Position+Vector3.Up*.76f;orig=eye;
            SpireView.Frame(s,ref eye,ref shot,1f/hz);
            Check(sYaw==R(15.9156f) && sPitch==R(.53f) && orig==eye,"speaker preserved");
            s.IsInCutscene=false;
            for(int j=0;j<(skip?hz:hz/2);j++){
                float previous=sYaw;
                SpireView.Frame(s,ref eye,ref shot,1f/hz);
                Check(Math.Abs(MathHelper.WrapAngle(sYaw-previous)) < 9f/hz && orig==eye,"bounded handoff");
            }
            float before=sYaw;
            SpireView.Resume(s,sAvatar);
            Check(D(sYaw)>176.9f&&D(sYaw)<178.8f&&Math.Abs(D(sPitch)+3f)<.1f,"bay heading");
            Check(Math.Abs(D(before-sYaw))<.8f,"smooth low-frame-rate release");
            Console.WriteLine("Vlad skip {0}, {1} Hz, yaw last locked {2:F2}, first free {3:F2}",skip,hz,D(before),D(sYaw));
            sYaw=-1;
            SpireView.Frame(s,ref eye,ref shot,.016f);SpireView.Resume(s,sAvatar);
            Check(sYaw==-1,"no repeat after Vlad");
        }
        // A later cutscene or different level must never inherit an armed turn.
        s=Load("ew_s3");
        s.IsInCutscene=true;
        SpireView.Frame(s,ref eye,ref shot,.016f);
        PlayState another=Load("ew_s3");
        SpireView.Resume(another,sAvatar);
        Check(sYaw==-1,"must not cross level instances");
        s.IsInCutscene=false;
        sAvatar.Position=new Vector3(-41.36f,.5f,-148.9f);
        SpireView.Resume(s,sAvatar);
        Check(sYaw==-1,"stay away from Grimnir");
        sAvatar.Position=new Vector3(-42.8267f,.5025f,-109.5476f);
        SpireView.Resume(s,sAvatar);
        Check(sYaw==-1,"out-of-zone consumed");
        s=Load("ew_s4");s.IsInCutscene=true;
        SpireView.Frame(s,ref eye,ref shot,.016f);
        s.IsInCutscene=false;
        s.Level.CurrentScene.Name="ew_s3";SpireView.Resume(s,sAvatar);
        Check(sYaw==-1,"unrelated scene");
        Console.WriteLine("PASS {0} camera-only fixtures",checks);
    }
#endif
}
}
