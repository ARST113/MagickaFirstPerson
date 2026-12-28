using System;
using MagickaFirstPerson;

// Compile with the proposed FpsButtons.cs and the CLR2 compiler. No game or input device.
internal static class InteractionTests
{
    const int Move=11, Cast=8, Self=9, Shift=13;
    static int checks;
    static void Check(bool success, string name)
    {
        ++checks;
        if (!success) throw new Exception(name);
    }

    static FpsButtons Create()
    {
        FpsButtons b = new FpsButtons();
        b.Update(false,false,false,false,false,false);
        return b;
    }

    public static void Main()
    {
        // Cross previous-frame marker, current-frame target, shift, and simultaneous inputs.
        // Current target means the native picker's flag12, NOT the previous cursor.
        for (int mask=0; mask<64; ++mask)
        {
            bool last=(mask & 1)!=0, active=(mask & 2)!=0, shift=(mask & 4)!=0;
            bool hit=(mask & 8)!=0, cast=(mask & 16)!=0, self=(mask & 32)!=0;
            FpsButtons b=Create();
            b.Update(hit,cast,self,true,shift,last);
            Check(!b.Query(shift,Shift,0), "V must always follow the non-weapon branch");
            Check(!b.Query(hit,Move,0), "no click-to-walk or stale target lock");
            Check(!b.Query(cast,Cast,0) && !b.Query(self,Self,1), "only use");
            bool selected=b.RouteUse(b.Query(hit,Move,1),active);
            Check(selected==active, "same-tick native target");
            Check(b.UseFallback==!active, "fallback on misses only");
            for (int tick=0; tick<15; tick++)
            {
                b.Update(hit,cast,self,true,shift,last);
                Check(!b.RouteUse(b.Query(hit,Move,1),!active) && !b.UseFallback, "one action while held");
            }
            b.Update(hit,cast,self,false,shift,last);
            Check(!b.Attacking && !b.Casting && !b.UseFallback, "no delayed combat after V");
            b.Reset();
            b.Update(false,false,false,true,false,false);
            Check(!b.RouteUse(false,true) && !b.UseFallback, "no held input replay after pause");
        }
        FpsButtons f=Create();
        f.Update(false,false,false,true,false,false);
        Check(!f.UseFallback, "no proximity fallback if the native non-weapon branch was skipped");
        for (int mask=0; mask<4; ++mask)
        {
            bool area=(mask&1)!=0, primary=(mask&2)!=0;
            FpsButtons b=Create();
            b.Update(primary,!primary,false,false,area,false);
            for (int i=0; i<120; ++i)
            {
                b.Update(primary,!primary,false,true,!area,true);
                Check(b.Query(!area,Shift,0)==(primary||area), "held attack type must not change");
                Check(!b.UsePressed && !b.UseFallback && !b.RouteUse(false,true), "V cannot overwrite charge");
                Check(primary ? b.Attacking : b.Casting, "charge not interrupted");
            }
            b.Update(false,false,false,true,false,true);
            Check(b.Query(false,primary?Move:Cast,2), "preserve release edge");
            b.Update(false,false,false,true,false,true);
            Check(!b.RouteUse(false,true) && !b.UseFallback, "no queued V");
        }
        FpsButtons l=Create();
        l.Update(true,false,false,false,false,true);
        Check(!l.Attacking && !l.Query(false,Shift,0) && l.RouteUse(l.Query(false,Move,1),true),
              "LMB still activates the rack");
        Check(!l.UseFallback, "LMB does not dispatch proximity action");
        Console.WriteLine("PASS targeted V / LMB / RMB: {0} checks",checks);
    }
}
