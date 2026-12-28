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
    public static void CheckWeather(string[] args)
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
            var other=callers.Where(m=>m!=script).Concat(start.DeclaringType.Methods.Where(m=>
                m.HasBody && m!=start && m!=tick)).ToDictionary(m=>m,Ops);
            var beforeScript=Ops(script);var beforeExecute=Ops(start);var beforeTick=Ops(tick);
            InstallWeatherFlash(original,mod);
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
            Console.WriteLine("PASS all 11 stock Flash callers accounted for, 10 untouched, 1 script bracketed. No changes to original timer, queueing or draw IL");
            bool blocked=false;
            try {InstallWeatherFlash(original,mod);} catch(InvalidOperationException){blocked=true;}
            Check(blocked,"double insertion");
            using(var output=new MemoryStream())
            {
                original.Write(output);
                output.Position=0;
                using(var reread=AssemblyDefinition.ReadAssembly(output))
                {
                    VerifyAim(reread,ScriptFlash,"Execute",0,"WeatherSource",1);
                    VerifyAim(reread,ScreenFlash,"Execute",2,"WeatherSource",1);
                    VerifyAim(reread,ScreenFlash,"Update",2,"WeatherBrightness",1);
                    VerifyAim(reread,ThunderType,"Execute",3,"ThunderPulse",1);
                    Check(GetMethod(reread,ScriptFlash,"Execute",0).Body.MaxStackSize>=3,"output stack");
                }
            }
            Console.WriteLine("PASS serialized in memory only. Existing ThunderPulse retained and second injection refused");
        }
    }
}
internal class WeatherProbe { public static void Main(string[] args){PatchMagicka.CheckWeather(args);} }
