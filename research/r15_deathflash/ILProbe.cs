// Load Cecil metadata only. Never invoke the game assembly or patcher entry point.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
internal static partial class PatchMagicka
{
    const string ModType="MagickaFirstPerson.RuntimeHooks";
    static void Check(bool yes,string why){if(!yes)throw new Exception(why);}
    static string[] Ops(MethodDefinition method) {
        return method.Body.Instructions.Select(i=>i.OpCode.Name+" "+(
            i.Operand is Instruction ? ((Instruction)i.Operand).OpCode.Name : i.Operand+"")).ToArray();
    }
    public static void CheckRing(string[] args)
    {
        using (var original=AssemblyDefinition.ReadAssembly(args[0]))
        using (var mod=AssemblyDefinition.ReadAssembly(args[1]))
        {
            var script=GetMethod(original,ScriptFlash,"Execute",0);
            var start=GetMethod(original,ScreenFlash,"Execute",2);
            var tick=GetMethod(original,ScreenFlash,"Update",2);
            var callers=original.MainModule.GetTypes().SelectMany(t=>t.Methods).Where(m=>m.HasBody &&
                m.Body.Instructions.Any(i=>AimCall(i,ScreenFlash,"Execute"))).ToArray();
            Check(callers.Length==11,"unexpected number of native callers");
            InstallThunderPulse(original,mod);
            var ring=GetMethod(original,DeathRingType,"OnEnter",1);
            var other=callers.Where(m=>m!=script && m!=ring).Concat(start.DeclaringType.Methods.Where(m=>
                m.HasBody && m!=start && m!=tick)).ToDictionary(m=>m,Ops);
            var beforeScript=Ops(script);var beforeExecute=Ops(start);var beforeTick=Ops(tick);
            var enter=Ops(ring);
            Check(callers.Contains(ring),"no original warning");
            var boss=ring.DeclaringType.DeclaringType;
            var unused=boss.NestedTypes.Single(t=>t.Name=="PreMultiDeathSweepingCircleState");
            Check(boss.Methods.Any(m=>m.Name=="GetState" && m.Body.Instructions.Any(i=>AimField(i,OpCodes.Ldfld,"mPreMultiDeathState"))),"wrong active ring");
            Check(boss.Fields.All(f=>f.FieldType.FullName!=unused.FullName) &&
                !original.MainModule.GetTypes().SelectMany(t=>t.Methods).Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions)
                    .Any(i=>i.OpCode==OpCodes.Newobj && ((MethodReference)i.Operand).DeclaringType.FullName==unused.FullName),"sweeping state in use");
            Check(ring.Body.Instructions.Any(i=>AimField(i,OpCodes.Ldsfld,"TIME_SLOW_DOWN")) &&
                ring.Body.Instructions.Any(i=>AimCall(i,"Magicka.GameLogic.GameStates.PlayState","set_TimeModifier")),"slow motion");
            InstallWeatherFlash(original,mod);
            InstallDeathRingFlash(original,mod);
            var ins=ring.Body.Instructions;
            int get=ins.IndexOf(ins.Single(i=>AimCall(i,ScreenFlash,"get_Instance")));
            int run=ins.IndexOf(ins.Single(i=>AimCall(i,ScreenFlash,"Execute")));
            Check(ins[get+1].OpCode==OpCodes.Dup && AimCall(ins[get+2],ScreenFlash,"get_IsDead") &&
                  ins[get+3].OpCode==OpCodes.Stloc && ins[get+4].OpCode==OpCodes.Ldarg_1 &&
                  AimField(ins[get+5],OpCodes.Ldfld,"mPlayState") && ins[run-1].OpCode==OpCodes.Ldc_R4 &&
                  (float)ins[run-1].Operand==.2f,"unmodified duration / preflight");
            Check(ins[run+1].OpCode==OpCodes.Ldarg_1 && ins[run+2].OpCode==OpCodes.Ldfld &&
                  ins[run+2].Operand==ins[get+5].Operand && ins[run+3].OpCode==OpCodes.Ldloc &&
                  ins[run+3].Operand==ins[get+3].Operand && AimCall(ins[run+4],ModType,"DeathRingSource"),"postflight / receiver");
            var call=(MethodReference)ins[run+4].Operand;
            Check(call.ReturnType.FullName=="System.Void" && call.Parameters.Select(p=>p.ParameterType.FullName)
                .SequenceEqual(new[]{"Magicka.GameLogic.GameStates.PlayState","System.Boolean"}),"stack shape");
            Check(Ops(ring).Where((v,i)=>i<=get || (i>get+3 && i<=run) || i>run+4)
                .SequenceEqual(enter),"changed original boss IL");
            Check(ins.Where(i=>i.Operand is Instruction).All(i=>ins.IndexOf((Instruction)i.Operand)<get && ins.IndexOf(i)<get),"branch through edits");
            Check(other.All(p=>Ops(p.Key).SequenceEqual(p.Value)),"unrelated method or caller changed");
            var a=script.Body.Instructions;
            Check(AimCall(a[0],ScreenFlash,"get_Instance") && a[1].OpCode==OpCodes.Dup &&
                AimCall(a[2],ScreenFlash,"get_IsDead") && a[3].OpCode==OpCodes.Stloc,"before script");
            int j=a.IndexOf(a.Single(i=>AimCall(i,ScreenFlash,"Execute")));
            Check(a[j+1].OpCode==OpCodes.Ldarg_0 && a[j+2].OpCode==OpCodes.Ldloc &&
                a[3].Operand==a[j+2].Operand && AimCall(a[j+3],ModType,"WeatherSource"),"post script");
            Check(Ops(script).Where((v,i)=>i==0|| (i>3 && i<=j)|| i>j+3).SequenceEqual(beforeScript),"script IL changed");
            var b=start.Body.Instructions;
            Check(b[0].OpCode==OpCodes.Ldnull && b[1].OpCode==OpCodes.Ldc_I4_0 && AimCall(b[2],ModType,"WeatherSource") &&
                Ops(start).Skip(3).SequenceEqual(beforeExecute),"reset or original Execute IL");
            var c=tick.Body.Instructions;
            var hook=c.Single(i=>AimCall(i,ModType,"WeatherBrightness"));
            Check(hook.Previous.OpCode==OpCodes.Mul && hook.Next.OpCode==OpCodes.Stelem_R4 &&
                 Ops(tick).Where((v,i)=>i!=c.IndexOf(hook)).SequenceEqual(beforeTick),"timing or queue IL");
            var sample=(MethodReference)hook.Operand;
            var owner=(MethodReference)b[2].Operand;
            Check(sample.Parameters.Single().ParameterType.FullName=="System.Single" &&
                sample.ReturnType.FullName=="System.Single" && owner.ReturnType.FullName=="System.Void" &&
                owner.Parameters.Select(p=>p.ParameterType.FullName).SequenceEqual(new[]{ScriptFlash,"System.Boolean"}),"IL stack signature");
            Console.WriteLine("PASS 11 Flash callers. Only active Death ring gains a tag. 9 unchanged after ThunderPulse, 1 existing script marker. No change to boss IL, timer, queue or draw");
            bool blocked=false;
            try {InstallWeatherFlash(original,mod);} catch(InvalidOperationException){blocked=true;}
            Check(blocked,"double weather insertion");
            blocked=false;
            try {InstallDeathRingFlash(original,mod);} catch(InvalidOperationException){blocked=true;}
            Check(blocked,"double Death ring insertion");
            using(var changed=AssemblyDefinition.ReadAssembly(args[0]))
            {
                var fake=GetMethod(changed,DeathRingType,"OnEnter",1).Body.Instructions.Single(i=>AimCall(i,ScreenFlash,"Execute"));
                fake.Previous.Operand=.21f;
                blocked=false;
                try {InstallDeathRingFlash(changed,mod);} catch(InvalidOperationException){blocked=true;}
                Check(blocked,"wrong duration not rejected");
            }
            using(var output=new MemoryStream())
            {
                original.Write(output);
                output.Position=0;
                using(var reread=AssemblyDefinition.ReadAssembly(output))
                {
                    VerifyAim(reread,ScriptFlash,"Execute",0,"WeatherSource",1);
                    VerifyAim(reread,ScreenFlash,"Execute",2,"WeatherSource",1);
                    VerifyAim(reread,ScreenFlash,"Update",2,"WeatherBrightness",1);
                    VerifyAim(reread,DeathRingType,"OnEnter",1,"DeathRingSource",1);
                    var ringCopy=GetMethod(reread,DeathRingType,"OnEnter",1);
                    Check(Ops(ringCopy).SequenceEqual(Ops(ring)) && ringCopy.Body.MaxStackSize>=3,"serialized ring");
                    VerifyAim(reread,ThunderType,"Execute",3,"ThunderPulse",1);
                    Check(GetMethod(reread,ScriptFlash,"Execute",0).Body.MaxStackSize>=3,"output stack");
                }
            }
            Console.WriteLine("PASS serialized in memory only. Existing ThunderPulse retained and second injection refused");
        }
    }
}
internal class RingProbe { public static void Main(string[] args){PatchMagicka.CheckRing(args);} }
