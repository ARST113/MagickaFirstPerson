// Offline inspection of .NET metadata. Never loads or runs the game assembly.
using System;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

static class Audit
{
    static int checks;
    static ModuleDefinition mod;
    static TypeDefinition TypeNamed(string name) { return mod.GetType(name); }
    static MethodDefinition M(TypeDefinition type,string name) { return type.Methods.Single(x=>x.Name==name); }
    static void Check(bool ok,string label) { ++checks; if(!ok) throw new Exception(label); }
    static Instruction[] Ref(MethodDefinition m,string name) {
        return m.Body.Instructions.Where(i=>i.Operand is MemberReference && ((MemberReference)i.Operand).Name==name).ToArray();
    }
    static Instruction At(MethodDefinition m,int offset) { return m.Body.Instructions.Single(i=>i.Offset==offset); }
    static void Member(MethodDefinition m,int offset,string name) {
        var i=At(m,offset);
        Check(i.Operand is MemberReference && ((MemberReference)i.Operand).Name==name,m.Name+" "+offset.ToString("X")+" "+name);
    }
    static void Const(MethodDefinition m,int offset,double value) {
        Check(Math.Abs(Convert.ToDouble(At(m,offset).Operand)-value)<.00001,m.Name+" "+offset.ToString("X")+" "+value);
    }
    static float BaseDamage(string suffix) {
        var t=TypeNamed("Magicka.Defines");
        return (float)Ref(M(t,".cctor"),"SPELL_DAMAGE_BARRIER_"+suffix).Single().Previous.Operand;
    }
    public static void Main(string[] args)
    {
        using(mod=ModuleDefinition.ReadModule(args[0]))
        {
            var item=TypeNamed("Magicka.GameLogic.Entities.Items.Item");
            var avatar=TypeNamed("Magicka.GameLogic.Entities.Avatar");
            var caster=TypeNamed("Magicka.GameLogic.Entities.Character");
            var spell=TypeNamed("Magicka.GameLogic.Spells.Spell");
            var shield=TypeNamed("Magicka.GameLogic.Spells.SpellEffects.ShieldSpell");
            var barrier=TypeNamed("Magicka.GameLogic.Entities.Barrier");
            var elements=TypeNamed("Magicka.Elements").Fields.Where(f=>f.HasConstant)
                 .ToDictionary(f=>f.Name,f=>Convert.ToInt32(f.Constant));
            Check(elements["Ice"]==256 && elements["Arcane"]==32 && elements["Lightning"]==16 &&
                  elements["Shield"]==128 && elements["PhysicalElements"]==257 && elements["Beams"]==96,"masks");
            Check(M(caster,"get_Equipment").ReturnType.FullName=="Magicka.GameLogic.Entities.Items.Attachment[]","equipment");
            Check(M(item,"get_SpellList").IsPublic && Ref(M(item,"get_SpellList"),"mSpellQueue").Length==1,"list");
            Check(M(item,"get_SpellCharged").IsPublic && Ref(M(item,"get_SpellCharged"),"get_Count").Length==1,"charged");
            Check(M(item,"PeekSpell").IsPublic && Ref(M(item,"PeekSpell"),"Combine").Length==1 &&
                  Ref(M(item,"PeekSpell"),"Clear").Length==0,"read-only peek");
            Check(Ref(M(item,"RetrieveSpell"),"Clear").Length==1 && Ref(M(item,"RetrieveSpell"),"Stop").Length==1,"consumes + stops");
            Check(Ref(M(item,"PrepareToExecute"),"mSourceAbility").Length==1 &&
                  Ref(M(item,"PrepareToExecute"),"mSpellQueue").Length==0 && !spell.Methods.Any(m=>m.Name=="Prepare"),"prepare");
            var time=item.Methods.Where(m=>m.HasBody && Ref(m,"mSpellTime").Length>0).ToArray();
            Check(time.Length==1 && time[0].Name=="Update" && Ref(time[0],"Sin").Length>0,"visual time");
            Check(Ref(M(item,"Update"),"mSpellQueue").All(i=>i.Next.OpCode==OpCodes.Ldloc_S ||
                  i.Next.OpCode==OpCodes.Ldloc || (i.Next.Operand is MethodReference && ((MethodReference)i.Next.Operand).Name=="get_Count")),"item update reads");
            Check(Ref(M(item,"Swap"),"mSpellQueue").Count(i=>((MethodReference)i.Next.Operand).Name=="Clear")==2,"both swapped queues clear");
            Check(Ref(M(item,"Deinitialize"),"mSpellQueue").Any(i=>((MethodReference)i.Next.Operand).Name=="Clear"),"destroy clears");
            Check(Ref(M(item,"Copy"),"mSpellQueue").Length>=3,"copy");
            Check(Ref(M(item,"TryAddToQueue"),"Normalize").Length==1 && Ref(M(item,"TryAddToQueue"),"FindOppositesAndCombinables").Length==1,"queue normalization");
            var cast=M(avatar,"CastSpell");
            Check(Ref(cast,"TryAddToQueue").Single().Previous.OpCode==OpCodes.Ldc_I4_0,"no lightning priority");
            Check(Ref(cast,"RetrieveSpell").Single().Offset<Ref(cast,"TryAddToQueue").Single().Offset,"retrieve before recharge branch");
            Check(Ref(cast,"get_SpellCharged").Length==1 && Ref(cast,"get_Count").Any(i=>i.Offset<Ref(cast,"RetrieveSpell").Single().Offset),"charged and no queued elements");
            var attack=avatar.Methods.Single(m=>m.Name=="Attack" && m.Parameters.Count==0);
            foreach(string k in new[]{"get_IsFocused","get_SpellCharged","get_IsCoolingdown","get_IsInputLimited","IsCastTypeEnabled","get_IsGripped"})
                Check(Ref(attack,k).Length>=1,"attack check "+k);
            var keyboard=M(TypeNamed("Magicka.GameLogic.Controls.KeyboardMouseController"),"Update");
            Member(keyboard,0x1128,"Attack"); Member(keyboard,0x1134,"IsDown");
            Member(keyboard,0x1156,"get_SpellCharged"); Member(keyboard,0x1165,"Attack");
            Member(keyboard,0x117e,"AttackRelease");
            var lightningSpell=TypeNamed("Magicka.GameLogic.Spells.LightningBolt").Methods.Single(m => m.Name=="Cast" && m.Parameters[2].ParameterType.Name=="Entity");
            Member(lightningSpell,0x3e,"get_IsBlocking"); Member(lightningSpell,0x63,"TryAddToQueue");
            Check(At(lightningSpell,0x62).OpCode==OpCodes.Ldc_I4_1,"blocking passes priority");
            var warlord=M(TypeNamed("Magicka.GameLogic.Entities.Bosses.WarlordCharacter/AbsorbShield"),"Execute");
            Check(((TypeReference)At(warlord,0x2b).Operand).Name=="WarlordCharacter","not local player");
            Member(warlord,0x2b2,"get_SpellList"); Member(warlord,0x2b7,"Clear");
            Console.WriteLine("PASS input press, hold and release, blocked LightningBolt, NPC-only AbsorbShield");
            Console.WriteLine("PASS public weapon queue, 2-click path, consumption, swap, destruction and visual clock");
            var tracked=new[]{"get_SpellList","get_SpellCharged","PeekSpell","RetrieveSpell","TryAddToQueue"};
            foreach(var m in mod.GetTypes().SelectMany(t=>t.Methods).Where(x=>x.HasBody))
                foreach(var i in m.Body.Instructions) {
                    var r=i.Operand as MethodReference;
                    if(r!=null && r.DeclaringType.FullName==item.FullName && tracked.Contains(r.Name))
                        Console.WriteLine("Item.{0} <- {1}.{2} IL_{3:x4}", r.Name,m.DeclaringType.Name,m.Name,i.Offset);
                }
            var end=M(shield,"AnimationEnd");
            Member(end,0x39,"mCastType");
            Const(end,0x4f,-129);
            Const(end,0x1ef,257);
            Check(((Instruction)At(end,0x1f5).Operand).Offset==0x4d7,"physical bypasses mines");
            Member(end,0x4bf,"Initialize");
            Check(((MethodReference)At(end,0x4bf).Operand).DeclaringType.Name=="SpellMine","skipped mine branch");
            Member(end,0x53b,"TotalMagnitude"); Const(end,0x540,.5); Const(end,0x554,2.5);
            Member(end,0x587,"CalculateDamage"); Const(end,0x59b,-4); Const(end,0x5ba,2);
            Member(end,0x5df,"SegmentIntersect");
            Check(((MethodReference)At(end,0x7a3).Operand).DeclaringType.Name=="Barrier","spawn barrier");
            Check(Ref(M(shield,"DeInitialize"),"AnimationEnd").Length==1,"fallback pulse");
            var init=M(barrier,"Initialize");
            Const(init,0xf1,.075); Member(init,0xf6,"mNextBarrierTTL");
            Member(init,0x294,"sRunesArcane"); Member(init,0x426,"IceMagnitude");
            Const(init,0x42b,1); Member(init,0x431,"mEffectTTL"); Const(init,0x44f,96);
            Check(((Instruction)At(init,0x452).Operand).Offset==0x4d2,"beam avoids Tesla TTL override");
            Member(init,0x519,"mEffectTTL"); Member(init,0x51e,"mIceBarrierTTL");
            var update=M(barrier,"Update");
            Member(update,0x70,"mIceBarrierTTL"); Const(update,0x87,257); Const(update,0x8d,256);
            Member(update,0x9a,"mHitPoints"); Member(update,0x1d0,"RunDeathAnimation");
            var death=M(barrier,"RunDeathAnimation");
            Const(death,0x1b,96); Member(death,0x21,"Detonate");
            var boom=M(barrier,"Detonate");
            Const(boom,0x4a,5); Member(boom,0x51,"mDamage"); Member(boom,0x56,"FullBlast"); Member(boom,0x61,"EXPLOSION_EFFECT");
            Check((string)At(M(barrier,".cctor"),0).Operand=="mine_explosion","explosion asset id");
            float arcane=BaseDamage("ARCANE"),lightning=BaseDamage("LIGHTNING");
            Check(arcane==225 && lightning==130 && arcane+lightning==355,"nominal damage");
            Console.WriteLine("PASS physical branch, Arcane runes, ice × 1 s, 5 m explosion, 225+130=355 nominal");
        }
        Console.WriteLine("PASS {0} checks on original metadata",checks);
    }
}
