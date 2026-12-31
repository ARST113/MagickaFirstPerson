using System;
using MagickaFirstPerson;
class ChainTests
{
    static int checks;
    static void Check(bool yes,string what)
    {
        ++checks;
        if(!yes) throw new Exception(what);
    }
    static void Main()
    {
        int count=0;
        for(int p=0; p<13; ++p)
        {
            for(int col=0; col<3; ++col)
            {
                int n=SpellChain.Step(p,16<<col);
                SpellChain.Choice pick=SpellChain.At(n);
                string name=SpellChain.Path(n);
                Check(SpellChain.Parent(n)==p && n==p*3+1+col,name);
                Check(SpellChain.Step(n,0)==n && SpellChain.Step(n,48)==n,name);
                Check(SpellChain.Route(n,2,false)==0 && SpellChain.Route(n,3,true)==0,name);
                if(p==0)
                {
                    Check(pick.Target==0 && SpellChain.Route(n,1,false)==0,name);
                    continue;
                }
                ++count;
                Check(SpellChain.Route(n,1,false)==pick.Route && pick.Route!=0,name);
                Check(SpellChain.Route(n,4,true)==SpellChain.Area &&
                    SpellChain.Route(n,4,false)==SpellChain.Self,name);
                SpellPreset plan=new SpellPreset();
                Check(plan.Start(pick.Target) && plan.ElementsRequired==V3HintKeys.Required(pick.Target),name);
                int actual=0;
                for(int i=0; i<10 && plan.Active; ++i)
                {
                    Check(plan.Next(actual,1f/60f,true,false,255,true)>=0,name);
                    actual=plan.Expected;
                    Check(plan.Confirm(actual),name);
                }
                Check(plan.Complete && actual==pick.Target && SpellSlots.Count(actual)<=5,name);
                Check(SpellChain.Final(n)==(p>=4),name);
                if(p>=4) Check(SpellChain.Step(n,32)==n,name);
            }
        }
        Check(count==36,"coverage");
        Check(SpellChain.At(19).Target==0x86599 && SpellChain.At(19).Route==SpellChain.Weapon &&
            V3HintKeys.ForPacked(SpellChain.At(19).Target)=="1 4 1 4 Q E 3","QRQRASE");
        ChainPress button=new ChainPress();
        button.Take(1);
        Check(button.Consume(1)==0 && button.Held==0,"early");
        button.Finish(SpellChain.Forward);
        Check(button.Consume(1)==0 && button.Held==SpellChain.Forward,"hold");
        button.Consume(0);
        Check(button.Held==0 && button.Consume(1)==1,"release");
        button.Take(4);
        button.Consume(0);
        button.Finish(SpellChain.Self);
        Check(button.Held==0,"tap");
        button.Take(1);
        button.Finish(SpellChain.Weapon);
        Check(button.Consume(1)==0 && button.Held==0,"no swing");
        button.Reset();
        Check(button.Consume(1)==1 && button.Held==0,"reset");
        Console.WriteLine("PASS SpellChain 9 base + 27 variants, {0} checks",checks);
    }
}
