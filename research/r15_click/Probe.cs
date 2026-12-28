// Check.ps1 inserts the source methods under test at the marker below.
// All avatars, inputs, states and clocks are stand-ins. No game assemblies
// are loaded. FpsButtons, SpellDial and SwordStroke are the source files.
using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using MagickaFirstPerson;
namespace XNAnimation.Controllers {
    class Clip { public float Duration; public Clip(float value){ Duration=value; } }
    class AnimationController {
        public Clip AnimationClip,CrossFadeAnimationClip;
        public float Time,CrossFadeTime,CrossFadeDuration;
        public bool CrossFadeEnabled;
    }
}
namespace Magicka { enum Animations { attack_melee0, attack_melee1, attack_recoil } }
namespace FirstPersonMod.Research.Hands {
 using XNAnimation.Controllers;
 using Magicka;
 class Avatar {
    public AnimationController AnimationController=new AnimationController();
    public bool WieldingGun, Dead;
    public Animations CurrentAnimation;
    public AnimationAction[] Actions = {new DealDamage()};
 }
 class Item { public string Name; }
 class AnimationAction { public float From=.55f,To=.65f; }
 class DealDamage : AnimationAction {}
 class RuntimeHooks { public static int SwordDirection; }
 class NativeGeometryProbe { public static void Log(string s) {} }
 class Probe {
    static object timedClip, sWeapon = new object();
    static SwordStroke? recoilStart;
    static float recoilBlend;
    static SwordCut cut;
    static float lastClipTime,contactTime,ViewmodelFovRadians;
    static SwordStroke stroke;
    static int loggedAttacks;
    static bool alternateSwing,EnablePoseDiagnostics;
    static Type sNativeAttackStateType=typeof(Avatar);
    static FieldInfo actionList=typeof(Avatar).GetField("Actions");
    static FieldInfo damageStart=typeof(AnimationAction).GetField("From");
    static FieldInfo damageEnd=typeof(AnimationAction).GetField("To");
    // INSERT_METHODS
    static void Check(bool value,string label) { if(!value) throw new Exception(label); }
    static bool Same(SwordStroke a,SwordStroke b) {
        return (a.Grip-b.Grip).LengthSquared()<.000001f &&
            (a.Blade-b.Blade).LengthSquared()<.000001f &&
            Math.Abs(a.Reach-b.Reach)<.00001f && Math.Abs(a.Roll-b.Roll)<.00001f;
    }
    static Vector2 Screen(SwordStroke pose) {
        // XNB stone center from r15_excalibur/checks.txt, same 480x270 as Track.py
        Vector3 stone = Vector3.Transform(new Vector3(.1000693f,1.073644f,.02634731f),
            pose.Transform(Matrix.Identity,Vector3.Zero));
        float scale=-135f/(float)Math.Tan(ViewmodelFovRadians*.5f)/stone.Z;
        return new Vector2(240f+stone.X*scale,135f-stone.Y*scale);
    }
    static bool baseline;
    static int runs, falseCuts, steps;
    static float peak, step60;
    static void Simulate(string name,int fps,int fov,int direction,float hitTime,float duration) {
        Avatar avatar=new Avatar();
        Item weapon=new Item();weapon.Name=name;
        AnimationController c = avatar.AnimationController;
        RuntimeHooks.SwordDirection=direction;
        ViewmodelFovRadians=MathHelper.ToRadians(fov);
        alternateSwing=false;
        SwordStroke ready=stroke=Swing(avatar,null,weapon);
        c.AnimationClip=new Clip(.833f);
        c.CrossFadeEnabled=true;
        stroke=Swing(avatar,sNativeAttackStateType,weapon);
        Check(Same(stroke,ready),"ordinary entry blend");
        c.CrossFadeEnabled=false;
        c.Time=c.AnimationClip.Duration*hitTime;
        SwordStroke struck=stroke=Swing(avatar,sNativeAttackStateType,weapon);
        Check(Math.Abs(contactTime-.583f)<1e-5f && stroke.Reach>.1f,"real contact");
        SwordCut realCut=cut; bool expectedAlternate=alternateSwing;
        avatar.CurrentAnimation=Animations.attack_recoil;
        c.CrossFadeEnabled=true;
        c.CrossFadeDuration=duration==.167f ? .05f : .1f;
        c.CrossFadeAnimationClip=new Clip(duration);
        float blend=c.CrossFadeDuration;
        float reach=struck.Reach;
        Vector2 prev=Screen(struck);
        bool crossed=false;
        for(int i=0;i<=Math.Ceiling(blend*fps);i++){
            c.CrossFadeTime=Math.Min(i/(float)fps,blend);
            stroke=Swing(avatar,sNativeAttackStateType,weapon);
            if(i==0 && !baseline) Check(Same(stroke,struck),"position snap");
            if(!baseline){
                float p=c.CrossFadeTime/(blend+duration);
                Check(Math.Abs(stroke.Reach-struck.Reach*(1-p*p*(3-2*p)))<.00001f,"blend clock");
            }
            CheckClock(avatar,weapon,ref reach,ref prev,fps,i==0);
        }
        c.CrossFadeEnabled=false;
        c.CrossFadeTime=c.CrossFadeDuration=0f;
        c.AnimationClip=c.CrossFadeAnimationClip;
        c.CrossFadeAnimationClip=null;
        avatar.Actions=null; // native recoil has no DealDamage
        for(int i=0;i<=(int)Math.Ceiling(fps*duration);i++){
            c.Time=Math.Min(duration,i/(float)fps);
            stroke=Swing(avatar,sNativeAttackStateType,weapon);
            if(timedClip==c.AnimationClip) crossed=true;
            if(!baseline){
                float p=(blend+c.Time)/(blend+duration);
                Check(Math.Abs(stroke.Reach-struck.Reach*(1-p*p*(3-2*p)))<.00001f,"native clocks");
            }
            CheckClock(avatar,weapon,ref reach,ref prev,fps,false);
        }
        ++runs; if(crossed) ++falseCuts;
        if(!baseline){
            Check(timedClip==null && realCut==cut && expectedAlternate==alternateSwing,"recoil treated as next cut");
            Check(Same(stroke,ready),"recoil end");
        }
        stroke=Swing(avatar,null,weapon);
        Check(Same(stroke,ready),"idle after recoil");
        avatar.CurrentAnimation=Animations.attack_melee1;
        c.AnimationClip=new Clip(.833f);c.Time=0f;
        stroke=Swing(avatar,sNativeAttackStateType,weapon);
        if(!baseline) Check(cut==SwordStroke.Select(direction,expectedAlternate),"next real cut direction");
        c.Time=.48f;
        stroke=Swing(avatar,sNativeAttackStateType,weapon);
        avatar.CurrentAnimation=Animations.attack_recoil;c.CrossFadeEnabled=true;
        stroke=Swing(avatar,sNativeAttackStateType,weapon);
        avatar.Dead=true;stroke=Swing(avatar,sNativeAttackStateType,weapon);
        Check(Same(stroke,ready),"death");
        avatar.Dead=false;avatar.WieldingGun=true;stroke=Swing(avatar,sNativeAttackStateType,weapon);
        Check(Same(stroke,ready),"gun");
        avatar.WieldingGun=false;stroke=Swing(avatar,sNativeAttackStateType,weapon);
        Check(Same(stroke,ready),"no stale pose after interruption");
    }
    static void CheckClock(Avatar avatar, Item weapon, ref float reach,ref Vector2 prev,int fps,bool first){
        Check(Math.Abs(stroke.Blade.Length()-1f)<.00001f,"unit blade");
        if(!baseline) {
            Check(stroke.Reach<=reach+.00001f,"secondary extension");
            Check(Same(stroke,Swing(avatar,sNativeAttackStateType,weapon)),"paused clock");
        }
        if(weapon.Name=="weapon_excalibur"&&fps==60){
            Vector2 now=Screen(stroke);
            float step=(now-prev).Length(); prev=now;
            step60=Math.Max(step60,step);
            if(first)peak=Math.Max(peak,step);
        }
        reach=stroke.Reach;
        ++steps;
    }
    static int Series(int[] intervals,bool[] shifts,int hz,int phase,bool near) {
        SpellDial dial=new SpellDial(); FpsButtons buttons=new FpsButtons();
        int end=0;
        foreach(int delay in intervals) end+=delay;
        int attacks=0,releases=0;
        for(double ms=-90+phase;ms<end+90;ms+=1000.0/hz){
            int time=0; bool left=false,shift=false;
            for(int j=0;j<intervals.Length;j+=2){
                if(ms>=time && ms<time+intervals[j]) { left=true;shift=shifts[j/2]; }
                time+=intervals[j]+intervals[j+1];
            }
            bool dialProfile=true;
            if(dial.Poll(0,shift,false,left,false,buttons.Casting || buttons.Attacking,0,0))
                buttons.Reset();
            buttons.Update(left,false,false,false,shift,!dialProfile && near);
            if(buttons.Query(false,13,0)){
                if(buttons.Query(false,11,1))++attacks;
                if(buttons.Query(false,11,2))++releases;
            }
        }
        Check(attacks==shifts.Length && releases==attacks,"press and release");
        return attacks;
    }
    static void Controls(){
        int inputs=0,trials=0;
        foreach(int hz in new int[]{20,30,60,120}) foreach(bool near in new bool[]{false,true})
        for(int phase=0; phase<1000/hz; ++phase) {
            inputs+=Series(new int[]{109,765,109,765,109,765,109,765},new bool[4],hz,phase,near);
            inputs+=Series(new int[]{988,315,183,447,183,447,109,200},new bool[]{false,true,true,false},hz,phase,near);
            inputs+=Series(new int[]{109,802,109,802,109,802},new bool[3],hz,phase,near);
            ++trials;
        }
        FpsButtons b=new FpsButtons();
        b.Update(false,false,false,false,false,false);
        b.Update(false,true,false,false,true,false);
        Check(!b.Attacking && b.Casting && b.Query(false,13,0) && b.Query(false,8,1) && !b.Query(false,11,1),"X2 area only");
        Console.WriteLine("PASS fps_dial {0} sampled series, {1} native press/release pairs. X2 routed to area.",trials*3,inputs);
    }
    static void Main(string[] args){
        baseline=args[0]=="before";
        if(!baseline) Controls();
        foreach(string name in new string[]{"weapon_excalibur","weapon_warhammer","weapon_gungnr","weapon_blade_of_chill","weapon_gloryblade","weapon_sword"})
        foreach(int hz in new int[]{30,60,120})
        foreach(int fov in new int[]{62,72,80})
        foreach(int dir in new int[]{-2,-1,0,1,2})
        foreach(float hit in new float[]{.55f,.583f,.61f,.65f})
        foreach(float duration in new float[]{.125f,.167f,.2f}) Simulate(name,hz,fov,dir,hit,duration);
        Console.WriteLine("{0}: {1} recoil paths, {2} samples, {3} false cuts, max center step on blend entry {4:F2}px, over whole return {5:F2}px (60Hz/480x270)",
            args[0],runs,steps,falseCuts,peak,step60);
        Check(falseCuts==(baseline?runs:0),"recoil acceptance");
    }
 }
}
