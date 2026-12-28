// Test-only adapter. Check.ps1 fills in the pure queue operations from local
// analysis copies and omits the audio, achievement and particle side effects.
using System;
using System.Collections.Generic;
using MagickaFirstPerson;
using Magicka;
using Magicka.GameLogic.Spells;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.Items;

namespace Magicka
{
    [Flags] enum Elements { None=0,Earth=1,Water=2,Cold=4,Fire=8,Lightning=16,Arcane=32,Life=64,
                            Shield=128,Ice=256,Steam=512,Poison=1024,All=65535,PhysicalElements=257,Beams=96 }
    enum SpellType { Push,Spray,Projectile,Shield,Beam,Lightning,Magick }
    static class Defines { internal static Elements ElementFromIndex(int i){return (Elements)(1<<i);} }
    class StaticList<T>:List<T> {}
}
namespace Magicka.GameLogic.Spells
{
    struct Spell
    {
        // SPELL_BODY
    }
    class SpellManager
    {
        // MANAGER_BODY
    }
}
namespace Magicka.GameLogic.Entities
{
    class Avatar
    {
        public bool Dead;
        public Attachment[] Equipment = new Attachment[]{new Attachment(),new Attachment()};
    }
}
namespace Magicka.GameLogic.Entities.Items
{
    class Attachment { public Item Item = new Item(); }
    class Item
    {
        public StaticList<Spell> mSpellQueue = new StaticList<Spell>();
        public StaticList<Spell> SpellList { get {return mSpellQueue;} }
        readonly object mOwner = null;
        // ITEM_BODY
        return num == mSpellQueue.Count;
        }
    }
}

class Probe
{
    static int checks;
    static void Check(bool test,string name){++checks;if(!test)throw new Exception(name);}
    static StaticList<Spell> Queue(string keys)
    {
        var list=new StaticList<Spell>();
        var manager=new SpellManager();
        foreach(char key in keys)
        {
            int tile="R14FQE23".IndexOf(key);
            Check(tile>=0,"key map");
            Spell part;
            Spell.DefaultSpell((Elements)(1<<tile),out part);
            manager.TryAddToQueue(null,null,list,5,ref part);
        }
        return list;
    }
    static void Charge(Item item,StaticList<Spell> input)
    {
        foreach(Spell value in input)
        {
            Spell spell=value;
            item.TryAddToQueue(ref spell,false);
        }
        input.Clear();
    }
    static void Main()
    {
        var dial=new SpellDial();
        dial.Poll(0,false,false,false,false,false,0,0);
        foreach (char key in "1414QE3")
        {
            int id="1234QERF".IndexOf(key), bit=1<<id;
            Check(!dial.Poll(bit,false,false,false,false,false,0,0) && dial.Pressed==bit,"direct FPS key");
            dial.Poll(0,false,false,false,false,false,0,0);
            int altBit=id<4 ? bit<<4 : bit;
            Check(!dial.Poll(altBit,id<4,false,false,false,false,0,0) && dial.Pressed==bit,"alternate Shift row");
            dial.Poll(0,false,false,false,false,false,0,0);
        }
        var buttons=new FpsButtons();
        buttons.Update(false,false,false,false,false,false);
        buttons.Update(true,false,false,false,false,false);
        Check(buttons.Query(false,11,1) && buttons.Query(false,13,0),"primary press");
        buttons.Update(true,false,false,false,false,false);
        Check(!buttons.Query(false,11,1) && buttons.Query(false,11,0) && buttons.Query(false,13,0),"primary hold");
        buttons.Update(false,false,false,false,false,false);
        Check(buttons.Query(false,11,2) && buttons.Query(false,13,0),"primary release");
        buttons.Update(true,false,false,false,false,false);
        Check(buttons.Query(false,11,1) && buttons.Query(false,13,0),"second press");
        var manager=new SpellManager();
        var a=new Avatar();
        var item=a.Equipment[0].Item;
        Check(WeaponQueueSample.Read(a)==0,"empty weapon");
        var list=Queue("1414QE3");
        Elements[] goal={Elements.Ice,Elements.Ice,Elements.Lightning,Elements.Arcane,Elements.Shield};
        Check(list.Count==5,"two merged pairs");
        for(int i=0;i<5;i++) Check(list[i].Element==goal[i],"input element order");
        Charge(item,list);
        Check(list.Count==0 && item.SpellList.Count==5,"transfer");
        for(int i=0;i<5;i++) Check(item.SpellList[i].Element==goal[i],"weapon element order");
        for(int tick=0;tick<600;tick++) Check(WeaponQueueSample.Read(a)==0x86599,"packed snapshot");
        var total=manager.Combine(item.SpellList);
        Check(total.IceMagnitude==2 && total.ArcaneMagnitude==1 && total.LightningMagnitude==1 &&
              total.ShieldMagnitude==1 && total.TotalMagnitude()==5 && (int)total.Element==432,"magnitudes");
        Check(total.GetSpellType()==SpellType.Shield,"shield dispatch");
        Check((total.Element & Elements.PhysicalElements)==Elements.Ice,"physical barrier");
        Check((total.Element & Elements.Beams)==Elements.Arcane,"runes and explosion");
        Check(2+(int)Math.Max(total.TotalMagnitude()*.5f,1f)==4,"segment count");
        Check(225+130*Math.Sqrt(total.LightningMagnitude)==355,"nominal damage");
        item.SpellList.Clear();
        Check(WeaponQueueSample.Read(a)==0,"release clears");
        Charge(item,Queue("14"));
        Charge(item,Queue("14QE3"));
        Check(WeaponQueueSample.Read(a)==0x86599,"split charge");
        Charge(item,Queue("Q"));
        Check(WeaponQueueSample.Read(a)==0x86599,"no sixth slot");
        Charge(item,Queue("3"));
        Check(WeaponQueueSample.Read(a)==0x6599,"opposite removes shield even on a full weapon");
        var old=item;
        a.Equipment[0].Item=new Item();
        Check(WeaponQueueSample.Read(a)==0 && old.SpellList.Count==4,"no stale queue cached");
        a.Equipment[0].Item=old;
        a.Dead=true; Check(WeaponQueueSample.Read(a)==0,"death gate"); a.Dead=false;
        a.Equipment[0]=null; Check(WeaponQueueSample.Read(a)==0,"empty attachment");
        a.Equipment=null; Check(WeaponQueueSample.Read(a)==0,"no equipment");
        Check(WeaponQueueSample.Read(null)==0,"no owner");
        Console.WriteLine("PASS {0} queue + HUD checks. 1414QE3 -> Ice, Ice, Lightning, Arcane, Shield; amount 5, tiles 0x86599, 4 segments",checks);
    }
}
