using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
class Functional {
    public enum ActionId {
        Water,Life,Shield,Cold,Lightning,Arcane,Earth,Fire,Boost,Shift,
        Block,Inventory,Move,Cast,CastSelf,PrevMagick,NextMagick
    }
    public enum MouseButton { Left,Right,Middle,ScrollUp,ScrollDown,X1,X2 }
    public struct Binding { public byte Button; public bool IsMouse; }
    public class FakeController {
        public Binding[] Bindings = new Binding[17];
        public void SetKey(ActionId id,Keys key) {
            Bindings[(int)id].Button=(byte)key;Bindings[(int)id].IsMouse=false;
        }
        public static bool MouseAllowed(MouseButton button, ActionId action){return true;}
    }
    static string path,game;
    static Type hooks;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static int checks;
    static void Check(bool ok,string detail) {
        if(!ok)throw new Exception(detail);checks++;
    }
    static void Jit(MethodBase m) {
        RuntimeHelpers.PrepareMethod(m.MethodHandle);
        Console.WriteLine("JIT {0}::{1}",m.DeclaringType,m.Name);
    }
    static Assembly Resolve(object sender,ResolveEventArgs ev) {
        string name=new AssemblyName(ev.Name).Name;
        if(name=="Magicka")return Assembly.LoadFrom(Path.Combine(path,"Magicka.FPS.staged.exe"));
        if(name=="PolygonHead")return Assembly.LoadFrom(Path.Combine(path,"PolygonHead.FPS.staged.dll"));
        if(name=="MagickaFirstPerson")return Assembly.LoadFrom(Path.Combine(path,name+".dll"));
        string lib=Path.Combine(game,name+".dll");
        if(File.Exists(lib))return Assembly.LoadFrom(lib);
        return null;
    }
    static void Set(string key,object val){hooks.GetField(key,Static).SetValue(null,val);}
    static bool Get(string key){return (bool)hooks.GetProperty(key,Static).GetValue(null,null);}
    static object Call(string method,params object[] args){return hooks.GetMethod(method,Static).Invoke(null,args);}
    static bool Near(float a,float b){return Math.Abs(a-b)<.00001f;}
    static int Main(string[] args) {
        try {
            System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
            path=Path.GetFullPath(args[0]);game=Path.GetFullPath(args[1]);
            AppDomain.CurrentDomain.AssemblyResolve+=new ResolveEventHandler(Resolve);
            CheckRuntime();
            Console.WriteLine("PASS {0} checks",checks);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void CheckRuntime(){
        Assembly original=Assembly.LoadFrom(Path.Combine(path,"Magicka.FPS.staged.exe"));
        Assembly mod=Assembly.LoadFrom(Path.Combine(path,"MagickaFirstPerson.dll"));
        hooks=mod.GetType("MagickaFirstPerson.RuntimeHooks",true);
        Console.WriteLine("CLR {0} {1}-bit, XNA {2}",Environment.Version,IntPtr.Size*8,typeof(Vector4).Assembly.FullName);
        string[] lines=File.ReadAllLines("markers.txt");
        int space=int.Parse(lines[0].Split(' ')[0]),none=int.Parse(lines[0].Split(' ')[1]);
        for(int i=1;i<lines.Length;i++){
            MethodBase m=original.ManifestModule.ResolveMethod(int.Parse(lines[i]));
            if(m.DeclaringType.TypeInitializer!=null){
                // This controller's .cctor calls SaveManager.LoadDefaults.
                // Leave it uninitialized. Inspect.cs validates the caller offline.
                Console.WriteLine("IL only (native .cctor) {0}::{1}",m.DeclaringType,m.Name);
                continue;
            }
            Jit(m);
        }
        foreach(string name in new string[]{"HintBackground","BoostButtonIcon","get_EscapePrompt","get_MagickPrompt","get_HudEnabled","get_RenderActive","get_FpsLayout","ResetButtons"})Jit(hooks.GetMethod(name,Static));
        Type card=mod.GetType("MagickaFirstPerson.ControlCard",true);
        Jit(card.GetMethod("Draw",Static));
        Jit(card.GetMethod("Make",Static));
        Jit(mod.GetType("MagickaFirstPerson.HandsOverlay",true).GetMethod("Draw",Static));
        int configs=0,hidden=0,alphas=0;
        foreach(string profile in new string[]{"fps","fps_5button","default","other",null}){
            Set("sSpellProfile",profile);
            for(int i=0;i<16;++i){
                bool enabled=(i&1)!=0,remapped=(i&2)!=0,draw=(i&4)!=0,render=(i&8)!=0;
                Set("sEnabled",enabled);Set("sRemapped",remapped);Set("sDrawActive",draw);Set("sRenderActive",render);
                bool hide=enabled&&remapped&&draw;
                bool active=enabled&&remapped&&profile=="fps";
                Check((int)Call("TutorialIcons",0x10000,"Cut it with LMB.")==(active?0:0x10000),"attack icon");
                Check((int)Call("TutorialIcons",1,"Press V to take the sword.")==(active?0:1),"interact icon");
                Check((int)Call("TutorialIcons",0x4006,"Press G.")==(enabled&&remapped?6:0x4006),"magick combo");
                Check((int)Call("TutorialIcons",0x4006,"Unknown key.")==0x4006,"unknown language");
                Check((int)Call("TutorialIcons",0x600,"R F")==0x600,"fireball sequence");
                Check((int)Call("TutorialIcons",0x10000,"Unknown") == 0x10000,"native fallback");
                Check((int)Call("TutorialIcons",1,"") == 1,"empty text");
                Check(Get("FpsLayout")==(profile=="fps"),"FpsLayout");
                Check(Get("HudEnabled")== (enabled&&draw),"HudEnabled");
                Check(Get("RenderActive")== (enabled&&render),"RenderActive");
                int key=(int)Call("BoostButtonIcon",space,none);
                Check(key==(hide?none:space),"glyph mismatch "+i+" profile="+profile);
                Check((int)Call("BoostButtonIcon",77,99)==(hide?99:77),"glyph ignores arguments");
                if(key==none)hidden++;
                foreach(float alpha in new float[]{0f,.01f,.125f,.25f,.4999f,.5f,.6f,1f}){
                    Vector4 src=new Vector4(.89f,.7f,.63f,alpha);
                    Vector4 result=(Vector4)Call("HintBackground",src);
                    if(enabled&&render)Check(Near(result.X,.30f)&&Near(result.Y,.29f)&&Near(result.Z,.27f)&&Near(result.W,Math.Min(1f,alpha*1.94f)),"wrong tint");
                    else Check(result==src,"native color changed");
                    alphas++;
                }
                for(int state=0;state<4;state++){
                    Set("sGripped",(state&1)!=0);Set("sChantingMagick",(state&2)!=0);
                    Check(Get("EscapePrompt")==((state&1)!=0),"grip not independent");
                    Check(Get("MagickPrompt")==((state&2)!=0),"chant not independent");
                    Call("ResetButtons");
                    Check(!Get("EscapePrompt")&&!Get("MagickPrompt"),"stale prompt");
                }
                configs++;
            }
        }
        Console.WriteLine("Configurations {0}, suppressed SpaceBar {1}, alpha tests {2}, grip/chant/reset tests {3}",configs,hidden,alphas,configs*4);
        Check(configs==80&&hidden==10,"wrong configuration coverage");
        foreach (float dt in new float[] { 1f/30f,1f/60f,1f/120f }) {
            float a=3.12f;
            for(int i=0;i<150;i++){
                float b=(float)Call("CutsceneTurn",a,-3.12f,dt);
                float arc=MathHelper.WrapAngle(b-a);
                Check(arc>=-.00001f && arc<=dt*2.951f,"heading wrap or rate");
                a=b;
            }
            Check(Math.Abs(MathHelper.WrapAngle(a+3.12f))<.001f,"did not approach cinematic heading");
        }
        Type profiles=mod.GetType("MagickaFirstPerson.SpellProfileBindings",true);
        MethodInfo apply=profiles.GetMethod("Apply",Static);
        foreach(string choice in new string[]{"fps","fps_5button","default"}){
            FakeController input=new FakeController();
            input.SetKey(ActionId.Boost,Keys.Space);
            apply.Invoke(null,new object[]{input,input.Bindings,choice,false,typeof(ActionId),
                typeof(FakeController).GetMethod("SetKey"),typeof(FakeController).GetMethod("MouseAllowed"),typeof(MouseButton)});
            Set("sEnabled",true);Set("sDrawActive",true);Set("sRenderActive",true);
            Set("sRemapped",true);Set("sSpellProfile",choice);
            int displayed=(int)Call("BoostButtonIcon",space,none);
            Keys assigned=(Keys)input.Bindings[(int)ActionId.Boost].Button;
            Console.WriteLine("PROFILE {0}: Boost={1}, glyph={2}, card allowed={3}",choice,assigned,displayed,Get("FpsLayout")&&Get("HudEnabled"));
            if(assigned==Keys.G&&displayed==space)Console.WriteLine("WARNING: profile "+choice+" keeps a SpaceBar glyph for Boost=G");
            Check(assigned==Keys.G && displayed==none,"Boost mapping");
        }
        foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies()){
            string name=a.GetName().Name;
            if(name!="Magicka"&&name!="MagickaFirstPerson"&&name!="PolygonHead")continue;
            Console.WriteLine("Checked "+a.Location);
            Check(a.Location.StartsWith(path+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"loaded wrong build "+name);
        }
    }
}

