// Offline on metadata only. Never save patched game or load game code.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
internal static class ILProbe {
    // INSERT_PATCH
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    const string Hook="MagickaFirstPerson.RuntimeHooks";
    static string[] Op(MethodDefinition m){return m.Body.Instructions.Select(i=>i.ToString()).ToArray();}
    static void Main(string[] args){
        using(var game=AssemblyDefinition.ReadAssembly(args[0]))
        using(var mod=AssemblyDefinition.ReadAssembly(args[1])){
            var input=GetMethod(game,"Magicka.GameLogic.Controls.KeyboardMouseController","Update",2);
            var pick=TriggerPicker(input);
            var other=input.DeclaringType.Methods.Single(m=>m.Name=="FindInteractable"&&m!=pick);
            var act=GetMethod(game,"Magicka.GameLogic.Entities.Avatar","Action",0);
            var actIL=Op(act);
            var otherIL=Op(other);
            InstallInputHooks(input,input.Module.ImportReference(GetHook(mod,"BeforeInput",1)),
                input.Module.ImportReference(GetHook(mod,"AfterInput",2)));
            InstallNativeMouseRouting(input,mod);
            input.Body.SimplifyMacros();
            pick.Body.SimplifyMacros();
            var d=pick.Body.Instructions.Single(i=>AimCall(i,Hook,"TriggerDistance"));
            Check(AimField(d.Previous,OpCodes.Ldfld,"Radius") && d.Previous.Previous.OpCode==OpCodes.Ldloca &&
                  d.Previous.Previous.Previous.OpCode==OpCodes.Ldarg && d.Previous.Previous.Previous.Operand==pick.Body.ThisParameter &&
                  d.Previous.Previous.Previous.Previous.OpCode==OpCodes.Ldobj,"picker arguments");
            Check(!pick.Body.Instructions.Any(i=>AimCall(i,"JigLibX.Geometry.Distance","PointSegmentDistanceSq")),"original distance still present");
            var branch=input.Body.Instructions.Single(i=>AimCall(i,Hook,"ResolveRearPress"));
            var use=input.Body.Instructions.Single(i=>AimCall(i,Hook,"RouteUse"));
            Check(branch.Previous.OpCode==OpCodes.Ldloc && branch.Previous.Operand==use.Previous.Operand,"same usable bool");
            Check(branch.Next.OpCode==OpCodes.Brfalse && AimCall(branch.Next.Next.Next.Next,"Magicka.GameLogic.Entities.Avatar","ForceReleased"),"weapon branch");
            Check(input.Body.Instructions.Count(i=>AimCall(i,Hook,"RouteButton"))==12,"stock mod routes");
            Check(actIL.SequenceEqual(Op(act)) && otherIL.SequenceEqual(Op(other)),"manual fallback mutated");
            Check(input.Body.Instructions.Count(i=>AimCall(i,"Magicka.GameLogic.Entities.Avatar","Attack"))==2,"attack call count");
            bool guarded=false;
            try{EnsureUnmodified(pick);} catch(InvalidOperationException){guarded=true;}
            Check(guarded,"second patch guard");
            Console.WriteLine("PASS input patch on stock IL in memory, exact trigger/weapon sites, old routes, fallback and reapply guard");
        }
    }
}
