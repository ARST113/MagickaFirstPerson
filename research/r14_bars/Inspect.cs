using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
class Inspect {
    const string Hud="Magicka.GameLogic.UI.";
    const BindingFlags Flags = BindingFlags.Static|BindingFlags.NonPublic;
    static readonly string[] Names = { "Healthbars", "FloatingTextManager" };
    static void Check(bool yes,string message) { if(!yes)throw new Exception(message); }
    static void Send(AssemblyDefinition asm, BinaryWriter pipe) {
        using (var stream = new MemoryStream()) {
            asm.Write(stream);
            pipe.Write((int)stream.Length); pipe.Write(stream.GetBuffer(),0,(int)stream.Length);
        }
    }
    static bool IsHook(Instruction i) {
        var m = i.Operand as MethodReference;
        return m!=null && m.DeclaringType.FullName=="MagickaFirstPerson.RuntimeHooks" &&
            m.Name=="VisibleWorldIndicators";
    }
    static void InspectHud(AssemblyDefinition asm,string name) {
        var t=asm.MainModule.GetType(Hud+name+"/RenderData");
        var pre=t.Methods.Single(m=>m.Name=="PreRenderUpdate");
        var draw=t.Methods.Single(m=>m.Name=="Draw");
        var matrix=t.Fields.Single(m=>m.Name=="mFpsIndicatorProjection");
        Check(matrix.IsPrivate && !matrix.IsStatic && matrix.FieldType.FullName=="Microsoft.Xna.Framework.Matrix","bad projection field");
        var prefix=pre.Body.Instructions;
        Check(prefix[0].OpCode==OpCodes.Ldarg_0 && prefix[1].Operand==pre.Parameters[2] &&
            prefix[2].OpCode==OpCodes.Ldobj && prefix[3].OpCode==OpCodes.Stfld && prefix[3].Operand==matrix,
            "matrix not captured from channel");
        draw.Body.SimplifyMacros();
        var body=draw.Body.Instructions;
        var hook=body.Single(IsHook);
        var after=hook.Next.Next.Next;
        Check(after.OpCode==OpCodes.Brfalse,"missing empty-batch guard");
        var step=(Instruction)after.Operand;
        Check(step.OpCode==OpCodes.Ldloc && step.Operand==draw.Body.Variables[0] &&
            step.Next.OpCode==OpCodes.Ldc_I4 && (int)step.Next.Operand==40,"bad advance");
        var copies=body.Where(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="Copy").ToArray();
        Check(copies.Length==4 && body.IndexOf(copies[3])<body.IndexOf(hook),"batch filtering before copy");
        var use=body.First(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name.StartsWith("set_") &&
            body.IndexOf(i)>body.IndexOf(hook));
        Check(body.IndexOf(after)<body.IndexOf(use) && body.IndexOf(use)<body.IndexOf(step),"hook placed too late");
        Check(!t.Methods.Where(m=>m!=draw && m.HasBody).Any(m=>m.Body.Instructions.Any(IsHook)),"unexpected nested hook");
        draw.Body.OptimizeMacros();
    }
    // A second in-memory assembly keeps the real outer loop, four Array.Copy
    // calls, hook and empty-batch branch. Replace only graphics calls with counters.
    static void MockGraphics(AssemblyDefinition asm,string name) {
        var t=asm.MainModule.GetType(Hud+name+"/RenderData");
        var pre=t.Methods.Single(m=>m.Name=="PreRenderUpdate");
        var first=pre.Body.Instructions;
        while(first.Count>4)first.RemoveAt(first.Count-1);
        pre.Body.GetILProcessor().Emit(OpCodes.Ret);
        var draw=t.Methods.Single(m=>m.Name=="Draw");
        draw.Body.SimplifyMacros();
        var body=draw.Body.Instructions;
        var proc=draw.Body.GetILProcessor();
        var start=body.First(x=>x.OpCode==OpCodes.Stloc && x.Operand==draw.Body.Variables[0]).Previous;
        var branch=body.Single(IsHook).Next.Next.Next;
        var advance=(Instruction)branch.Operand;
        var back=body.Last(i=>i.OpCode==OpCodes.Blt);
        while(body[0]!=start)body.RemoveAt(0);
        while(branch.Next!=advance)proc.Remove(branch.Next);
        while(back.Next!=null)proc.Remove(back.Next);
        proc.Emit(OpCodes.Ret);
        foreach (string fieldName in new[]{"Observed","Submissions"}) {
            var field=new FieldDefinition(fieldName,Mono.Cecil.FieldAttributes.Public,asm.MainModule.TypeSystem.Int32);
            t.Fields.Add(field);
            proc.InsertBefore(advance,proc.Create(OpCodes.Ldarg_0));
            proc.InsertBefore(advance,proc.Create(OpCodes.Dup));
            proc.InsertBefore(advance,proc.Create(OpCodes.Ldfld,field));
            proc.InsertBefore(advance,fieldName=="Observed" ? proc.Create(OpCodes.Ldloc,draw.Body.Variables[1]) : proc.Create(OpCodes.Ldc_I4_1));
            proc.InsertBefore(advance,proc.Create(OpCodes.Add));
            proc.InsertBefore(advance,proc.Create(OpCodes.Stfld,field));
        }
        draw.Body.OptimizeMacros();
    }
    static int Main(string[] args) {
        try {
            var patch=Assembly.LoadFrom("PatchProbe.dll").GetType("PatchMagicka",true);
            using (var staged=AssemblyDefinition.ReadAssembly(args[0]))
            using (var mod=AssemblyDefinition.ReadAssembly("MagickaFirstPerson.dll"))
            using (var pipe=new BinaryWriter(Console.OpenStandardOutput())) {
                patch.GetMethod("InstallWorldIndicators",Flags).Invoke(null,new object[]{staged,mod});
                foreach(string n in Names) {
                    patch.GetMethod("VerifyAim",Flags).Invoke(null,new object[]{staged,Hud+n+"/RenderData","Draw",1,"VisibleWorldIndicators",1});
                    InspectHud(staged,n);
                }
                Check(staged.MainModule.GetTypes().SelectMany(t=>t.Methods).Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions).Count(IsHook)==2,"wrong total hook count");
                Send(staged,pipe);
                foreach(string n in Names)MockGraphics(staged,n);
                staged.Name.Name="IndicatorsMock";
                Send(staged,pipe);
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

