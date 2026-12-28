using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
internal static class ILProbe {
    // INSERT_PATCH
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    const string AvatarType="Magicka.GameLogic.Entities.Avatar";
    const string CharacterType="Magicka.GameLogic.Entities.Character";
    const string Hook="MagickaFirstPerson.RuntimeHooks";
    static string[] Calls(MethodDefinition m){
        return m.Body.Instructions.Where(i=>i.Operand is MethodReference).Select(i=>i.Operand.ToString()).ToArray();
    }
    static string[] Op(MethodDefinition m){return m.Body.Instructions.Select(i=>i.ToString()).ToArray();}
    static int Main(string[] args){try{Run(args);return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
    static void Run(string[] args) {
        using(var game=AssemblyDefinition.ReadAssembly(args[0]))
        using(var hooks=AssemblyDefinition.ReadAssembly(args[1])){
            var site=GetMethod(game,AvatarType,"InternalDamage",5);
            var prior=Calls(site);
            var main=game.MainModule;
            var statuses=GetMethod(game,"Magicka.GameLogic.Spells.StatusEffect","Update",3);
            Check(statuses.Body.Instructions.Count(i=>AimCall(i,"Magicka.GameLogic.Entities.IStatusEffected","Damage"))==1,"status path");
            var simple=GetMethod(game,CharacterType,"Damage",2);
            Check(simple.Parameters[0].ParameterType.MetadataType==MetadataType.Single &&
               !simple.Body.Instructions.Any(i=>AimCall(i,CharacterType,"InternalDamage")),"DOT path");
            var apply=main.GetType(CharacterType).Methods.Single(m=>m.Name=="InternalDamage" && m.Parameters[0].ParameterType.Name=="Damage");
            Check(apply.Body.Instructions.Any(i=>AimField(i,OpCodes.Stfld,"mHitPoints") && i.Previous.OpCode==OpCodes.Sub),"HP decrement");
            var source=GetMethod(game,"Magicka.GameLogic.Entities.Items.DamageEvent","Execute",2);
            Check(source.Body.Instructions.Any(i=>AimCall(i,"Magicka.GameLogic.Entities.Items.Item","get_Owner")) &&
                source.Body.Instructions.Any(i=>AimCall(i,"Magicka.GameLogic.Entities.Entity","get_Position")) &&
                source.Body.Instructions.Any(i=>AimCall(i,"Magicka.Helper","Damage")),"source");
            var methods=new[]{apply,statuses,simple,source};
            var snapshots=methods.Select(m=>Op(m)).ToArray();
            InstallDamageCue(game,hooks);
            VerifyAim(game,AvatarType,"InternalDamage",5,"DamageTaken",1);
            for (int i=0;i<methods.Length;i++) Check(Op(methods[i]).SequenceEqual(snapshots[i]),methods[i].FullName+" changed");
            var current=Calls(site);
            int next=0;
            foreach(string call in current) if(next<prior.Length && call==prior[next])++next;
            Check(next==prior.Length && current.Length==prior.Length+3,"native calls");
            Console.WriteLine("PASS all "+next+" native Avatar.InternalDamage calls in order, original DOT and melee source paths unchanged");
            using(var output=new MemoryStream()){
                game.Write(output);output.Position=0;
                using(var checkedGame=AssemblyDefinition.ReadAssembly(output)){
                    VerifyAim(checkedGame,AvatarType,"InternalDamage",5,"DamageTaken",1);
                    var method=GetMethod(checkedGame,AvatarType,"InternalDamage",5);
                    method.Body.SimplifyMacros();
                    var body=method.Body.Instructions;
                    var damage=body.Single(i=>AimCall(i,CharacterType,"InternalDamage"));
                    var hook=body.Single(i=>AimCall(i,Hook,"DamageTaken"));
                    Check(body[0].Operand==method.Body.ThisParameter && AimField(body[1],OpCodes.Ldfld,"mHitPoints") &&
                        body[2].OpCode==OpCodes.Stloc && body.IndexOf(damage)>3,"HP snapshot");
                    var start=damage.Next.Next;
                    Check(damage.Next.OpCode==OpCodes.Stloc && start.Operand==method.Body.ThisParameter &&
                        start.Next.Operand==method.Parameters[1] && start.Next.Next.Operand==method.Parameters[3] &&
                        start.Next.Next.Next.Operand==body[2].Operand &&
                        start.Next.Next.Next.Next.Operand==damage.Next.Operand &&
                        AimCall(start.Next.Next.Next.Next.Next,"Magicka.Network.NetworkManager","get_Instance") &&
                        AimCall(hook.Previous,"Magicka.Network.NetworkManager","get_State") &&
                        body.IndexOf(hook)==body.IndexOf(start)+7,"receiver, attacker, attack origin, before, result and mode");
                    Check(method.Body.MaxStackSize>=6 && ((MethodReference)hook.Operand).ReturnType.MetadataType==MetadataType.Void,"stack");
                    Check(((MethodReference)hook.Operand).Parameters.Count==6,"argument count");
                }
            }
            Console.WriteLine("PASS stock assembly in-memory roundtrip and exact hook stack, no new reference to a target field");
        }
    }
}
