using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
class Inspect {
    static void Check(bool ok,string detail) {if(!ok)throw new Exception(detail);Console.WriteLine("PASS "+detail);}
    static bool Is(Instruction i,string type,string method){
        var m=i==null ? null : i.Operand as MethodReference;
        return m!=null&&m.DeclaringType.FullName==type&&m.Name==method;
    }
    static void Dump(MethodDefinition m,int start,int end){
        var il=m.Body.Instructions;
        Console.WriteLine(m.FullName);
        for(int i=Math.Max(0,start);i<Math.Min(il.Count,end);i++)Console.WriteLine("  "+il[i]);
    }
    static void NoSkip(MethodDefinition m,Instruction point){
        foreach(var i in m.Body.Instructions){
            if(i.Operand==point)throw new Exception("Jump to "+point);
            var sw=i.Operand as Instruction[];
            if(sw!=null&&sw.Contains(point))throw new Exception("Switch to "+point);
        }
    }
    const string Hooks="MagickaFirstPerson.RuntimeHooks";
    const string Notifier="Magicka.Graphics.NotifierButton";
    const string TextBox="Magicka.Graphics.Effects.TextBoxEffect";
    static void Main(string[] args){
        var stage=args[0];
        var game=AssemblyDefinition.ReadAssembly(Path.Combine(stage,"Magicka.FPS.staged.exe")).MainModule;
        var mod=AssemblyDefinition.ReadAssembly(Path.Combine(stage,"MagickaFirstPerson.dll")).MainModule;
        var old=AssemblyDefinition.ReadAssembly(args[1]).MainModule;
        var glyphs=game.GetType("Magicka.ButtonChar").Fields;
        int space=Convert.ToInt32(glyphs.Single(f=>f.Name=="SpaceBar").Constant);
        int none=Convert.ToInt32(glyphs.Single(f=>f.Name=="None").Constant);
        Console.WriteLine("SpaceBar={0} None={1}",space,none);
        using(var file=new StreamWriter("markers.txt")){
            file.WriteLine(space+" "+none);
            int bcount=0,hcount=0;
            foreach(var m in game.GetTypes().SelectMany(t=>t.Methods).Where(t=>t.HasBody)){
                var ins=m.Body.Instructions;
                var captures=ins.Where(i=>Is(i,Hooks,"BoostButtonIcon")||Is(i,Hooks,"HintBackground")).ToArray();
                if(captures.Length==0)continue;
                file.WriteLine(m.MetadataToken.ToInt32());
                var orig=old.GetType(m.DeclaringType.FullName).Methods.Single(t=>t.FullName==m.FullName);
                orig.Body.SimplifyMacros();
                var prev=orig.Body.Instructions;
                m.Body.SimplifyMacros();
                foreach(var i in captures){
                    var hook=(MethodReference)i.Operand;
                    var actual=mod.GetType(Hooks).Methods.Single(t=>t.FullName==hook.FullName);
                    Check(i.OpCode==OpCodes.Call&&actual.IsPublic&&actual.IsStatic,"matches public static "+actual.FullName);
                    Dump(m,ins.IndexOf(i)-(hook.Name=="BoostButtonIcon"?38:7),ins.IndexOf(i)+5);
                    if(hook.Name=="BoostButtonIcon"){
                        bcount++;
                        Check(i.Previous.Previous.OpCode==OpCodes.Ldc_I4&&(int)i.Previous.Previous.Operand==space&&i.Previous.OpCode==OpCodes.Ldc_I4&&(int)i.Previous.Operand==none,"SpaceBar and None supplied in order");
                        var show=i.Next.Next;
                        Check(Is(show,Notifier,"Show")&&((MethodReference)show.Operand).Parameters[1].ParameterType.FullName=="Magicka.ButtonChar","result used as ButtonChar, other arguments preserved");
                        NoSkip(m,i.Previous);NoSkip(m,i);NoSkip(m,i.Next);NoSkip(m,show);
                        Check(prev.Count(t=>Is(t,Notifier,"Show")&&t.Previous.Previous.OpCode==OpCodes.Ldc_I4&&(int)t.Previous.Previous.Operand==space)==2,"exactly two SpaceBar notifiers in original method");
                        Check(ins.Count(t=>Is(t,Notifier,"Show"))==prev.Count(t=>Is(t,Notifier,"Show")),"notifier call count unchanged");
                    } else {
                        hcount++;
                        var colors=ins.Where(t=>Is(t,TextBox,"set_Color")).ToArray();
                        var oldcolors=prev.Where(t=>Is(t,TextBox,"set_Color")).ToArray();
                        Check(colors.Length==2&&oldcolors.Length==2&&colors[0]==i.Next&&i.Previous.OpCode==OpCodes.Ldfld&&((FieldReference)i.Previous.Operand).Name=="mColor","only first of two TextBoxEffect colors receives hint hook");
                        NoSkip(m,colors[0]);NoSkip(m,i);
                        Check(colors[1].Previous.OpCode==oldcolors[1].Previous.OpCode&&((FieldReference)colors[1].Previous.Operand).FullName==((FieldReference)oldcolors[1].Previous.Operand).FullName,"second color path unaffected");
                        Dump(m,ins.IndexOf(colors[1])-3,ins.IndexOf(colors[1])+3);
                    }
                }
            }
            Check(bcount==2&&hcount==1,"two BoostButtonIcon sites and one HintBackground site");
        }
        foreach(var m in game.GetType(Notifier).Methods.Where(t=>t.HasBody))Dump(m,0,190);
        foreach(var m in game.GetType(Notifier).NestedTypes.SelectMany(t=>t.Methods).Where(t=>t.HasBody))Dump(m,0,300);
        var render=game.GetType(Notifier).NestedTypes.Single(t=>t.Name=="RenderData").Methods.Single(m=>m.Name=="Draw");
        var guards=render.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldc_I4&&(int)i.Operand==none).ToArray();
        Check(guards.Length==2&&guards[1].Next.OpCode==OpCodes.Bne_Un_S,"native notifier tests None before drawing the key");
        var keyed=(Instruction)guards[1].Next.Operand;
        var bypass=keyed.Previous;
        Check(((FieldReference)keyed.Next.Operand).Name=="mKey"&&bypass.OpCode==OpCodes.Br&&((Instruction)bypass.Operand).Offset>keyed.Offset,"None bypasses key draw while retaining native text");
        foreach(var m in mod.GetType("MagickaFirstPerson.HandsOverlay").Methods.Where(t=>t.Name=="Draw"))Dump(m,0,55);
        foreach(var m in mod.GetType(Hooks).Methods.Where(t=>new[]{"BoostButtonIcon","HintBackground","get_EscapePrompt","get_MagickPrompt","get_HudEnabled","get_RenderActive","get_FpsLayout","ResetButtons"}.Contains(t.Name)))Dump(m,0,38);
        foreach(var m in mod.GetType("MagickaFirstPerson.ControlCard").Methods.Where(t=>t.HasBody)){
            if(m.Name=="Draw"){
                Dump(m,0,198);
                var code=m.Body.Instructions;
                var ordered=new[]{"get_ControlHelp","get_EscapePrompt","get_MagickPrompt","get_AimCursor"};
                var calls=ordered.Select(n=>code.Single(i=>Is(i,Hooks,n))).ToArray();
                Check(calls.Select(k=>k.Offset).SequenceEqual(calls.Select(k=>k.Offset).OrderBy(n=>n)),"drawing priorities: F1, escape, magick, use");
                foreach(string prompt in new[]{"escape","magick"}){
                    var branch=calls[prompt=="escape"?1:2].Next;
                    Check(branch.OpCode==OpCodes.Brtrue_S&&((FieldReference)((Instruction)branch.Operand).Operand).Name==prompt,"correct branch for "+prompt);
                }
            }
            var literals=m.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldstr).Select(i=>(string)i.Operand).ToArray();
            File.WriteAllLines(m.Name+"-captions.txt",literals);
        }
    }
}
