// Models only the game values read by PresetGateSample. Native queue and
// cooldown behavior are independently checked in PresetTests and MapAudit.
using System;
using Magicka;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.CharacterStates;
using MagickaFirstPerson;
namespace Magicka
{
    [Flags] enum Elements { Lightning=16, Fire=8 }
    [Flags] enum StatusEffects { Wet=1,Greased=2,Frozen=4 }
    namespace Misc { static class Singleton<T> where T:new() {internal static T Instance=new T();} }
    namespace CoreFramework.CoreGame
    {
        class MagickaElement { internal bool Enabled=true; }
        class ElementManager
        {
            internal MagickaElement el=new MagickaElement();
            internal Elements cooldown;
            internal MagickaElement GetElement(Elements e){return el;}
            internal bool CanCast(Elements e){return el.Enabled && (cooldown&e)==0;}
        }
    }
    namespace GameLogic
    {
        namespace Spells { enum CastType { None, Self, Weapon } }
        namespace Entities
        {
            namespace CharacterStates { class IdleState{} class MoveState{} class CastState{} }
            namespace Items { class Item { public enum PassiveAbilities {WetLightning} } }
            class Player
            {
                internal bool Playing=true,IsNetworkGamer;
                internal Avatar Avatar;
                internal System.Collections.Generic.List<int> InputQueue=new System.Collections.Generic.List<int>();
            }
            class Avatar
            {
                internal bool Dead,IsFocused,IsInAEvent,IsGripped,IsEntangled,IsBlocking,Attacking,insulated;
                internal Spells.CastType CastType;
                internal object CurrentSpell;
                internal object CurrentState=new IdleState();
                internal Player Player=new Player();
                internal StatusEffects status;
                internal bool HasStatus(StatusEffects flag){return (status&flag)!=0;}
                internal bool HasPassiveAbility(Items.Item.PassiveAbilities a){return insulated;}
                public Avatar(){Player.Avatar=this;}
            }
        }
    }
}
class CheckGate
{
    static int checks;
    static void Check(bool yes,string label){++checks;if(!yes)throw new Exception(label);}
    static void Main()
    {
        var p=new SpellPreset();
        var a=new Avatar();
        int mask;
        Check(!PresetGateSample.Allowed(a,p,out mask),"inactive");
        Check(p.Start(0x86599),"start");
        Check(PresetGateSample.Allowed(a,p,out mask) && mask==p.Required,"idle");
        a.CurrentState=new MoveState(); Check(PresetGateSample.Allowed(a,p,out mask),"moving");
        a.CurrentState=new CastState(); Check(!PresetGateSample.Allowed(a,p,out mask),"casting");
        a=new Avatar();
        a.status=StatusEffects.Wet;
        Check(!PresetGateSample.Allowed(a,p,out mask),"wet with lightning");
        a.insulated=true;
        Check(PresetGateSample.Allowed(a,p,out mask),"wet lightning passive");
        a.status=StatusEffects.Frozen;
        Check(!PresetGateSample.Allowed(a,p,out mask),"frozen");
        a.status=StatusEffects.Greased;
        Check(PresetGateSample.Allowed(a,p,out mask),"greased without fire");
        p.Cancel(); p.Start(0x526);
        Check(!PresetGateSample.Allowed(a,p,out mask),"auxiliary thawing fire");
        p.Cancel(); p.Start(0xA);
        Check(!PresetGateSample.Allowed(a,p,out mask),"steam includes fire");
        a.status=StatusEffects.Wet; a.insulated=false;
        Check(PresetGateSample.Allowed(a,p,out mask),"wet with steam");
        foreach(string name in new[]{"IsGripped","IsInAEvent","IsBlocking","IsEntangled","IsFocused","Dead","Attacking"})
        {
            var b=new Avatar();
            typeof(Avatar).GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(b,true);
            Check(!PresetGateSample.Allowed(b,p,out mask),name);
        }
        a=new Avatar(); a.Player.Playing=false; Check(!PresetGateSample.Allowed(a,p,out mask),"loading");
        a.Player.Playing=true; a.Player.IsNetworkGamer=true; Check(!PresetGateSample.Allowed(a,p,out mask),"network player");
        a=new Avatar(); a.Player.Avatar=new Avatar(); Check(!PresetGateSample.Allowed(a,p,out mask),"another owner");
        a=new Avatar(); a.Player.InputQueue.Add(1); Check(!PresetGateSample.Allowed(a,p,out mask),"unfinished native input");
        a=new Avatar(); a.CurrentSpell=new object(); Check(!PresetGateSample.Allowed(a,p,out mask),"spell");
        a=new Avatar(); a.CastType=Magicka.GameLogic.Spells.CastType.Weapon; Check(!PresetGateSample.Allowed(a,p,out mask),"weapon");
        a=new Avatar();
        var engine=Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance;
        engine.el.Enabled=false; Check(!PresetGateSample.Allowed(a,p,out mask),"disabled");
        engine.el.Enabled=true; engine.cooldown=Elements.Fire;
        Check(PresetGateSample.Allowed(a,p,out mask)&&mask==1,"fire not ready");
        Check(p.Next(0,.1f,true,false,mask)==0 && p.Confirm(2),"water available");
        Check(p.Next(2,.1f,true,false,mask)==-1 && p.Active && !p.Awaiting,"wait for fire");
        engine.cooldown=0;
        Check(PresetGateSample.Allowed(a,p,out mask) && p.Next(2,.1f,true,false,mask)==7 && p.Confirm(10) && p.Complete,"fire ready");
        Console.WriteLine("PASS {0} adapter checks. Walking, wet, passive immunity, greased, steam, freeze, native cooldown, owner and state changes",checks);
    }
}
