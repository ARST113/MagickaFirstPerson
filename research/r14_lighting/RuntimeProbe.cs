using System;
using System.Reflection;
#if API
using Magicka;
using Magicka.GameLogic;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.GameStates;
using Game = Magicka.Game;
using Camera = PolygonHead.Camera;
#else
// The stock arithmetic below is checked separately against the IL by ILProbe.cs.
namespace Magicka.Graphics {
    public sealed class Flash {
        private float mTTL, mIntensity;
        public float Divisor {get {return mTTL;} }
        public bool IsDead {get {return mIntensity<=0f;} }
        public void Execute(float duration) {mTTL=mIntensity=Math.Max(duration,mIntensity);}
        public float Update(float delta) { mIntensity-=delta;return mIntensity/mTTL*.75f; }
    }
}
namespace Magicka.Network {public enum NetworkState { Offline,Server,Client } }
namespace MagickaFirstPerson {
    public interface ISpellCaster {}
    class Avatar:ISpellCaster {public bool Dead;public PlayState PlayState;}
    class Camera {}
    class Player {public bool Playing=true;public Avatar Avatar;}
    class Game {public static readonly Game Instance=new Game();public Player[] Players;}
    class PlayState {public bool IsPaused,IsInCutscene,Initialized=true;}
    class GameStateManager {public static readonly GameStateManager Instance=new GameStateManager();public object CurrentState;}
}
#endif
namespace MagickaFirstPerson {
    public static class RuntimeHooks {
        private static bool RenderActive,sDrawActive,sRemapped;
        private static Camera sSavedCamera;
        private static Avatar sAvatar;
        private static void LogError(Exception e) {throw e;}
        // INSERT_RUNTIME
#if !API
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static void Start(Magicka.Graphics.Flash f,ISpellCaster who,Magicka.Network.NetworkState mode,float duration){
            bool idle=f.IsDead; f.Execute(duration); ThunderPulse(f,idle,who,mode);
        }
        static void Main(){
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            for(int i=0;i<20;i++){
                PlayState ps=new PlayState();
                sAvatar=new Avatar();sAvatar.PlayState=ps;
                Avatar owner=sAvatar;
                GameStateManager.Instance.CurrentState=ps;
                Player p=new Player();p.Avatar=sAvatar;
                Game.Instance.Players=new Player[]{null,p};
                sSavedCamera=new Camera();
                RenderActive=sRemapped=sDrawActive=true;
                Magicka.Graphics.Flash flash=new Magicka.Graphics.Flash();
                Magicka.Network.NetworkState mode=Magicka.Network.NetworkState.Offline;
                float duration=.125f;
                switch(i){
                    case 1:flash.Execute(.05f);break;
                    case 2:owner=new Avatar();break;
                    case 3:owner=null;break;
                    case 4:mode=Magicka.Network.NetworkState.Server;break;
                    case 5:mode=Magicka.Network.NetworkState.Client;break;
                    case 6:RenderActive=false;break;
                    case 7:sDrawActive=false;break;
                    case 8:sRemapped=false;break;
                    case 9:sSavedCamera=null;break;
                    case 10:sAvatar.Dead=true;break;
                    case 11:ps.IsPaused=true;break;
                    case 12:ps.IsInCutscene=true;break;
                    case 13:ps.Initialized=false;break;
                    case 14:Game.Instance.Players=new Player[]{p,new Player()};break;
                    case 15:p.Playing=false;break;
                    case 16:GameStateManager.Instance.CurrentState=null;break;
                    case 17:sAvatar.PlayState=new PlayState();break;
                    case 18:duration=.2f;break;
                    case 19:sAvatar=null;break;
                }
                Start(flash,owner,mode,duration);
                Check(flash.Divisor==(i==0?.375f:duration),"ownership "+i);
            }
            Console.WriteLine("PASS 20 local, NPC, prior flash, network, camera, cutscene and timing gates");
            sAvatar=new Avatar();sAvatar.PlayState=new PlayState();
            GameStateManager.Instance.CurrentState=sAvatar.PlayState;
            Player player=new Player(); player.Avatar=sAvatar; Game.Instance.Players=new Player[]{player};
            foreach(int hz in new int[]{20,30,45,60,90,120,144,240}){
                Magicka.Graphics.Flash f=new Magicka.Graphics.Flash(),stock=new Magicka.Graphics.Flash();
                Start(f,sAvatar,Magicka.Network.NetworkState.Offline,.125f); stock.Execute(.125f);
                int n=0;
                while(!f.IsDead) {
                    float a=stock.Update(1f/hz),b=f.Update(1f/hz);
                    if(n++==0)Console.WriteLine("{0,3} Hz, first white addition {1:F4} -> {2:F4}",hz,a,b);
                    Check(f.IsDead==stock.IsDead && Math.Abs(b*3f-a)<1e-6f,"envelope changed");
                    Check(n<50,"lifetime");
                }
            }
            int overlaps=0;
            foreach(float d in new float[]{.075f,.125f,.2f,1f}){
                for(int phase=0;phase<=16;phase++){
                    Magicka.Graphics.Flash f=new Magicka.Graphics.Flash(),stock=new Magicka.Graphics.Flash();
                    Start(f,sAvatar,Magicka.Network.NetworkState.Offline,.125f); stock.Execute(.125f);
                    f.Update(phase*.01f);stock.Update(phase*.01f);
                    f.Execute(d);stock.Execute(d);
                    Check(f.Divisor==stock.Divisor,"subsequent script");
                    while(!stock.IsDead)Check(f.Update(1f/60f)==stock.Update(1f/60f),"script brightness");
                    f.Execute(d);stock.Execute(d);
                    f.Update(phase*.01f);stock.Update(phase*.01f);
                    bool priorLive=!f.IsDead;
                    Start(f,sAvatar,Magicka.Network.NetworkState.Offline,.125f); stock.Execute(.125f);
                    if(priorLive)while(!stock.IsDead)Check(f.Update(1f/60f)==stock.Update(1f/60f),"prior script");
                    else Check(f.Divisor==.375f,"expired script");
                    overlaps+=2;
                }
            }
            Console.WriteLine("PASS identical lifetime at 8 rates and {0} script timing cases",overlaps);
        }
#endif
    }
}
