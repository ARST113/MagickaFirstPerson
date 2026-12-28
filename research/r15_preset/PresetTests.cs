using System;
using System.Collections.Generic;
using MagickaFirstPerson;
using Magicka;
using Magicka.GameLogic.Spells;

class Probe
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
    static HashSet<int> Reachable()
    {
        var pending=new Queue<int>();
        var seen=new HashSet<int>();
        pending.Enqueue(0);
        seen.Add(0);
        while(pending.Count>0)
        {
            int state=pending.Dequeue();
            for(int i=0;i<8;i++)
            {
                var list=Restore(state);
                Press(list,i);
                int p=Snapshot(list);
                if(seen.Add(p)) pending.Enqueue(p);
            }
        }
        seen.Remove(0);
        return seen;
    }
    static string Replay(SpellPreset p,int target,int hz)
    {
        var list=new StaticList<Spell>();
        Check(p.Start(target,0),"start");
        Check(p.Target==target && p.Step==0 && p.Total>0 && p.Total<=11 && !p.Complete && p.Active && !p.Awaiting,"initial");
        float dt=1f/hz,now=0f;
        float[] ready=new float[8];
        int ticks=0,required=0,elementMask=0;
        string order="";
        while(p.Active)
        {
            Check(++ticks<hz*4,"stalled");
            int before=Snapshot(list);
            Check(p.Expected==before,"stable prefix");
            int wanted=p.NextBinding;
            int action=p.Next(before,dt,true,false);
            if(action>=0)
            {
                Check(action==wanted && action<8 && p.Awaiting,"action");
                Check(now+.00001f>=ready[action],"faster than native cooldown");
                ready[action]=now+.125f;
                order+=Keys[action];
                required|=1<<action;
                elementMask|=SpellPreset.Element(action);
                Press(list,action);
                int actual=Snapshot(list);
                if(actual!=p.Expected || actual==before)
                    throw new Exception(String.Format("0x{0:X} {1} expected {2:X} got {3:X} from {4:X}",target,order,p.Expected,actual,before));
                Check(p.Confirm(actual) && !p.Awaiting && p.Step==order.Length,"confirmation");
            }
            now+=dt;
        }
        Check(Snapshot(list)==target && p.Complete && p.Step==p.Total && p.NextBinding==-1,"final");
        Check(p.Required==required && p.ElementsRequired==elementMask,"required masks");
        Check(p.Next(target,dt,true,false)==-1 && !p.Confirm(target),"exhausted");
        return order;
    }
    static void Exhaustive()
    {
        var reachable=Reachable();
        var p=new SpellPreset();
        int accepted=0,tried=0,uncovered=0;
        string examples="";
        for(int length=1,many=10;length<=5;length++,many*=10)
        {
            for(int n=0;n<many;n++)
            {
                int target=0;
                for(int d=n,i=0;i<length;d/=10,++i) target|=(1+d%10)<<(4*i);
                ++tried;
                if(!SpellPreset.CanBuild(target))
                {
                    if(reachable.Contains(target))
                    {
                        if(uncovered<12) examples+=" "+target.ToString("X");
                        ++uncovered;
                    }
                    Check(!p.Start(target) && !p.Active,"rejected Start");
                    continue;
                }
                Check(reachable.Contains(target),"native reachability");
                ++accepted;
                Replay(p,target,60);
            }
        }
        Check(tried==111110 && accepted+uncovered==reachable.Count,"coverage accounting");
        Check(reachable.Count==19877 && accepted==19396 && uncovered==481,"reference reachability regression");
        Console.WriteLine("PASS {0} target strings. Native BFS {1} reachable. Accepted {2}, rejected {3}, unsupported but reachable {4}.{5}",
             tried,reachable.Count,accepted,tried-accepted,uncovered,examples);
    }
    static void Inputs()
    {
        var p=new SpellPreset();
        Check(SpellPreset.Element(-1)==0 && SpellPreset.Element(8)==0,"invalid binding");
        foreach(int bad in new[]{-1,0,0x100000,0x1001,0x10,0xB,0xF,0x95,0xA5,0x55A5,0x88,0x5222,0x522A,0x67,0x43,0x51,0x25,0xA9})
            Check(!SpellPreset.CanBuild(bad) && !p.Start(bad) && p.Next(0,.1f,true,false)==-1,"unsafe 0x"+bad.ToString("X"));
        foreach(int hz in new[]{10,15,20,24,30,50,60,75,90,120,144,240})
        {
            Check(Replay(p,IceBlade,hz)=="1414QE3","QRQRASE");
            Check(Replay(p,0x465,hz)=="QEF","haste");
            Check(Replay(p,0xA,hz)=="1F","steam");
            Check(Replay(p,0x93,hz)=="441","cold then ice");
            Check(Replay(p,0xA4,hz)=="FF1","fire then steam");
            Check(Replay(p,0x92,hz)=="114","water then ice");
            Check(Replay(p,0x52,hz)=="14QF","freeze before lightning");
            Check(Replay(p,0x526,hz)=="E14QF","water next to lightning");
            Check(Replay(p,0x99999,hz)=="1414141414","five ice");
            Check(Replay(p,0x44444,hz)=="FFFFF","five fire");
        }
        Console.WriteLine("PASS native cooldown spacing 10-240 Hz, repeats, merged slots, 14 after Q / 1F after Q rejected");
    }
    static void Interruptions()
    {
        var p=new SpellPreset();
        Check(!p.Start(IceBlade,1) && !p.Start(IceBlade,-1),"nonempty or stale");
        Check(p.Start(IceBlade) && !p.Start(1) && p.Target==IceBlade,"no reentry");
        Check(p.Next(0,.05f,true,false,254)==-1 && p.Step==0 && !p.Awaiting && p.Active,"native cooldown");
        Check(p.Next(0,.05f,true,false,255)==0 && p.Confirm(2),"cooldown done");
        Check(p.Next(2,.1f,true,false)==3 && !p.Confirm(2) && !p.Active,"no native effect");
        Check(p.Next(2,.1f,true,false)==-1,"no replay");
        Check(p.Start(IceBlade) && p.Next(0,.05f,true,false)==0 && !p.Confirm(4) && !p.Active,"wrong same-size slot");
        Check(p.Start(IceBlade) && p.Next(0,.05f,true,false)==0 && p.Next(0,.05f,true,false)==-1 && !p.Active,"lost AfterInput");
        Check(p.Start(IceBlade),"blocked");
        for(int i=0;i<40;i++)Check(p.Next(0,.02f,true,false,0)==-1,"wait only");
        Check(!p.Active && p.Next(0,.02f,true,false)==-1,"timeout");
        foreach(float bad in new[]{-.1f,.26f,float.NaN,float.PositiveInfinity})
            Check(p.Start(IceBlade) && p.Next(0,bad,true,false)==-1 && !p.Active,"invalid time");
        for(int interrupt=0;interrupt<7;interrupt++)
        for(int reason=0;reason<4;reason++)
        {
            var list=new StaticList<Spell>();
            Check(p.Start(IceBlade),"interrupt start");
            for(int i=0;i<interrupt;i++)
            {
                int action=p.Next(Snapshot(list),.15f,true,false);
                Press(list,action);
                Check(p.Confirm(Snapshot(list)),"interrupt prefix");
            }
            int prev=Snapshot(list);
            if(reason==0)Check(p.Next(prev,.15f,false,false)==-1,"lost permission");
            if(reason==1)Check(p.Next(prev,.15f,true,true)==-1,"manual priority");
            if(reason==2)Check(p.Next(prev+1,.15f,true,false)==-1,"foreign queue edit");
            if(reason==3)p.Cancel();
            Check(!p.Active && !p.Complete && p.Next(prev,.15f,true,false)==-1 && Snapshot(list)==prev,"no stale suffix");
        }
        var buttons=new FpsButtons();
        buttons.Update(false,false,false,false,false,false);
        Check(p.Start(IceBlade) && p.Next(0,.1f,true,false)==0 && p.Confirm(2),"cast test");
        p.Cancel(); buttons.Reset();
        for(int i=0;i<6;i++) {
            buttons.Update(true,false,false,false,false,false);
            Check(!buttons.Query(false,11,0) && !buttons.Query(false,11,1),"no accidental partial release");
        }
        buttons.Update(false,false,false,false,false,false);
        buttons.Update(true,false,false,false,false,false);
        Check(buttons.Query(false,11,1) && buttons.Query(false,13,0),"next deliberate press");
        Console.WriteLine("PASS manual input, 7 interruption points, foreign edits, cooldown waits, stale receipt, early LMB suppressed until release");
    }
    public static void Main()
    {
        Inputs();
        Interruptions();
        Exhaustive();
        Console.WriteLine("PASS {0} checks",checks);
    }
}
