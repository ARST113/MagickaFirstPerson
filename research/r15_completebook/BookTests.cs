using System;
using System.Collections.Generic;
using MagickaFirstPerson;
using Magicka;
using Magicka.GameLogic.Spells;

class BookTests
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
    static Dictionary<int,int> Distances(int rule)
    {
        var todo=new Queue<int>();
        var distances=new Dictionary<int,int>();
        todo.Enqueue(0);
        distances.Add(0,0);
        while(todo.Count>0)
        {
            int state=todo.Dequeue();
            if (rule==1 && state>=0x10000) continue;
            for(int i=0;i<8;i++)
            {
                var list=Restore(state);
                int old=list.Count;
                Press(list,i);
                if(rule==2 && list.Count<old) continue;
                int next=Snapshot(list);
                if(distances.ContainsKey(next))continue;
                distances.Add(next,distances[state]+1);
                todo.Enqueue(next);
            }
        }
        distances.Remove(0);
        return distances;
    }
    static string Replay(int target,SpellPreset book,OldSpellPreset before,int distance,out int ticks)
    {
        Check(book.Start(target,0),"start");
        if(before!=null) Check(before.Start(target,0) && before.Target==book.Target &&
             before.Required==book.Required && before.ElementsRequired==book.ElementsRequired &&
             before.Total==book.Total,"old masks");
        Check(book.Total==distance,"path length for "+target.ToString("X"));
        Check(book.Total<=19 && book.Total>0,"capacity");
        string path="";
        ticks=0;
        var list=new StaticList<Spell>();
        var ready=new int[8];
        int used=0, elements=0;
        while(book.Active)
        {
            int old=Snapshot(list);
            Check(book.Expected==old && !book.Awaiting,"receipt state");
            int next=book.NextBinding;
            int mask=ready[next]<=ticks ? 1<<next : 0;
            int action=book.Next(old,1f/60f,true,false,mask);
            if(before!=null)
                Check(before.Next(old,1f/60f,true,false,mask)==action && before.Expected==book.Expected,
                      "old action and timing");
            if(action>=0)
            {
                Check(action==next && action<8 && book.Awaiting,"one action");
                Check(ready[action]<=ticks,"cooldown");
                ready[action]=ticks+8;
                path+=Keys[action];
                used |= 1<<action;
                elements |= SpellPreset.Element(action);
                Press(list,action);
                int after=Snapshot(list);
                Check(old!=after && after==book.Expected && list.Count<=5,"native transition");
                Check(book.Confirm(after) && book.Step==path.Length && !book.Awaiting,"accepted");
                if(before!=null)Check(before.Confirm(after) && before.Step==book.Step,"old confirmation");
            }
            Check(++ticks<=160,"maximum duration");
        }
        --ticks;
        Check(used==book.Required && elements==book.ElementsRequired,"all primitive keys");
        Check(Snapshot(list)==target && book.Complete && book.Expected==target,"complete");
        if(before!=null) Check(before.Complete,"old completion");
        else
        {
            Check((book.ElementsRequired&30)==30,"all cold fire water lightning checks");
            int allowed=30;
            for(int p=target; p!=0; p>>=4) if((p&15)<=8) allowed|=1<<((p&15)-1);
            Check((book.ElementsRequired & ~allowed)==0,"no unrelated ingredients");
        }
        return path;
    }
    static void CheckInterruptions(int target,string path)
    {
        var book=new SpellPreset();
        for(int cutoff=0;cutoff<path.Length;cutoff++)
        {
            foreach(int reason in new int[]{0,1,2})
            {
                Check(book.Start(target,0),"restart");
                int current=0;
                for(int i=0;i<cutoff;i++)
                {
                    int action=book.Next(current,.15f,true,false);
                    current=book.Expected;
                    Check(Keys[action]==path[i] && book.Confirm(current),"prefix");
                }
                if(reason==2)
                {
                    Check(book.Next(current,.15f,true,false)>=0 && !book.Confirm(current),"no receipt");
                }
                else Check(book.Next(current,.15f,reason!=0,reason==1)<0,"manual or blocked");
                Check(!book.Active && !book.Complete && !book.Awaiting && book.Next(current,.15f,true,false)<0,"no resumed action");
            }
        }
    }
    static void Main(string[] args)
    {
        var dist=Distances(0);
        var shortQueue=Distances(1);
        var adding=Distances(2);
        Console.WriteLine("BFS: {0} nonempty ordered queues, {1} without pressing into a full queue, {2} with no slot removal",dist.Count,shortQueue.Count,adding.Count);
        int valid=0,old=0,four=0,five=0,maximum=0,longest=0;
        var book=new SpellPreset();
        var legacy=new OldSpellPreset();
        Check(!SpellPreset.CanBuild(-1) && !SpellPreset.CanBuild(0x100000),"bounds");
        for(int p=0;p<0x100000;p++)
        {
            bool yes=SpellPreset.CanBuild(p);
            if(yes!=dist.ContainsKey(p)) throw new Exception("mismatch 0x"+p.ToString("X")+" enabled="+yes);
            if(yes)++valid;
        }
        Console.WriteLine("PASS all 1048576 packed values: {0} accepted. No false positives or omissions",valid);
        using(var output=new System.IO.StreamWriter(args[0]))
        {
            output.WriteLine("target_hex\tkeys\tpresses\tframes60\tconfirmed_spellslots_hex");
            foreach(var pair in dist)
            {
                int target=pair.Key,ticks;
                bool previous=OldSpellPreset.CanBuild(target);
                string path=Replay(target,book,previous?legacy:null,pair.Value,out ticks);
                if(previous){++old;continue;}
                Check(!shortQueue.ContainsKey(target),"full queue is required");
                CheckInterruptions(target,path);
                maximum=Math.Max(maximum,ticks);
                longest=Math.Max(longest,path.Length);
                if(SpellSlots.Count(target)==4)
                {
                    ++four;
                    Check(!adding.ContainsKey(target) && path.EndsWith("1"),"natural final cancellation");
                }
                else
                {
                    ++five;
                    Check(SpellSlots.Count(target)==5 && adding.ContainsKey(target),"direct full target");
                }
                var list=new StaticList<Spell>();
                var snapshots=new List<string>();
                foreach(char key in path) {Press(list,Keys.IndexOf(key));snapshots.Add(Snapshot(list).ToString("X"));}
                output.WriteLine("{0:X}\t{1}\t{2}\t{3}\t{4}",target,path,path.Length,ticks,String.Join(",",snapshots.ToArray()));
            }
        }
        Check(valid==19877 && old==19396 && four==50 && five==431 && longest==19,"expected distribution");
        Console.WriteLine("PASS {0} prior plans identical. {1} new four-slot, {2} new five-slot. All match shortest native input lengths",old,four,five);
        Console.WriteLine("PASS {0} transition checks. Longest new plan {1} presses, at most {2} ticks at 60 Hz with no initial cooldown",checks,longest,maximum);
    }
}
