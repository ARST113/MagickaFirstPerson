using System;
using MagickaFirstPerson;

internal static class ButtonTests
{
    static int checks;
    static void Check(bool state, string description)
    {
        ++checks;
        if (!state) throw new Exception(description);
    }

    static void Main()
    {
        FpsButtons b = new FpsButtons();
        const int Move=11, Cast=8, Self=9, Shift=13;
        b.Update(true,false,false,false,false,false);
        Check(!b.Attacking, "do not replay a held button on focus");
        b.Update(false,false,false,false,false,false);
        b.Update(true,false,false,false,false,false);
        Check(b.Attacking && b.Query(false,Shift,0) && b.Query(false,Move,1),"left attack");
        b.Update(true,false,false,false,false,true);
        Check(!b.Query(false,Move,1) && b.Attacking,"swing does not turn into pickup");
        b.Update(false,false,false,false,false,true);
        Check(b.Query(false,Move,2) && b.Query(false,Shift,0),"weapon release");
        b.Update(true,false,false,false,false,true);
        Check(!b.Attacking && !b.Query(false,Shift,0) && b.Query(false,Move,1),"native interaction");
        b.Update(false,false,false,false,false,false);
        b.Update(false,true,false,false,false,false);
        Check(b.Casting && !b.Query(true,Shift,0) && b.Query(false,Cast,0),"force");
        b.Update(true,true,false,false,true,false);
        Check(b.Casting && !b.Query(true,Shift,0) && !b.Query(true,Move,0),"charge protected");
        b.Update(true,false,false,false,true,false);
        Check(!b.Casting && !b.Attacking,"secondary release");
        b.Update(true,false,false,false,false,false);
        Check(!b.Attacking,"overlap does not replay");
        b.Update(false,false,false,false,false,false);
        b.Update(false,true,false,false,true,false);
        b.Update(false,true,false,false,false,false);
        Check(b.Query(false,Shift,0) && b.Casting, "area latched");
        b.Update(false,false,false,false,false,false);
        b.Update(false,false,true,false,false,false);
        Check(b.Query(false,Self,1),"self press");
        b.Update(false,false,true,false,false,false);
        Check(!b.Query(true,Self,1),"no second self press");
        b.Update(false,false,false,false,false,false);
        Check(b.Query(false,Self,2),"self release");
        b.Update(false,false,false,true,false,true);
        Check(b.UsePressed && !b.Attacking, "use");
        b.Update(false,false,false,true,false,true);
        Check(!b.UsePressed,"no repeated interaction");
        b.Reset();
        Check(!b.UsePressed && !b.Casting && !b.Attacking,"paused");
        Check(b.Query(true,3,1) && !b.Query(false,3,1),"unrelated keys");
        Console.WriteLine("PASS: FPS button state, {0} checks",checks);
    }
}
