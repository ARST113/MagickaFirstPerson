// Load Cecil metadata only. Never invoke the game assembly or patcher entry point.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
internal static partial class PatchMagicka
{
    const string Actor="Magicka.GameLogic.Entities.Avatar";
    const string ModType="MagickaFirstPerson.RuntimeHooks";
    static void Check(bool yes,string why){if(!yes)throw new Exception(why);}
    static string[] Ops(MethodDefinition method) {
        return method.Body.Instructions.Select(i=>i.OpCode.Name+" "+(
            i.Operand is Instruction ? ((Instruction)i.Operand).OpCode.Name : i.Operand+"")).ToArray();
    }
    public static void CheckDoor(string[] args) {
        using(var original=AssemblyDefinition.ReadAssembly(args[0]))
        using(var mod=AssemblyDefinition.ReadAssembly(args[1])){
            var reach=GetMethod(original,Actor,"FindInteractable",1);
            var input=GetMethod(original,"Magicka.GameLogic.Controls.KeyboardMouseController","Update",2);
            var use=GetMethod(original,Actor,"Interact",0);
            var action=GetMethod(original,Actor,"Action",0);
            var ray=TriggerPicker(input);
            var use0=Ops(use);var action0=Ops(action);var ray0=Ops(ray);var input0=Ops(input);
            reach.Body.SimplifyMacros();
            var reach0=Ops(reach);
            InstallDoorReach(original,mod);
            VerifyAim(original,Actor,"FindInteractable",1,"DoorReachPoint",1);
            reach.Body.SimplifyMacros();
            var ins=reach.Body.Instructions;
            var hook=ins.Single(i=>AimCall(i,ModType,"DoorReachPoint"));
            int h=ins.IndexOf(hook);
            var sig=(MethodReference)hook.Operand;
            Check(sig.ReturnType.FullName==AimVec && sig.Parameters.Select(p=>p.ParameterType.FullName)
                .SequenceEqual(new[]{AimVec,Actor,"System.Boolean","Magicka.Levels.Triggers.Interactable"}),"signature");
            Check(AimCall(ins[h-4],"Microsoft.Xna.Framework.Matrix","get_Translation") &&
                ins[h-3].OpCode==OpCodes.Ldarg && ins[h-3].Operand==reach.Body.ThisParameter &&
                ins[h-2].OpCode==OpCodes.Ldarg && ins[h-2].Operand==reach.Parameters[0] &&
                ins[h-1].OpCode==OpCodes.Ldloc && ins[h+1].OpCode==OpCodes.Stloc,"stack shape");
            var locator=ins.Single(i=>AimCall(i,"Magicka.Levels.Triggers.Interactable","get_Locator"));
            Check(ins[h-1].Operand==locator.Previous.Operand,"target instance");
            Check(ins[h+2].OpCode==OpCodes.Ldloca&&ins[h+2].Operand==ins[h+1].Operand&&
                 AimField(ins[h+4],OpCodes.Stfld,"Y"),"stock XZ projection");
            Check(Ops(reach).Where((v,i)=>i<h-3||i>h).SequenceEqual(reach0),"other IL changed");
            Check(Ops(input).SequenceEqual(input0)&&Ops(ray).SequenceEqual(ray0)&&
                Ops(use).SequenceEqual(use0)&&Ops(action).SequenceEqual(action0),"unrelated IL");
            Check(ins.Any(i=>AimCall(i,"Magicka.Levels.Triggers.Interactable","get_Enabled")) &&
                ins.Count(i=>AimField(i,OpCodes.Ldfld,"Radius"))==2 &&
                ins.Any(i=>AimCall(i,"JigLibX.Geometry.Capsule","get_Radius")),"original conditions");
            bool blocked=false;
            try {InstallDoorReach(original,mod);} catch(InvalidOperationException){blocked=true;}
            Check(blocked,"double insertion");
            Console.WriteLine("PASS input and ray untouched. +4 IL after Translation, stock Enabled, radius, facing, priority, Action and Interact preserved");
            reach.Body.OptimizeMacros();
            InstallInputHooks(input,input.Module.ImportReference(GetHook(mod,"BeforeInput",1)),
                input.Module.ImportReference(GetHook(mod,"AfterInput",2)));
            InstallNativeMouseRouting(input,mod);
            Check(ray.Body.Instructions.Count(i=>AimCall(i,ModType,"TriggerDistance"))==1,"ray route");
            Check(input.Body.Instructions.Count(i=>AimCall(i,ModType,"RouteUse"))==1,"use route");
            Check(input.Body.Instructions.Count(i=>AimCall(i,Actor,"FindInteractable"))==1,"reach call");
            Check(use.Body.Instructions.Count(i=>AimCall(i,Actor,"FindInteractable"))==1,"interact call");
            Check(action.Body.Instructions.Count(i=>AimCall(i,Actor,"FindInteractable"))==1,"fallback call");
            using(var output=new MemoryStream()){
                original.Write(output);
                output.Position=0;
                using(var reread=AssemblyDefinition.ReadAssembly(output)){
                    VerifyAim(reread,Actor,"FindInteractable",1,"DoorReachPoint",1);
                    Check(GetMethod(reread,Actor,"FindInteractable",1).Body.MaxStackSize>=4,"output stack");
                }
            }
            Console.WriteLine("PASS all three keyboard paths use the same local sample. Compatible with NativeMouseRouting. Metadata round trip in memory only");
        }
    }
}
internal class DoorProbe { public static void Main(string[] args){PatchMagicka.CheckDoor(args);} }
