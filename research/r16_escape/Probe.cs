// Compiles against test doubles, using the exact patched Thaw and tutorial methods.
// No game assembly or game objects are loaded.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Drawing;
using MagickaFirstPerson;
using Magicka.Graphics;

namespace Magicka
{
    class StaticList<T> : List<T> { }
    namespace GameLogic.Entities.CharacterStates { class ChargeState { } }
    namespace Graphics
    {
        class TutorialManager
        {
            private static TutorialManager mSingelton = new TutorialManager();
            private Elements mEnabledElements;
            private bool[] mEnabledCastTypes;
            public static void Set(Elements e, bool[] enabled)
            {
                mSingelton.mEnabledElements=e;
                mSingelton.mEnabledCastTypes=enabled;
            }
        }
    }
    namespace Misc
    {
        class Singleton<T> where T:new() { public static readonly T Instance = new T(); }
    }
    namespace CoreFramework.CoreGame
    {
        class ElementManager
        {
            public bool Enabled=true, Ready=true;
            public ElementManager GetElement(Elements e) { return this; }
            public bool CanCast(Elements e) { return e==Elements.Fire && Ready; }
        }
    }
}
enum Elements { None=0, Fire=8, Earth=1 }
enum StatusEffects { None=0, Wet=2, Frozen=4, Greased=64 }
enum CastType { None=0, Force=1, Self=3, Magick=5 }
class Defines { public const float SPELL_DAMAGE_SELF_FIRE=60f; }
class Game { }
class Spell { public Elements Element=Elements.Fire; public float FireMagnitude=1f; }
class Player { public List<int> InputQueue = new List<int>(); }
class Avatar
{
    public StatusEffects status = StatusEffects.Frozen;
    public float frozen=1f, HitPoints=939.9855f;
    public bool Dead,IsImmortal,IsEthereal,IsStunned,IsGripped,IsEntangled,IsInAEvent;
    public bool IsBlocking,IsFocused,IsSelfShielded=true,IsSolidSelfShielded=true;
    public bool changed;
    internal bool Polymorphed { get {return changed;} }
    public object CurrentSpell,CurrentState;
    public CastType CastType;
    public Player Player = new Player();
    public Magicka.StaticList<Spell> SpellQueue=new Magicka.StaticList<Spell>();
    public bool HasStatus(StatusEffects f) {return (status&f)==f;}
    public float StatusMagnitude(StatusEffects f){return f==StatusEffects.Frozen?frozen:0f;}
}
class Probe
{
    static bool sButtonRoute=true,sInputAllowedAtStart=true,sRemapped=true,FpsLayout=true;
    static bool sControlHelp,sDialTick,sBuilding,sGripped,SecondSpellLayer;
    private static readonly PropertyInfo Shape = typeof(Avatar)
        .GetProperty("Polymorphed", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    private static FieldInfo tutorial, enabledElements, enabledCasts;
    // INSERT_METHODS
    static int checks;
    static void Check(bool test,string name)
    {
        if(!test)throw new Exception(name);
        ++checks;
    }
    static void ExpectNone(Avatar a,string name){Check(Thaw(a)==null,name);}
    static void Layout(string text)
    {
        using (Bitmap b=new Bitmap(1,1))
        using (Graphics g=Graphics.FromImage(b))
        using (Font font=new Font("Segoe UI",18,FontStyle.Bold,GraphicsUnit.Pixel))
        {
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int width=(int)Math.Ceiling(g.MeasureString(text,font).Width)+26;
            foreach(int w in new int[]{800,1280,1920})
            {
                int h=w*9/16;
                float scale=Math.Min(w/1120f,h/660f);
                float fit=Math.Min(scale,w*.56f/width);
                int rw=(int)(width*fit),rh=(int)(34*fit),left=(w-rw)/2,top=(int)(h*.68f);
                if(left<272 && top+rh>h-158)left=Math.Min(272,w-rw);
                Check(left>=0 && left+rw<=w && (left>=272 || top+rh<=h-158) &&
                    top>h/2 && top+rh<h*.75f,"layout");
                Console.WriteLine("row {0}x{1} @ {2},{3} size {4}x{5}",w,h,left,top,rw,rh);
            }
        }
    }
    static int Main()
    {
        bool[] cast=new bool[6];
        cast[(int)CastType.Self]=true;
        TutorialManager.Set(Elements.Fire,cast);
        Avatar a=new Avatar();
        string one=Thaw(a);
        Check(one!=null && one.IndexOf("F,")>=0 && one.IndexOf("C")>0 && one.IndexOf("урон")>0,"B23/24 armor");
        Check(a.SpellQueue.Count==0 && a.frozen==1f && a.HitPoints==939.9855f,"no actions");
        Layout(one);
        SecondSpellLayer=true;ExpectNone(a,"Shift+F is Cold");SecondSpellLayer=false;
        Magicka.CoreFramework.CoreGame.ElementManager e=Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance;
        e.Ready=false;ExpectNone(a,"Fire cooldown");
        a.SpellQueue.Add(new Spell());
        string two=Thaw(a);
        Check(two!=null && two.IndexOf("C")>0 && two.IndexOf("F")<0 && two.IndexOf("урон")>0,"real F slot");
        Layout(two);
        Check(a.SpellQueue.Count==1 && a.SpellQueue[0].Element==Elements.Fire,"read only");
        e.Ready=true;
        a.SpellQueue[0].Element=Elements.Earth;ExpectNone(a,"different element");
        a.SpellQueue[0].Element=Elements.Fire;a.SpellQueue[0].FireMagnitude=2f;ExpectNone(a,"boosted F");
        a.SpellQueue[0].FireMagnitude=1f;a.SpellQueue.Add(new Spell());ExpectNone(a,"two slots");
        a.SpellQueue.Clear();a.IsSolidSelfShielded=false;ExpectNone(a,"bubble");
        a.IsSelfShielded=false;Check(Thaw(a)==one,"unshielded warning");
        a.Player.InputQueue.Add(1);ExpectNone(a,"unresolved direction");a.Player.InputQueue.Clear();
        a.changed=true;ExpectNone(a,"polymorph");a.changed=false;
        a.status=StatusEffects.None;ExpectNone(a,"not frozen");
        a.status=StatusEffects.Frozen|StatusEffects.Greased;ExpectNone(a,"greased");
        a.status=StatusEffects.Frozen|StatusEffects.Wet;ExpectNone(a,"wet");
        a.status=StatusEffects.Frozen;
        a.frozen=.125f;ExpectNone(a,"last half second");a.frozen=0;ExpectNone(a,"stale flag");a.frozen=1;
        a.HitPoints=120;ExpectNone(a,"low HP");a.HitPoints=900;
        a.CurrentState=new Magicka.GameLogic.Entities.CharacterStates.ChargeState();ExpectNone(a,"charging");a.CurrentState=null;
        a.CurrentSpell=new object();ExpectNone(a,"casting");a.CurrentSpell=null;
        a.CastType=CastType.Force;ExpectNone(a,"cast mode");a.CastType=CastType.None;
        foreach(string name in new string[]{"Dead","IsImmortal","IsEthereal","IsStunned","IsGripped",
            "IsEntangled","IsInAEvent","IsBlocking","IsFocused"})
        {
            FieldInfo f=typeof(Avatar).GetField(name);
            f.SetValue(a,true);ExpectNone(a,name);f.SetValue(a,false);
        }
        foreach(string name in new string[]{"sButtonRoute","sInputAllowedAtStart","sRemapped","FpsLayout",
            "sControlHelp","sDialTick","sBuilding","sGripped"})
        {
            FieldInfo f=typeof(Probe).GetField(name,BindingFlags.Static|BindingFlags.NonPublic);
            bool v=(bool)f.GetValue(null);f.SetValue(null,!v);ExpectNone(a,name);f.SetValue(null,v);
        }
        e.Enabled=false;ExpectNone(a,"Fire disabled");e.Enabled=true;
        TutorialManager.Set(Elements.None,cast);ExpectNone(a,"Fire tutorial");
        TutorialManager.Set(Elements.Fire,new bool[6]);ExpectNone(a,"Self tutorial");
        TutorialManager.Set(Elements.Fire,new bool[1]);ExpectNone(a,"short cast table");
        TutorialManager.Set(Elements.Fire,cast);Check(Thaw(a)==one,"recovery");
        SpellDial dial=new SpellDial();
        dial.Poll(0,false,false,false,false,false,0,0);
        dial.Poll(128,false,false,false,false,false,0,0);Check(dial.Pressed==128,"F edge");
        dial.Poll(128,false,false,false,false,false,0,0);Check(dial.Pressed==0,"F held");
        dial.Poll(0,false,false,false,false,false,0,0);
        dial.Poll(128,true,false,false,false,false,0,0);Check(dial.Pressed==8,"Shift+F");
        FpsButtons buttons=new FpsButtons();
        buttons.Update(false,false,false,false,false,false);
        buttons.Update(false,false,true,false,false,false);Check(buttons.Query(false,9,1),"self edge");
        buttons.Update(false,false,true,false,false,false);Check(!buttons.Query(false,9,1),"self held");
        Console.WriteLine("PASS {0} checks on extracted Thaw, tutorial, R15z buttons, dial, layout",checks);
        return 0;
    }
}
