using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
class Functional {
    static Assembly game,mod,mock;
    static string root,build;
    static Type hooks;
    static int checks;
    const BindingFlags Any=BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Assembly Resolve(object sender,ResolveEventArgs ev) {
        string name=new AssemblyName(ev.Name).Name;
        if(name=="Magicka")return game;
        if(name=="MagickaFirstPerson")return mod;
        if(name=="PolygonHead")return Assembly.LoadFrom(Path.Combine(build,"PolygonHead.FPS.staged.dll"));
        string lib=Path.Combine(root,name+".dll");
        return File.Exists(lib)?Assembly.LoadFrom(lib):null;
    }
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);checks++;}
    static void Jit(MethodBase method) {
        RuntimeHelpers.PrepareMethod(method.MethodHandle);
        Console.WriteLine("JIT {0}::{1}",method.DeclaringType,method.Name);
    }
    static void Load() {
        ProcessStartInfo psi=new ProcessStartInfo("Inspect.exe","\""+Path.Combine(build,"Magicka.FPS.staged.exe")+"\"");
        psi.UseShellExecute=false;psi.RedirectStandardOutput=true;psi.CreateNoWindow=true;
        using(Process p=Process.Start(psi))
        using(BinaryReader input=new BinaryReader(p.StandardOutput.BaseStream)) {
            byte[] data=input.ReadBytes(input.ReadInt32());
            byte[] test=input.ReadBytes(input.ReadInt32());
            p.WaitForExit();Check(p.ExitCode==0,"IL inspector");
            game=Assembly.Load(data);
            mod=Assembly.LoadFrom("MagickaFirstPerson.dll");
            mock=Assembly.Load(test);
        }
        hooks=mod.GetType("MagickaFirstPerson.RuntimeHooks",true);
        Jit(hooks.GetMethod("ShowUpperElementKeys",Any));
        Jit(hooks.GetMethod("ElementKeyColor",Any));
    }
    static void Set(string name,bool value){
        hooks.GetField(name,Any).SetValue(null,value);
    }
    static bool Near(float a,float b){return Math.Abs(a-b)<.00001f;}
    static object Dial() {return hooks.GetField("sDial",Any).GetValue(null);}
    static void Press(int mask,bool shift) {
        object state=Dial();
        state.GetType().GetMethod("Poll",Any).Invoke(state,new object[]{mask,shift,false,false,false,false,0,0});
    }
    static int Pressed(){object state=Dial(); return (int)state.GetType().GetField("Pressed",Any).GetValue(state);}
    static void CheckDial(){
        object state=Dial();
        Type bindings=game.GetType("Magicka.KeyboardBindings");
        Type elements=game.GetType("Magicka.Elements");
        MethodInfo index=game.GetType("Magicka.Defines").GetMethod("ElementIndex",Any);
        int[] tiles={3,4,5,0,2,1,6,7};
        for(int i=0;i<8;i++){
            int binding=(int)state.GetType().GetMethod("Binding",Any).Invoke(null,new object[]{i});
            string name=Enum.GetName(bindings,binding);
            object element=Enum.Parse(elements,name);
            int tile=(int)index.Invoke(null,new object[]{element});
            Check(tile==tiles[i],"wrong atlas index");
            Console.WriteLine("dial {0} binding {1} {2} tile {3}",i,binding,name,tile);
        }
        foreach(bool shift in new bool[]{false,true}){
            for(int i=0;i<8;i++){
                Press(0,shift);Press(1<<i,shift);
                Check(Pressed()==(1<<(shift?i&3:i)),"wrong physical key result");
                Press(1<<i,!shift);Check(Pressed()==0,"Shift change duplicated a held key");
            }
        }
        state.GetType().GetMethod("Reset",Any).Invoke(state,null);
        Set("sEnabled",true);Set("sDrawActive",true);Set("sRemapped",true);
        hooks.GetField("sSpellProfile",Any).SetValue(null,"fps_dial");
        Set("sRenderActive",false);Press(0,true);
        Check(!(bool)hooks.GetMethod("ShowUpperElementKeys",Any).Invoke(null,null),"non-FPS view redirected");
        Set("sRenderActive",true);
        Console.WriteLine("PASS 8 native ring elements, 16 physical edges, held-key shift and non-FPS fallback");
    }
    static void Test() {
        bool synthetic=hooks.GetField("LayeredSpells",Any)!=null;
        if(!synthetic)CheckDial();
        const string owner="Magicka.GameLogic.UI.KeyboardHUD+RenderData";
        Type real=game.GetType(owner,true);
        Jit(real.GetMethod("Draw",Any));Jit(real.GetMethod("DrawIcon",Any));
        Type t=mock.GetType(owner,true), iconType=mock.GetType("Magicka.GameLogic.UI.KeyboardHUD+Icon",true);
        object view=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
        Array icons=Array.CreateInstance(iconType,8);
        int[] label=new int[8];
        Vector4[] color=new Vector4[8];
        t.GetField("ProbeColors",Any).SetValue(view,color);
        t.GetField("ProbeGlyphs",Any).SetValue(view,label);
        t.GetField("Icons",Any).SetValue(view,icons);
        int[] alt={0,4,3,3,4,5,5,0};
        int[] order={1,6,7,2,4,5,0,3};
        string[] labels={"R","1","4","F","Q","E","2","3"};
        MethodInfo draw=t.GetMethod("Draw",Any);
        int frames=0;
        foreach(float intensity in new float[]{0f,.2f,.75f,1f,3.5f,20f}){
            for(int i=0;i<8;i++){
                object icon=Activator.CreateInstance(iconType);
                iconType.GetField("Intensity").SetValue(icon,intensity);
                iconType.GetField("Saturation").SetValue(icon,i/8f);
                iconType.GetField("Enabled").SetValue(icon,(i&1)!=0);
                icons.SetValue(icon,i);
            }
            for(int flags=0;flags<32;flags++) {
                Set("sEnabled",(flags&1)!=0);
                Set("sDrawActive",(flags&2)!=0);
                Set("sRemapped",(flags&4)!=0);
                if(synthetic) {
                    Set("LayeredSpells",(flags&8)!=0);
                    Set("SecondSpellLayer",(flags&16)!=0);
                } else hooks.GetField("sSpellProfile",Any).SetValue(null,(flags&8)!=0?"fps_dial":"fps");
                for(int phase=0;phase<2;phase++){
                    bool shift=((flags&16)!=0)^(phase!=0);
                    bool active=(flags&15)==15 && shift;
                    if(!synthetic)Press(0,shift);
                    for(int i=0;i<8;i++)label[i]=-1;
                    draw.Invoke(view,new object[]{.016f});frames++;
                    bool captured=(bool)t.GetField("mFpsUpperKeys",Any).GetValue(view);
                    Check(captured==active,"wrong frame snapshot");
                    if(synthetic)Check((bool)hooks.GetField("SecondSpellLayer",Any).GetValue(null)==!shift,"edge not simulated");
                    string keys="";
                    for(int j=0;j<8;j++){
                        int i=order[j];
                        Check(label[i]==(active?alt[i]:i),"wrong glyph for "+i);
                        keys+=labels[label[i]];
                        float expected=active?intensity*(j<4?1.12f:.50f):intensity;
                        Check(Near(color[i].X,expected)&&Near(color[i].Y,expected)&&Near(color[i].Z,expected)&&color[i].W==1f,"wrong tint or alpha");
                        object icon=icons.GetValue(i);
                        Check((float)iconType.GetField("Intensity").GetValue(icon)==intensity &&
                            (float)iconType.GetField("Saturation").GetValue(icon)==i/8f &&
                            (bool)iconType.GetField("Enabled").GetValue(icon)==((i&1)!=0),"mutated cooldown/enable state");
                    }
                    Check(keys==(active?"QERFQERF":"1234QERF"),"bad label row");
                }
            }
        }
        Console.WriteLine("PASS {0} frames. 8 original icon calls per frame, {1}.",frames,synthetic?"Shift toggled after the first draw":"real SpellDial.Poll");
        Console.WriteLine("PASS native 1234/QERF, shifted QERF/QERF, 32 mode combinations, 6 intensity levels.");
    }
    static int Main(string[] args) {
        try {
            build=Path.GetFullPath(args[0]);root=Path.GetFullPath(args[1]);
            AppDomain.CurrentDomain.AssemblyResolve+=new ResolveEventHandler(Resolve);
            Load();Test();
            Console.WriteLine("PASS {0} checks. No game entry point or GPU calls.",checks);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

