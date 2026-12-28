using System;
using System.Reflection;
using System.IO;
using PolygonHead.ParticleEffects;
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
    public struct VisualEffectReference { public int ID,Hash; }
    public sealed class EffectManager {
        public static EffectManager Instance=new EffectManager();
        private VisualEffect[] mEffects=new VisualEffect[1];
        private VisualEffect original;
        public void Load(VisualEffect effect){ original=mEffects[0]=effect; }
        public bool IsActive(ref VisualEffectReference id){return id.ID==0 && id.Hash==37;}
        public bool TryGetEffect(int hash,out VisualEffect source){source=original;return hash==17;}
        public ParticleEmitterCollection Used {get{return mEffects[0].Emitters;} }
    }
    public sealed class Flash {
        private float mTTL, mIntensity;
        public float Divisor {get {return mTTL;} }
        public bool IsDead {get {return mIntensity<=0f;} }
        public void Execute(float duration) {mTTL=mIntensity=Math.Max(duration,mIntensity);}
        public float Update(float delta) { mIntensity-=delta;return mIntensity/mTTL*.75f; }
    }
}
namespace Magicka.GameLogic.Entities.Abilities.SpecialAbilities {public class Thunderbolt{}}
namespace Magicka.Network {public enum NetworkState { Offline,Server,Client } }
namespace MagickaFirstPerson {
    public interface ISpellCaster {}
    class Avatar:ISpellCaster {public object Magick;public bool Dead;public PlayState PlayState;}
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
        static int messages;
        static string msg;
        private static void LogSpellProfileDiagnostic(string text){++messages;msg=text;}
        // INSERT_RUNTIME
#if !API
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static void Start(Magicka.Graphics.Flash f,ISpellCaster who,Magicka.Network.NetworkState mode,float duration){
            bool idle=f.IsDead; f.Execute(duration); ThunderPulse(f,idle,who,mode);
        }
        static object Field(object obj, string name){
            return obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(obj);
        }
        static void ValidateCast(string root){
            var source=VisualEffect.FromFile(Path.Combine(root,"Magick_Generic_2.xml"));
            var other=VisualEffect.FromFile(Path.Combine(root,"Magick_Generic.xml"));
            var manager=Magicka.Graphics.EffectManager.Instance;
            var id=new Magicka.Graphics.VisualEffectReference();
            id.ID=0; id.Hash=37;
            Check(source.Duration==.6f && source.Emitters.Count==14,"source shape");
            sAvatar=new Avatar();sAvatar.PlayState=new PlayState();
            GameStateManager.Instance.CurrentState=sAvatar.PlayState;
            Player player=new Player(); player.Avatar=sAvatar; Game.Instance.Players=new Player[]{player};
            sAvatar.Magick=new Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Thunderbolt();
            sSavedCamera=new Camera();
            RenderActive=sRemapped=sDrawActive=true;
            manager.Load(source);
            sAvatar.Magick=null;
            ThunderCastVisual(sAvatar,17,id,Magicka.Network.NetworkState.Offline);
            Check(Object.ReferenceEquals(source.Emitters,manager.Used),"other magick changed");
            sAvatar.Magick=new Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Thunderbolt();
            ThunderCastVisual(new Avatar(),17,id,Magicka.Network.NetworkState.Offline);
            ThunderCastVisual(sAvatar,17,id,Magicka.Network.NetworkState.Server);
            ThunderCastVisual(sAvatar,17,id,Magicka.Network.NetworkState.Client);
            ThunderCastVisual(sAvatar,18,id,Magicka.Network.NetworkState.Offline);
            id.Hash=36;ThunderCastVisual(sAvatar,17,id,Magicka.Network.NetworkState.Offline);id.Hash=37;
            sSavedCamera=null;ThunderCastVisual(sAvatar,17,id,Magicka.Network.NetworkState.Offline);sSavedCamera=new Camera();
            Check(Object.ReferenceEquals(source.Emitters,manager.Used),"context mismatch");
            manager.Load(other);ThunderCastVisual(sAvatar,17,id,Magicka.Network.NetworkState.Offline);
            Check(Object.ReferenceEquals(other.Emitters,manager.Used),"global magick changed");
            manager.Load(source);ThunderCastVisual(sAvatar,17,id,Magicka.Network.NetworkState.Offline);
            ParticleEmitterCollection after=manager.Used;
            Check(!Object.ReferenceEquals(source.Emitters,after) && sThunderCast=="78/79","no local emitter set, status="+sThunderCast);
            for(int i=0;i<12;i++) Check(Object.ReferenceEquals(source.Emitters[i],after[i]),"unrelated emitter");
            int changes=0,original=0;
            for(int i=12;i<=13;i++){
                var a=source.Emitters[i];var b=after[i];
                Check(!Object.ReferenceEquals(a,b),"shared emitter");
                foreach(var k in a.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)){
                    if(k.Name=="mColorAMin" || k.Name=="mColorAMax"){
                        var oldKeys=(KeyedValue[])k.GetValue(a);
                        var newKeys=(KeyedValue[])k.GetValue(b);
                        Check(oldKeys.Length==1 && newKeys.Length==1 && !Object.ReferenceEquals(oldKeys,newKeys) &&
                            oldKeys[0].Value==1f && newKeys[0].Value==(i==12?.12f:.03f),"alpha");
                        ++changes;
                    }
                    else { Check(Object.Equals(k.GetValue(a),k.GetValue(b)),k.Name);++original; }
                }
                var rates=(KeyedValue[])Field(a,"mParticlesPerSecond");
                Console.Write("Sprite "+Field(a,"mParticle")+" alpha "+((KeyedValue[])Field(b,"mColorAMin"))[0].Value+" rates");
                foreach (KeyedValue rate in rates) Console.Write(" "+rate.Time+"s="+rate.Value);
                Console.WriteLine();
            }
            manager.Load(source);ThunderCastVisual(sAvatar,17,id,Magicka.Network.NetworkState.Offline);
            Check(Object.ReferenceEquals(after,manager.Used),"random progress reset");
            Console.WriteLine("PASS 12 unrelated emitters retained, {0} isolated alpha fields, {1} untouched fields, template & other ability unaffected",changes,original);
            Start(new Magicka.Graphics.Flash(),sAvatar,Magicka.Network.NetworkState.Offline,.125f);
            Check(messages==1 && msg.Contains("pulse=True") && msg.Contains("cast=78/79"),"unexpected log "+msg);
            Console.WriteLine("Single simulated diagnostic "+msg);
        }
        static int Main(string[] args){try{Run(args);return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
        static void Run(string[] args){
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            ValidateCast(args[0]);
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
                    while(!stock.IsDead)Check(Math.Abs(f.Update(1f/60f)-stock.Update(1f/60f))<.0000001f,"script brightness");
                    f.Execute(d);stock.Execute(d);
                    f.Update(phase*.01f);stock.Update(phase*.01f);
                    bool priorLive=!f.IsDead;
                    Start(f,sAvatar,Magicka.Network.NetworkState.Offline,.125f); stock.Execute(.125f);
                    if(priorLive)while(!stock.IsDead)Check(Math.Abs(f.Update(1f/60f)-stock.Update(1f/60f))<.0000001f,"prior script");
                    else Check(f.Divisor==.375f,"expired script");
                    overlaps+=2;
                }
            }
            Check(messages==1,"log flood");
            Console.WriteLine("PASS identical lifetime at 8 rates and {0} script timing cases",overlaps);
        }
#endif
    }
}
