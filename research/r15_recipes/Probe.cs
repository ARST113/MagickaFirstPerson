// Isolated copies of the new methods consume stubs only. No game code loaded.
using System;
using System.IO;
using System.Reflection;
using System.Globalization;
using Gdi=System.Drawing;
using Magicka;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Spells;
using Magicka.Graphics;
using MagickaFirstPerson;
namespace Magicka {
    enum Elements { None=0,Earth=1,Water=2,Cold=4,Fire=8,Lightning=16,Arcane=32,Life=64,Shield=128,Ice=256,Steam=512,All=65535 }
    class Game { internal static Game Instance=new Game(); internal bool Focused=true; }
    namespace Misc { class Singleton<T> where T:new(){internal static T Instance=new T();} }
    namespace CoreFramework.CoreGame {
        class ElementManager {
            internal Elements disabled;
            internal bool Enabled;
            internal ElementManager GetElement(Elements e){Enabled=(disabled & e)==0;return this;}
        }
    }
    namespace Graphics {
        class TutorialManager {
            private static TutorialManager mSingelton=new TutorialManager();
            private Elements mEnabledElements=Elements.All;
            private bool[] mEnabledCastTypes=new bool[]{true,true,true,true,true,true};
            public static void Gates(Elements allowed,bool cast){
                mSingelton.mEnabledElements=allowed;mSingelton.mEnabledCastTypes[5]=cast;
            }
        }
        class Color {public byte A;public static Color White {get{return new Color();}} private Color(){A=255;}}
        class GraphicsDevice {}
        class Texture2D {
            public bool IsDisposed;
            public int Width,Height;
            public string Caption;
            public Texture2D(int width,int height,string text){Width=width;Height=height;Caption=text;}
            public void Dispose(){IsDisposed=true;}
        }
    }
    namespace GameLogic.Entities {
        class PlayState {internal bool IsPaused,IsInCutscene;internal int GameType=1;}
        class GameStateManager {
            internal static GameStateManager Instance = new GameStateManager();
            internal object CurrentState;
        }
        class Avatar {
            internal bool Dead,Shape;
            private bool Polymorphed{get{return Shape;}}
            internal PlayState PlayState=new PlayState();
            internal Player Player=new Player();
        }
        class Player {
            internal bool Playing=true,IsNetworkGamer;
            internal Avatar Avatar;
            internal IconRenderer IconRenderer=new IconRenderer();
            internal ulong UnlockedMagicks;
        }
        class IconRenderer {internal MagickType TomeMagick;}
    }
    namespace GameLogic.Spells {
        enum CastType { Magick=5 }
        enum MagickType {None=0,NrOfMagicks=35}
        class Magick {
            internal static int[] NAME_LOCALIZATION=new int[35];
            static Magick(){for(int i=0;i<35;i++) NAME_LOCALIZATION[i]=i+100;}
        }
        class SpellManager {
            internal static SpellManager Instance=new SpellManager();
            internal bool allowed=true;
            internal Elements[] combo;
            internal bool IsMagickAllowed(Player p,int mode,MagickType type){return allowed&&mode==1;}
            internal Elements[] GetMagickCombo(MagickType choice){return combo;}
        }
    }
    namespace Localization {
        class LanguageManager {
            internal static LanguageManager Instance=new LanguageManager();
            internal string translated;
            internal int key;
            internal string GetString(int name){key=name;return translated;}
        }
    }
}
namespace MagickaFirstPerson {
    static class RuntimeHooks {
        internal static bool sEnabled=true,sRemapped=true,sButtonRoute=true,sInputAllowedAtStart=true,
            sDialTick,sControlHelp,sGripped,sChantingMagick,DialProfile=true,FpsLayout=true,HudEnabled=true;
        // INSERT_ROUTE
        // INSERT_RECIPE
        internal static bool Turn(){bool flag=sRecipeTurn;sRecipeTurn=false;return flag;}
    }
    static class ControlCard {
        static Texture2D Make(GraphicsDevice gd,int w,int h,string text){return new Texture2D(w,h,text);}
        // INSERT_CARD
        internal static Texture2D Get(out Color tint){return RecipeCard(new GraphicsDevice(),out tint);}
        internal static int Now;
        internal static void Layout(Texture2D row,int w,int h, out int x,out int y,out int width,out int height){
            float scale=Math.Min(w/1120f,h/660f);
            // INSERT_LAYOUT
        }
    }
}
class Verify {
    static int checks,layout,labels,steps,maxWidth;
    static readonly Avatar mage=new Avatar();
    static SpellManager spells=SpellManager.Instance;
    static void Check(bool test,string why){checks++;if(!test)throw new Exception(why);}
    static RuntimeHooks.WheelRecipe Read(bool turn,int time){
        RuntimeHooks.Recipe=RuntimeHooks.WheelRecipe.Read(mage,RuntimeHooks.Recipe,turn,time);
        return RuntimeHooks.Recipe;
    }
    static string Plain(Elements[] list){
        string result="";
        foreach(Elements e in list){
            int i=0;while(i<10 && (int)e!=(1<<i))i++;
            result+="R14FQE23IT"[i];
        }
        return result;
    }
    // SpellManager: opposites first, then reversals, then steam and ice.
    // In a full queue the incoming element can change just one existing slot.
    static string Match(int stage,char a,char b){
        string pair=(a<b?a.ToString()+b:b.ToString()+a);
        if(stage==0 && (pair=="2E"||pair=="4F"||pair=="QR"||pair=="1Q"||pair=="33"))return "";
        if(stage==1 && (pair=="4T"||pair=="FI"))return "1";
        if(stage==2){if(pair=="14")return "I";if(pair=="1F")return "T";}
        return null;
    }
    static string Input(string q,char x){
        if(q.Length==5){
            for(int stage=0;stage<3;stage++) for(int i=4;i>=0;i--){
                string value=Match(stage,q[i],x);
                if(value!=null)return q.Substring(0,i)+value+q.Substring(i+1);
            }
            return q;
        }
        q+=x;
        for(int stage=0;stage<3;stage++)for(int j=q.Length-1;j>=0;j--){
            for(int i=j-1;i>=0;i--){
                string value=Match(stage,q[i],q[j]);
                if(value==null) continue;
                q=q.Substring(0,i)+value+q.Substring(i+1,j-i-1)+q.Substring(j+1);
                if(value.Length==0)j--;
                break;
            }
        }
        return q;
    }
    static void Keys(string keys,Elements[] native,Elements needs,bool shifted){
        const string physical="1234QERF";
        SpellDial dial=new SpellDial();
        dial.Poll(0,false,false,false,false,false,0,0);
        string q=""; Elements used=Elements.None;
        foreach(char key in keys){
            int i=physical.IndexOf(key);
            Check(i>=0,"unexpected key "+key);
            bool upper=shifted&&i<4;
            int edge=1<<(upper?i+4:i);
            Check(!dial.Poll(edge,upper,false,false,false,false,0,0)&&dial.Pressed==(1<<i),"press");
            Check(!dial.Poll(edge,!upper,false,false,false,false,0,0)&&dial.Pressed==0,"held repeats");
            dial.Poll(0,false,false,false,false,false,0,0);
            q=Input(q,key);
            used|=(Elements)(1<<"R14FQE23".IndexOf(key));
        }
        Check(used==needs,"gate mask "+keys);
        Check(q==Plain(native),"wrong combination "+keys+" -> "+q+" expected "+Plain(native));
    }
    static void CheckRoute(){
        int[] actions={10,15,16};
        foreach(int action in actions)for(int mask=0;mask<4096;mask++){
            bool raw=(mask&1)!=0;
            RuntimeHooks.DialProfile=(mask&2)!=0;
            RuntimeHooks.FpsLayout=RuntimeHooks.DialProfile||(mask&4)!=0;
            RuntimeHooks.sRemapped=(mask&8)!=0;
            RuntimeHooks.sButtonRoute=(mask&16)!=0;
            RuntimeHooks.sInputAllowedAtStart=(mask&32)!=0;
            RuntimeHooks.sDialTick=(mask&64)!=0;
            RuntimeHooks.sGripped=(mask&128)!=0;
            RuntimeHooks.sChantingMagick=(mask&256)!=0;
            mage.PlayState.IsInCutscene=(mask&512)!=0;
            mage.PlayState.IsPaused=(mask&1024)!=0;
            Game.Instance.Focused=(mask&2048)!=0;
            bool expected=raw;
            if(RuntimeHooks.sRemapped&&RuntimeHooks.DialProfile){
                bool bypass=action==10&&(RuntimeHooks.sGripped||RuntimeHooks.sChantingMagick);
                expected=raw&&RuntimeHooks.sInputAllowedAtStart&&Game.Instance.Focused&&
                    (!RuntimeHooks.sDialTick||bypass)&&!mage.PlayState.IsPaused&&!mage.PlayState.IsInCutscene;
            }
            Check(RuntimeHooks.RouteShortcut(raw,action)==expected,"shortcut behavior changed");
            bool turn=RuntimeHooks.Turn();
            Check(turn==(expected&&RuntimeHooks.FpsLayout&&RuntimeHooks.sRemapped&&RuntimeHooks.sButtonRoute&&
                RuntimeHooks.sInputAllowedAtStart&&action!=10),"scroll event");
        }
        RuntimeHooks.sDialTick=RuntimeHooks.sGripped=RuntimeHooks.sChantingMagick=false;
        mage.PlayState.IsInCutscene=mage.PlayState.IsPaused=false;
    }
    static void Gates(){
        Player p=mage.Player;
        p.UnlockedMagicks=1UL<<3;
        p.IconRenderer.TomeMagick=(MagickType)3;
        spells.combo=new Elements[]{Elements.Lightning,Elements.Arcane,Elements.Fire};
        Magicka.Localization.LanguageManager.Instance.translated="Haste";
        RuntimeHooks.Recipe=null;
        Check(Read(false,0)==null,"no scroll");
        Check(Read(true,20)!=null&&Read(false,190)!=null,"picked");
        RuntimeHooks.sControlHelp=true;Check(Read(false,202)==null,"F1");RuntimeHooks.sControlHelp=false;
        Check(Read(false,222)==null,"no replay");
        Check(Read(true,314)!=null,"restart");
        RuntimeHooks.sEnabled=false;Check(Read(false,400)==null&&Read(true,420)==null,"F8");RuntimeHooks.sEnabled=true;
        RuntimeHooks.sRemapped=false;Check(Read(true,410)==null,"unmapped");RuntimeHooks.sRemapped=true;
        RuntimeHooks.FpsLayout=false;Check(Read(true,430)==null,"non FPS");RuntimeHooks.FpsLayout=true;
        RuntimeHooks.sInputAllowedAtStart=false;Check(Read(true,440)==null,"blocked");RuntimeHooks.sInputAllowedAtStart=true;
        RuntimeHooks.sButtonRoute=false;Check(Read(true,450)==null,"ownership");RuntimeHooks.sButtonRoute=true;
        mage.PlayState.IsPaused=true;Check(Read(true,1)==null,"paused");mage.PlayState.IsPaused=false;
        mage.PlayState.IsInCutscene=true;Check(Read(true,1)==null,"scripted");mage.PlayState.IsInCutscene=false;
        RuntimeHooks.sDialTick=true;Check(Read(true,1)==null,"X wheel");RuntimeHooks.sDialTick=false;
        RuntimeHooks.sGripped=true;Check(Read(true,1)==null,"gripped");RuntimeHooks.sGripped=false;
        Game.Instance.Focused=false;Check(Read(true,1)==null,"focus");Game.Instance.Focused=true;
        mage.Dead=true;Check(Read(true,1)==null,"dead");mage.Dead=false;
        mage.Shape=true;Check(Read(true,1)==null,"polymorph");mage.Shape=false;
        p.IsNetworkGamer=true;Check(Read(true,1)==null,"remote");p.IsNetworkGamer=false;
        p.Playing=false;Check(Read(true,1)==null,"offline");p.Playing=true;
        p.UnlockedMagicks=0;Check(Read(true,1)==null,"not learned");p.UnlockedMagicks=1UL<<3;
        Check(Read(true,1)!=null,"learning allowed");
        spells.allowed=false;Check(Read(false,2)==null&&Read(true,3)==null,"forbidden");spells.allowed=true;
        Check(Read(true,4)!=null,"allowed");p.UnlockedMagicks=0;Check(Read(false,5)==null,"revoked");p.UnlockedMagicks=1UL<<3;
        TutorialManager.Gates(Elements.All,false);Check(Read(true,1)==null,"cast disabled");
        TutorialManager.Gates(Elements.All,true);
        Check(Read(true,1)!=null,"cast enabled");
        p.IconRenderer.TomeMagick=(MagickType)2;
        Check(Read(false,2)==null,"non-wheel selection");
        p.IconRenderer.TomeMagick=MagickType.None;Check(Read(true,2)==null,"empty page");
        p.IconRenderer.TomeMagick=MagickType.NrOfMagicks;Check(Read(true,2)==null,"out of range");
        p.IconRenderer.TomeMagick=(MagickType)3;
        int now=Int32.MaxValue-12;
        Check(Read(true,now)!=null,"start near wrap");
        Check(Read(false,unchecked(now+3599))!=null,"short lifetime");
        Check(Read(false,unchecked(now+3600))==null,"expired");
        Check(Read(true,7)!=null&&RuntimeHooks.RouteShortcut(true,10)&&RuntimeHooks.Recipe==null,"G close");
        spells.combo=null;Check(Read(true,13)==null,"missing combo");
        spells.combo=new Elements[]{Elements.All};Check(Read(true,14)==null,"unsupported combo");
        spells.combo=new Elements[]{Elements.Fire};Magicka.Localization.LanguageManager.Instance.translated="";
        Check(Read(true,15)==null,"missing localized name");
    }

    static void TestLabels(string path){
        int[,] frames={{640,480},{800,450},{1024,768},{1280,1024},{1280,720},{1600,900},{1920,1080},{2560,1080},{3440,1440},{3840,2160}};
        int[] skipped=new int[35];
        Color tint;
        foreach(string row in File.ReadAllLines(path)){
            string[] item=row.Split('\t');
            int id=Int32.Parse(item[0]);
            string[] slots=item[1].Split(',');
            Elements[] combo=new Elements[slots.Length];
            for(int i=0;i<slots.Length;i++)combo[i]=(Elements)Int32.Parse(slots[i]);
            spells.combo=combo;
            Player p=mage.Player;
            p.UnlockedMagicks=1UL<<id;
            p.IconRenderer.TomeMagick=(MagickType)id;
            Magicka.Localization.LanguageManager.Instance.translated=item[3];
            Elements needs;
            string keys=RuntimeHooks.WheelRecipe.KeysFor(combo,out needs);
            int t=1000;
            Check(Read(true,t)!=null,"unknown recipe "+id);
            Check(Magicka.Localization.LanguageManager.Instance.key==100+id,"localization key");
            string expected=item[3]+"    ";
            foreach(char symbol in keys)expected+=symbol+" ";
            expected+="  → G";
            Check(RuntimeHooks.Recipe.Text==expected,"label");
            if(skipped[id]++==0){
                Keys(keys,combo,needs,false);Keys(keys,combo,needs,true);steps+=keys.Length;
                for(int bit=1;bit<=128;bit<<=1){
                    bool shouldShow=((int)needs&bit)==0;
                    TutorialManager.Gates(Elements.All & ~(Elements)bit,true);
                    Check((Read(true,t)!=null)==shouldShow,"tutorial element");
                    TutorialManager.Gates(Elements.All,true);
                    Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance.disabled=(Elements)bit;
                    Check((Read(true,t)!=null)==shouldShow,"core element");
                    Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance.disabled=Elements.None;
                }
                Check(Read(true,t)!=null,"reset");
            }
            ControlCard.Now=t+69;Check(ControlCard.Get(out tint)==null,"delay");
            ControlCard.Now=t+70;
            Texture2D texture=ControlCard.Get(out tint);
            Check(texture!=null&&texture.Caption==expected&&tint.A==255,"render");
            Check(texture==ControlCard.Get(out tint),"reuse");
            maxWidth=Math.Max(maxWidth,texture.Width);
            for(int i=0;i<frames.GetLength(0);i++){
                int w=frames[i,0],h=frames[i,1],x,y,width,height;
                ControlCard.Layout(texture,w,h,out x,out y,out width,out height);
                Check(x>=0&&x+width<=w&&y>=.668*h&&y+height<.75*h,"ring, queue or screen overlap");
                Check(x>=270||y+height<=h-156,"physical keyboard overlap "+w+"x"+h+" x"+x+" y"+y);
                Check(width>0&&height>=18,"legibility");
                layout++;
            }
            ControlCard.Now=t+3425;Check(ControlCard.Get(out tint)!=null&&tint.A==127,"fade");
            ControlCard.Now=t+3600;Check(ControlCard.Get(out tint)==null,"timeout");
            labels++;
        }
        for(int i=1;i<=34;i++)Check(skipped[i]==8,"translation");
        Check(steps==153&&labels==272,"all recipe paths");
        Console.WriteLine("PASS 34 verified manual paths from an empty queue, {0} presses before G, both 1..4 and Shift+Q/E/R/F",steps);
        Console.WriteLine("PASS {0} captions, maximum width {1}, {2} layouts",labels,maxWidth,layout);
    }
    static void Main(string[] args){
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        mage.Player.Avatar=mage;GameStateManager.Instance.CurrentState=mage.PlayState;
        CheckRoute();Gates();TestLabels(args[0]);
        Console.WriteLine("PASS {0} checks, including 12288 keyboard routing states, gates, expiration and cache",checks);
    }
}
