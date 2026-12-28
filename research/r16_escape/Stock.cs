using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class Stock
{
    static int checks;
    static TypeDefinition[] all;
    static void Check(bool ok,string text)
    {
        if(!ok)throw new Exception(text);
        ++checks;
    }
    static void Op(string owner,string method,int offset,string opcode,string symbol)
    {
        var ops=all.Where(t=>t.Name==owner).SelectMany(t=>t.Methods)
            .Where(m=>m.Name==method && m.HasBody).SelectMany(m=>m.Body.Instructions);
        Check(ops.Any(i=>i.Offset==offset && i.OpCode.Name==opcode && (symbol==null ||
            (i.Operand is MemberReference && ((MemberReference)i.Operand).Name==symbol))),
            owner+"."+method+" "+offset.ToString("x4")+" "+opcode+" "+symbol);
    }
    static void Float(string owner,string method,int offset,float value)
    {
        var ops=all.Where(t=>t.Name==owner).SelectMany(t=>t.Methods)
            .Where(m=>m.Name==method && m.HasBody).SelectMany(m=>m.Body.Instructions);
        Check(ops.Any(i=>i.Offset==offset && i.OpCode==OpCodes.Ldc_R4 && (float)i.Operand==value),
            owner+"."+method+" constant");
    }
    static int Main(string[] args)
    {
        var types = AssemblyDefinition.ReadAssembly(args[0]).MainModule.GetTypes().ToArray();
        all=types;
        var states=types.Single(t=>t.FullName=="Magicka.StatusEffects").Fields;
        Check(states.Any(f=>f.Name=="Frozen" && Convert.ToInt32(f.Constant)==4),"Frozen=4");
        Check(!states.Any(f=>f.Name.ToLowerInvariant().Contains("petr")),"Petrification enum");
        Check(!types.Any(t=>t.Name.ToLowerInvariant().Contains("petrif")),"Petrification class");
        var casts=types.Single(t=>t.FullName=="Magicka.GameLogic.Spells.CastType").Fields;
        Check(casts.Where(f=>f.Name=="None" || f.Name=="Blast").Count(f=>Convert.ToInt32(f.Constant)==0)==2,"Blast=None");
        Check(casts.Any(f=>f.Name=="Self" && Convert.ToInt32(f.Constant)==3),"Self=3");
        Op("KeyboardMouseController","Update",0x1360,"call","IsPressed");
        Op("KeyboardMouseController","Update",0x136d,"callvirt","Special");
        Op("KeyboardMouseController","Update",0x1499,"call","IsPressed");
        Op("KeyboardMouseController","Update",0x14a6,"callvirt","Boost");
        Op("KeyboardMouseController","Update",0x1632,"call","IsPressed");
        Op("KeyboardMouseController","Update",0x1640,"callvirt","CanCast");
        Op("KeyboardMouseController","Update",0x164d,"callvirt","ConjureFire");
        Op("Avatar","HandleCombo",0x013e,"callvirt","TryAddToQueue");
        Op("Avatar","HandleCombo",0x017f,"callvirt","Clear");
        Float("Spell","DefaultSpell",0x00d3,1f);
        Op("Spell","DefaultSpell",0x00d8,"stfld","FireMagnitude");
        Op("Avatar","Special",0x002d,"ldc.i4.3",null);
        Op("Avatar","Special",0x002e,"callvirt","IsCastTypeEnabled");
        Op("Avatar","Special",0x004c,"callvirt","set_CastType");
        Op("Avatar","Special",0x0052,"ldc.i4.4",null);
        Op("Avatar","Special",0x0053,"callvirt","HasStatus");
        Op("Avatar","Special",0x0058,"brtrue.s",null);
        Op("Avatar","Special",0x0088,"callvirt","CastSpell");
        Op("SpraySpell","CastSelf",0x003d,"call","CalculateDamage");
        Op("SpraySpell","CastSelf",0x00e3,"call","Damage");
        Op("Spell","CalculateDamage",0x0472,"ldsfld","SPELL_DAMAGE_SELF_FIRE");
        Op("Spell","ScaleAmount",0x0003,"call","Sqrt");
        Float("Defines",".cctor",0x0dbf,60f);
        Op("Defines",".cctor",0x0dc4,"stsfld","SPELL_DAMAGE_SELF_FIRE");
        Op("Character","InternalDamage",0x00c1,"call","Damage");
        Op("SelfShield","Damage",0x00a4,"stfld","AttackProperty");
        Op("Character","InternalDamage",0x02f1,"call","AddStatusEffect");
        Op("Character","AddStatusEffect",0x01b8,"ldc.i4.4",null);
        Op("Character","AddStatusEffect",0x01b9,"call","StatusIndex");
        Op("Character","AddStatusEffect",0x01c4,"call","get_Magnitude");
        Op("Character","AddStatusEffect",0x01cb,"call","get_Magnitude");
        Op("Character","AddStatusEffect",0x01d0,"sub",null);
        Op("Character","AddStatusEffect",0x01d1,"call","set_Magnitude");
        Float("StatusEffect","Update",0x03ac,.25f);
        Op("StatusEffect","Update",0x03b2,"sub",null);
        Op("Avatar","Boost",0x0043,"callvirt","CombineMagick");
        Op("Avatar","Boost",0x00e0,"call","IsInstant");
        Op("Avatar","Boost",0x0122,"callvirt","get_IsEntangled");
        Op("Avatar","Boost",0x0128,"call","get_IsGripped");
        Op("Avatar","Boost",0x016b,"callvirt","BreakFree");
        Op("Character","BreakFree",0x000f,"stfld","mBreakFreeCounter");
        Float("Character","BreakFree",0x0015,.5f);
        Op("Character","BreakFree",0x001b,"callvirt","DamageEntanglement");
        Op("Character","get_ShouldReleaseGrip",0x002d,"ldfld","mBreakFreeTolerance");
        Op("Avatar","Attack",0x0132,"ldfld","mGripType");
        Op("Avatar","Attack",0x0150,"stfld","mBreakFreeCounter");
        Op("Character","Update",0x1368,"stfld","mStunTimer");
        Op("StunState","Update",0x001b,"callvirt","get_IsStunned");
        Op("Nullify","NullifyArea",0x00f8,"callvirt","StopStatusEffects");
        var magick=all.Single(t=>t.FullName=="Magicka.GameLogic.Spells.Magick").Methods.Single(m=>m.Name==".cctor");
        var table=(FieldDefinition)magick.Body.Instructions.Single(i=>i.Offset==8).Operand;
        Check(table.InitialValue[21]==0,"Nullify is not instant");

        var names=new HashSet<string>{"Unstun","BreakFree","StopStatusEffects","DamageEntanglement","mStunTimer","mBreakFreeCounter","Stun","set_IsStunned","set_IsPetrified","set_Frozen","set_IsEntangled"};
        var found = new Dictionary<string,SortedSet<string>>();
        foreach(var t in types) foreach(var m in t.Methods) if(m.HasBody)
        {
            foreach(var op in m.Body.Instructions)
            {
                var sym=op.Operand as MemberReference;
                if(sym==null || !names.Contains(sym.Name)) continue;
                if(sym is FieldReference && op.OpCode != OpCodes.Stfld)continue;
                if(!found.ContainsKey(sym.Name))found[sym.Name]=new SortedSet<string>();
                found[sym.Name].Add(t.Name+"."+m.Name);
            }
        }
        Check(found["Unstun"].SetEquals(new[]{"Amalgameddon.Update"}),"Unstun called elsewhere");
        Check(found["mStunTimer"].SetEquals(new[]{"Character.Initialize","Character.InternalDamage","Character.Stun","Character.Unstun","Character.Update"}),"Stun timer writers");
        Check(found["BreakFree"].Contains("Avatar.Boost") && !found["BreakFree"].Contains("Avatar.Special"),"BreakFree callers");
        foreach(var key in new[]{"BreakFree","mBreakFreeCounter","mStunTimer","Unstun"})
            Console.WriteLine(key+" from "+String.Join(", ",found[key]));
        var mod=AssemblyDefinition.ReadAssembly(args[1]).MainModule.GetTypes();
        var thaw=mod.Single(t=>t.Name=="WheelRecipe").Methods.Single(m=>m.Name=="Thaw");
        foreach(var i in thaw.Body.Instructions)
        {
            if(i.OpCode==OpCodes.Stfld || i.OpCode==OpCodes.Stsfld)throw new Exception("Thaw writes a field");
            if(i.OpCode!=OpCodes.Call && i.OpCode!=OpCodes.Callvirt)continue;
            var target=(MethodReference)i.Operand;
            if(!target.Name.StartsWith("get_") && !new[]{"GetValue","MayPrepare","HasStatus","StatusMagnitude","CanCast"}.Contains(target.Name))
                throw new Exception("Unexpected action "+target.FullName);
        }
        Console.WriteLine("PASS {0} stock IL checks, mod Thaw has only property, status and availability reads",checks);
        return 0;
    }
}
