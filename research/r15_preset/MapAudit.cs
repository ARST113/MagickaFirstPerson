// Static inspection only. Does not load the game or run the patcher.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
class MapAudit
{
    static int checks;
    static void Check(bool yes,string message){++checks;if(!yes)throw new InvalidOperationException(message);}
    static bool Calls(Instruction i,string name)
    {
        var m=i.Operand as MethodReference;
        return m!=null && (i.OpCode==OpCodes.Call || i.OpCode==OpCodes.Callvirt) && m.Name==name;
    }
    static void Main(string[] args)
    {
        using(var mod=ModuleDefinition.ReadModule(args[0]))
        {
            var c=mod.GetType("Magicka.GameLogic.Controls.KeyboardMouseController").Methods.Single(m=>m.Name=="Update");
            c.Body.SimplifyMacros();
            var ins=c.Body.Instructions;
            string[] names={"Water","Life","Shield","Cold","Lightning","Arcane","Earth","Fire"};
            int[] seen=new int[8];
            foreach(var press in ins.Where(i=>Calls(i,"IsPressed") && i.Previous.Previous.OpCode==OpCodes.Ldc_I4))
            {
                if(((MethodReference)press.Operand).Parameters[0].ParameterType.Name!="KeyboardBindings")continue;
                int action=(int)press.Previous.Previous.Operand;
                if(action<0 || action>=8) continue;
                int index=ins.IndexOf(press);
                Check(ins[index+1].OpCode==OpCodes.Brfalse,"branch");
                Check(ins[index+4].OpCode==OpCodes.Ldc_I4 && (int)ins[index+4].Operand==MagickaFirstPerson.SpellPreset.Element(action),"element mapping");
                Check(Calls(ins[index+5],"CanCast") && ins[index+6].OpCode==OpCodes.Brfalse,"native gate");
                Check(Calls(ins[index+9],"Conjure"+names[action]),"conjure order");
                Check(Calls(ins[index+13],"Cooldown"),"cooldown");
                seen[action]++;
            }
            Check(seen.All(i=>i==1),"all keys");
            var el=mod.GetType("Magicka.CoreFramework.CoreGame.MagickaElement");
            Check((float)el.Methods.Single(m=>m.Name=="Cooldown").Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldc_R4).Operand==.125f,"duration");
            var can=el.Methods.Single(m=>m.Name=="get_CanCast");
            Check(can.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldfld).Select(i=>((FieldReference)i.Operand).Name)
                  .SequenceEqual(new[]{"mEnabled","mCooldownActive"}),"enabled and cooldown");
            var combo=mod.GetType("Magicka.GameLogic.Entities.Avatar").Methods.Single(m=>m.Name=="HandleCombo");
            var add=combo.Body.Instructions.Single(i=>Calls(i,"TryAddToQueue"));
            foreach(string gate in new[]{"get_IsInAEvent","get_Polymorphed","HasStatus","HasPassiveAbility","Damage","HandleCombo"})
                Check(combo.Body.Instructions.Any(i=>Calls(i,gate)&&i.Offset<add.Offset),"combo "+gate);
            Check(mod.GetType("Magicka.GameLogic.Spells.SpellManager").Methods.Single(m=>m.Name=="HandleCombo")
                  .Body.Instructions.Any(i=>Calls(i,"IsElementEnabled")),"tutorial gate");
        }
        Console.WriteLine("PASS {0} metadata checks. Eight native CanCast, Conjure and Cooldown paths, 0.125 s per element, tutorial and status gates",checks);
    }
}
