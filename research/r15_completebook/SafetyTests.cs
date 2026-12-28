// Test-only models of public state read by the R15v FavoriteBlock method.
using System;
using Magicka;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.CharacterStates;
using MagickaFirstPerson;
using Magicka.GameLogic.Spells;
using Magicka.GameLogic.Entities.Items;
namespace Magicka
{
    [Flags] enum Elements { Lightning=16, Fire=8 }
    [Flags] enum StatusEffects { Wet=1,Greased=2,Frozen=4 }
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
class SafetyTests
{
    static int checks;
    static void Check(bool yes,string label){++checks;if(!yes)throw new Exception(label);}
    static class WheelRecipe
    {
        internal static int denied;
        internal static bool MayPrepare(Avatar avatar,Elements needed)
        {
            return ((int)needed & denied)==0;
        }
    }

    // FAVORITE_BLOCK

    static void Main(string[] args)
    {
        int count=0,steps=0;
        foreach(string row in System.IO.File.ReadAllLines(args[0]))
        {
            if(row.StartsWith("target_"))continue;
            string[] cells=row.Split('\t');
            int target=Convert.ToInt32(cells[0],16);
            var p=new SpellPreset();
            var a=new Avatar();
            Check(p.Start(target,0),"start");
            ++count;
            int current=0;
            while(p.Active)
            {
                ++steps;
                var needed=(Elements)p.ElementsRequired;
                Check((((int)needed)&30)==30,"all requested states include water, cold, lightning and fire");
                a.status=0;a.insulated=false;
                Check(FavoriteBlock(a,needed)==null,"normal gate");
                a.status=StatusEffects.Wet;
                Check(FavoriteBlock(a,needed)!=null,"wet lightning");
                a.insulated=true;
                Check(FavoriteBlock(a,needed)==null,"native wet lightning passive");
                a.status=StatusEffects.Greased;
                Check(FavoriteBlock(a,needed)!=null,"greased fire");
                a.status=0; a.insulated=false;
                foreach(int key in new[]{2,4,8,16})
                {
                    WheelRecipe.denied=key;
                    Check(FavoriteBlock(a,needed)!=null,"locked helper");
                }
                WheelRecipe.denied=0;
                a.Player.IsNetworkGamer=true;
                Check(FavoriteBlock(a,needed)!=null,"not local");
                a.Player.IsNetworkGamer=false;
                Check(p.Next(current,.15f,true,false,0)<0 && p.Active && !p.Awaiting,"cooldown");
                Check(p.Next(current,.15f,true,false,255)>=0,"ready");
                current=p.Expected;
                Check(p.Confirm(current),"confirmed");
            }
        }
        Check(count==481,"missing cases");
        Console.WriteLine("PASS {0} checks with R15v FavoriteBlock. {1} plans and {2} steps checked for wet lightning, grease, passive, locked elements, network player and cooldown",checks,count,steps);
    }
}
