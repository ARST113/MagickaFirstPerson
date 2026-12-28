using System;
using System.Collections.Generic;
using MagickaFirstPerson;
using Magicka;
using Magicka.GameLogic.Spells;

class Graph
{
    static int checks;
    static readonly SpellManager manager = new SpellManager();
    const string Keys = "1234QERF";
    const int IceBlade = 0x86599;
    static void Check(bool test,string name){++checks;if(!test)throw new Exception(name);}
    static int Snapshot(StaticList<Spell> list)
    {
        int p=0;
        for(int i=0;i<list.Count;++i)
        {
            p=SpellSlots.Append(p,i,(int)list[i].Element);
            if(p<0) throw new Exception("non-native slot "+list[i].Element);
        }
        return p;
    }
    static void Press(StaticList<Spell> list,int action)
    {
        Spell part;
        Spell.DefaultSpell((Elements)SpellPreset.Element(action),out part);
        manager.TryAddToQueue(null,null,list,5,ref part);
    }
    static StaticList<Spell> Restore(int packed)
    {
        var list=new StaticList<Spell>();
        while(packed!=0)
        {
            Spell part;
            Spell.DefaultSpell((Elements)(1<<((packed&15)-1)),out part);
            list.Add(part);
            packed>>=4;
        }
        return list;
    }
    static void Main(string[] args)
    {
        var pending=new Queue<int>();
        var seen=new HashSet<int>();
        pending.Enqueue(0);
        seen.Add(0);
        using(var output = new System.IO.StreamWriter(args[0]))
        {
            while(pending.Count>0)
            {
                int state=pending.Dequeue();
                string row=state.ToString("X")+"\t"+(SpellPreset.CanBuild(state)?1:0);
                for(int i=0;i<8;i++)
                {
                    var list=Restore(state);
                    Press(list,i);
                    int p=Snapshot(list);
                    if(seen.Add(p)) pending.Enqueue(p);
                    row+="\t"+p.ToString("X");
                }
                output.WriteLine(row);
            }
        }
        Check(seen.Count==19878,"graph");
        Console.WriteLine("PASS {0} native states extracted, including empty",seen.Count);
    }
}
