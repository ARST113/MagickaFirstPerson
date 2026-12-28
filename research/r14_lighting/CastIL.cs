using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
internal static class ILProbe {
    // INSERT_PATCH
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    const string Pulse="Magicka.Graphics.Flash";
    const string Hook="MagickaFirstPerson.RuntimeHooks";
    static string[] Calls(MethodDefinition m){
        return m.Body.Instructions.Where(i=>i.Operand is MethodReference).Select(i=>i.Operand.ToString()).ToArray();
    }
    static string[] Op(MethodDefinition m){return m.Body.Instructions.Select(i=>i.ToString()).ToArray();}
    static void ProbeStock(AssemblyDefinition stock){
        var f=stock.MainModule.GetType(Pulse);
        var members=f.Methods.Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions);
        var start=GetMethod(stock,Pulse,"Execute",2);
        var dead=GetMethod(stock,Pulse,"get_IsDead",0);
        var update=GetMethod(stock,Pulse,"Update",2);
        var ttl=f.Fields.Single(a=>a.Name=="mTTL");
        Check(!ttl.IsStatic && ttl.IsPrivate && ttl.FieldType.MetadataType==MetadataType.Single,"mTTL field");
        Check(members.Count(i=>i.Operand==ttl)==2,"mTTL other use");
        var reset=start.Body.Instructions.Single(i=>AimField(i,OpCodes.Stfld,"mTTL"));
        Check(reset.Previous.OpCode==OpCodes.Ldloc_0 && AimField(reset.Previous.Previous,OpCodes.Stfld,"mIntensity") &&
          reset.Previous.Previous.Previous.OpCode==OpCodes.Stloc_0 &&
          reset.Previous.Previous.Previous.Previous.OpCode==OpCodes.Dup &&
          AimCall(reset.Previous.Previous.Previous.Previous.Previous,"System.Math","Max"),"reset divisor to intensity");
        Check(dead.IsPublic && dead.Body.Instructions.Any(i=>AimField(i,OpCodes.Ldfld,"mIntensity")) &&
           dead.Body.Instructions.Count(i=>i.OpCode==OpCodes.Ldfld)==1,"lifetime");
        var div=update.Body.Instructions.Single(i=>AimField(i,OpCodes.Ldfld,"mTTL"));
        Check(AimField(div.Previous.Previous,OpCodes.Ldfld,"mIntensity") && div.Next.OpCode==OpCodes.Div &&
            div.Next.Next.OpCode==OpCodes.Ldc_R4 && (float)div.Next.Next.Operand==.75f &&
            div.Next.Next.Next.OpCode==OpCodes.Mul && div.Next.Next.Next.Next.OpCode==OpCodes.Stelem_R4,"additive divisor");
        Check(update.Body.Instructions.Single(i=>AimField(i,OpCodes.Stfld,"mIntensity")).Previous.OpCode==OpCodes.Sub,
              "native update delta");
        Console.WriteLine("PASS 1.10.4.2 Flash.mTTL written once in Execute, read once by additive normalization, timer = mIntensity");
    }
    static int Main(string[] args){try{Run(args);return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
    static void Run(string[] args){
        using(var game=AssemblyDefinition.ReadAssembly(args[0]))
        using(var hooks=AssemblyDefinition.ReadAssembly(args[1])){
            ProbeStock(game);
            var lightning=GetMethod(game,ThunderType,"Execute",3);
            var original=Calls(lightning);
            var methods=game.MainModule.GetTypes().SelectMany(t=>t.Methods).Where(m=>m.HasBody &&
                m!=lightning && (m.DeclaringType.FullName==Pulse || m.Body.Instructions.Any(i=>AimCall(i,Pulse,"Execute")))).ToArray();
            var snapshots=methods.Select(m=>Op(m)).ToArray();
            int others=methods.Count(m=>m.DeclaringType.FullName!=Pulse);
            Check(others>=4 && methods.Any(m=>m.DeclaringType.Name=="Thunderstorm") &&
                methods.Any(m=>m.DeclaringType.FullName=="Magicka.Levels.Triggers.Actions.Flash"),"other flash users");
            var animation=GetMethod(game,CastEffectType,"InternalExecute",2);
            var prior=Calls(animation);
            InstallThunderCast(game,hooks);
            VerifyAim(game,CastEffectType,"InternalExecute",2,"ThunderCastVisual",1);
            var after=Calls(animation);
            int k=0;
            foreach(string call in after)if(k<prior.Length && call==prior[k])++k;
            Check(k==prior.Length && after.Length==prior.Length+3,"animation calls");
            Console.WriteLine("PASS all {0} stock PlayEffect calls in order",k);
            InstallThunderPulse(game,hooks);
            VerifyAim(game,ThunderType,"Execute",3,"ThunderPulse",1);
            for (int i=0;i<methods.Length;i++) Check(Op(methods[i]).SequenceEqual(snapshots[i]),methods[i].FullName+" changed");
            var current=Calls(lightning);
            int next=0;
            foreach(string call in current) if(next<original.Length && call==original[next])++next;
            Check(next==original.Length && current.Length==original.Length+4,"stock calls");
            Console.WriteLine("PASS preserved all {0} original calls in order. All {1} other Flash.Execute callers and all Flash methods untouched",next,others);
            using(var output=new MemoryStream()){
                game.Write(output);output.Position=0;
                using(var checkedGame=AssemblyDefinition.ReadAssembly(output)){
                    VerifyAim(checkedGame,CastEffectType,"InternalExecute",2,"ThunderCastVisual",1);
                    var action=GetMethod(checkedGame,CastEffectType,"InternalExecute",2);
                    action.Body.SimplifyMacros();
                    var native=action.Body.Instructions.Single(i=>AimCall(i,"Magicka.Graphics.EffectManager","StartEffect"));
                    var hookCast=action.Body.Instructions.Single(i=>AimCall(i,Hook,"ThunderCastVisual"));
                    Check(native.Next.OpCode==OpCodes.Pop && native.Next.Next.Operand==action.Parameters[0] &&
                        native.Next.Next.Next.Next.Operand==native.Previous.Previous.Previous.Previous.Operand &&
                        native.Next.Next.Next.Next.Next.Operand==native.Previous.Operand &&
                        native.Next.Next.Next.Next.Next.Next.Next.Next==hookCast,"token ordering");
                    Check(checkedGame.MainModule.GetType("Magicka.GameLogic.Entities.Character").Interfaces.Any(x=>x.InterfaceType.Name=="ISpellCaster"),"caster");
                    Console.WriteLine("PASS first PlayEffect StartEffect, owner, hash and reference checked after roundtrip");
                    VerifyAim(checkedGame,ThunderType,"Execute",3,"ThunderPulse",1);
                    var method=GetMethod(checkedGame,ThunderType,"Execute",3);
                    method.Body.SimplifyMacros();
                    var start=method.Body.Instructions.Single(i=>AimCall(i,Pulse,"get_Instance"));
                    var hook=method.Body.Instructions.Single(i=>AimCall(i,Hook,"ThunderPulse"));
                    var t=start.Next; int stack=1;
                    Check(t.OpCode==OpCodes.Dup && t.Next.OpCode==OpCodes.Dup && AimCall(t.Next.Next,Pulse,"get_IsDead"),"receiver, idle");
                    var idle=t.Next.Next.Next;
                    Check(idle.OpCode==OpCodes.Stloc,"save idle");
                    var enter=method.Body.Instructions.Single(i=>AimCall(i,Pulse,"Execute"));
                    Check(enter.Next.OpCode==OpCodes.Ldloc && enter.Next.Operand==idle.Operand &&
                        enter.Next.Next.OpCode==OpCodes.Ldarg && enter.Next.Next.Operand==method.Parameters[2] &&
                        enter.Next.Next.Next.Next.Next==hook,"owner and idle forwarding");
                    var region=method.Body.Instructions.SkipWhile(i=>i!=start.Next).TakeWhile(i=>i!=hook.Next).ToArray();
                    foreach(var i in method.Body.Instructions)Check(!(i.Operand is Instruction) ||
                       !region.Contains((Instruction)i.Operand),"branch into hook");
                    foreach(var i in region){
                        if(i.OpCode==OpCodes.Dup || i.OpCode==OpCodes.Ldc_R4 || i.OpCode==OpCodes.Ldloc || i.OpCode==OpCodes.Ldarg)stack++;
                        else if(i.OpCode==OpCodes.Stloc)stack--;
                        else if(i.OpCode==OpCodes.Call || i.OpCode==OpCodes.Callvirt) {
                            var op=(MethodReference)i.Operand;
                            stack-=op.Parameters.Count+(op.HasThis?1:0);
                            Check(stack>=0,"call stack");
                            if(op.ReturnType.MetadataType!=MetadataType.Void)stack++;
                        }
                        else throw new Exception(i.ToString());
                        Check(stack>=0 && stack<=method.Body.MaxStackSize,"stack bounds");
                    }
                    Check(stack==0,"hook result");
                }
            }
            Console.WriteLine("PASS in-memory assembly roundtrip, stack bounds, no incoming branch or nonlocal injection");
        }
    }
}
