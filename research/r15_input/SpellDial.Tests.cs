using System;
using MagickaFirstPerson;

// Compile with SpellDial.cs and FpsButtons.cs alone. Inputs are logic ticks.
internal static class SpellDialTests
{
    const int X = 1, Side = 2, Left = 4, Right = 8, Self = 16, Use = 32,
        Area = 64, Shift = 128, Cancel = 256;
    const int MoveKey = 11, CastKey = 8, SelfKey = 9, ShiftKey = 13;
    const int Down = 0, Press = 1, Release = 2;
    static int checks;
    static void Check(bool ok, string why)
    {
        ++checks;
        if (!ok) throw new Exception("SpellDial: " + why);
    }

    static void Keyboard()
    {
        SpellDial d = new SpellDial();
        for (int old = 0; old < 256; ++old)
        for (int next = 0; next < 256; ++next)
        for (int shift = 0; shift < 2; ++shift)
        {
            d.Reset();
            d.Poll(old, shift == 0, false, false, false, false, 0, 0);
            Check(d.Pressed == 0, "held keys on re-entry");
            bool captured = d.Poll(next, shift != 0, false, false, false, false, 0, 0);
            int expected = 0;
            for (int k = 0; k < 8; ++k)
                if ((next & (1 << k)) != 0 && (old & (1 << k)) == 0)
                    expected |= 1 << (shift != 0 ? k % 4 : k);
            Check(!captured && d.View == 0 && d.Upper == (shift != 0) &&
                d.Pressed == expected, "physical front, layer or alias collision");
            d.Poll(next, shift == 0, false, false, false, false, 0, 0);
            Check(d.Pressed == 0, "layer change replayed a held key");
        }
    }

    static void Sectors()
    {
        int[] x = { 0, 30, 30, 30, 0, -30, -30, -30 };
        int[] y = { -30, -30, 0, 30, 30, 30, 0, -30 };
        int[] action = { 7, 4, 5, 6, 3, 0, 1, 2 };
        SpellDial d = new SpellDial();
        d.Poll(0, false, false, false, false, false, 0, 0);
        for (int i = 0; i < 8; ++i)
        {
            Check(SpellDial.Binding(i) == action[i], "binding order");
            Check(d.Poll(0, true, true, false, false, false, x[i], y[i]) &&
                (d.View & 15) == i+2 && d.Pressed == 0, "open/sector");
            Check(d.Poll(0, true, false, false, false, false, 0, 0) &&
                d.Pressed == (1 << action[i]) && d.View == 0, "release selects once");
            Check(!d.Poll(0, false, false, false, false, false, 0, 0) &&
                d.Pressed == 0, "stale release");
        }
        d.Poll(0, false, true, false, false, false, 0, -15);
        Check((d.View & 15) == 1, "inside dead zone");
        d.Poll(0, false, true, false, false, false, 0, -1);
        Check((d.View & 15) == 2, "enter at radius 16");
        d.Poll(0, false, true, false, false, false, 0, 5);
        Check((d.View & 15) == 2, "retain at 11");
        d.Poll(0, false, false, false, false, false, 0, 1);
        Check(d.Pressed == 0, "return to center on release");
        d.Poll(0, false, true, false, false, false, 0, -10000);
        Check(((d.View >> 12) & 255) == 0 && ((d.View >> 4) & 255) == 72, "cursor clamp");
        d.Poll(0, false, false, false, false, false, 0, 72);
        Check(d.Pressed == 0, "clamped cursor can return to center");
    }

    static void Boundaries()
    {
        SpellDial d = new SpellDial();
        d.Poll(0, false, false, false, false, false, 0, 0);
        d.Poll(0, false, true, false, false, false, -40, -40);
        d.Poll(0, false, true, false, false, false, 24, 0);
        Check((d.View & 15) == 9, "retain sector 7 near sector 0");
        d.Poll(0, false, true, false, false, false, 4, 0);
        Check((d.View & 15) == 2, "wrap from sector 7 to 0");
        d.Poll(0, false, false, false, false, false, -6, 0);
        Check(d.Pressed == 128, "hysteresis on trigger release");
        d.Poll(0, false, true, false, false, false, 1, 40);
        d.Poll(0, false, false, false, false, false, -2, 0);
        Check(d.Pressed == 8, "angle crosses minus pi at cold");
    }

    // Adapter for the two state machines. No game, input device or clock.
    sealed class Pair
    {
        internal readonly SpellDial d = new SpellDial();
        internal readonly FpsButtons b = new FpsButtons();
        readonly bool swapped;
        internal Pair(bool swap) { swapped = swap; Tick(0, 0, 0, 0, false, 0); }
        internal void Tick(int flags, int keys, int dx, int dy, bool captured, int elementMask)
        {
            bool left = (flags & Left) != 0, right = (flags & Right) != 0;
            bool self = (flags & Self) != 0, use = (flags & Use) != 0;
            bool shift = (flags & Shift) != 0, area = (flags & Area) != 0;
            // The previous command must receive its release before wheel capture.
            bool blocked = self || use || area || (flags & Cancel) != 0 || b.Casting || b.Attacking;
            bool owns = d.Poll(keys, shift, (flags & (X|Side)) != 0, left, right, blocked, dx, dy);
            if (owns) b.Reset();
            b.Update(swapped ? right : left, (swapped ? left : right) || area,
                self, use, shift || area, false);
            Check(owns == captured, "ownership at flags " + flags);
            Check(d.Pressed == elementMask, "element at flags " + flags);
            if (owns)
            {
                Check(!b.Attacking && !b.Casting && !b.UsePressed && !b.UseFallback, "leaked command");
                for (int edge = 0; edge <= 2; ++edge)
                    Check(!b.Query(true, MoveKey, edge) && !b.Query(true, CastKey, edge)
                        && !b.Query(true, SelfKey, edge), "leaked combat edge");
            }
        }
        internal void Idle(int flags)
        {
            Tick(flags, 0, 0, 0, false, 0);
            Check(!b.Attacking && !b.Casting && !b.UsePressed, "held button captured after wheel");
        }
    }

    static void Clicks(bool swap)
    {
        Pair p = new Pair(swap);
        p.Tick(X, 0, 0, -30, true, 0);
        p.Tick(X|Side|Left, 16, 0, 0, true, 128);
        Check((p.d.View & (1 << 20)) != 0, "manual selection indicator");
        p.Tick(Side|Left, 16, 30, 30, true, 0);
        p.Tick(Side, 16, 0, 0, true, 0);
        p.Tick(Side|Left, 16, 0, 0, true, 32);
        p.Tick(Left, 16, 0, 0, true, 0);
        p.Tick(Left|Shift, 16, 0, 0, false, 0);
        Check(!p.b.Attacking && !p.b.Casting, "held selection becomes combat");
        p.Idle(0);
        p.Tick(Shift, 16, 0, 0, false, 1);
        p.Tick(X, 0, 0, 0, true, 0);
        p.Tick(Left, 0, -30, 0, true, 2); // Click and trigger release together.
        p.Idle(Left);
        p.Idle(0);
        p.Tick(X, 0, 0, 0, true, 0);
        p.Tick(X|Left, 0, 0, 0, true, 0); // Click in center inhibits auto-commit.
        p.Tick(X, 0, 0, 24, true, 0);
        p.Tick(0, 0, 0, 0, true, 0);
        p.Idle(0);
    }

    static void Cancellation(bool swap)
    {
        int[] reasons = { Right, Cancel, Self, Use, Area, Right|Left };
        foreach (int reason in reasons)
        for (int release = 0; release < 2; ++release)
        {
            Pair p = new Pair(swap);
            p.Tick(X, 0, 28, 0, true, 0);
            if (release == 0)
            {
                p.Tick(X|reason, 0, 0, 0, true, 0);
                Check(p.d.View == 0, "cancel hides wheel");
                p.Tick(X|Left, 0, 0, 30, true, 0); // No revival or click.
            }
            p.Tick(reason, 0, 0, 0, true, 0);
            p.Idle(reason);
            p.Idle(0);
            p.Tick(X, 0, 0, 24, true, 0);
            p.Tick(0, 0, 0, 0, true, 8);
        }
        Pair alias = new Pair(swap);
        alias.Tick(X, 0, 25, 0, true, 0);
        alias.Tick(X|Left, 16, 0, 0, true, 32);
        alias.Tick(X|Right, 32, 0, 0, true, 0);
        alias.Tick(Shift, 64, 0, 0, true, 0);
        alias.Tick(0, 64, 0, 0, false, 0);
        alias.Idle(0);
        alias.Tick(Shift, 64, 0, 0, false, 4);
        Pair q = new Pair(swap);
        q.Tick(X, 0, 0, 30, true, 0);
        q.d.Reset(); q.b.Reset();
        Check(q.d.View == 0 && q.d.Pressed == 0 && !q.d.Upper, "reset");
        q.Tick(X|Left, 32, 0, -30, false, 0);
        q.Tick(X, 32, 0, -30, false, 0);
        q.Tick(0, 32, 0, -30, false, 0);
        q.Idle(0);
    }

    static void ReleaseAndOpen(bool swap)
    {
        int[] commands = { Self, swap ? Right : Left, swap ? Left : Right, Area };
        int[] actions = { SelfKey, MoveKey, CastKey, CastKey };
        for (int i = 0; i < commands.Length; ++i)
        {
            Pair p = new Pair(swap);
            p.Tick(commands[i], 0, 0, 0, false, 0);
            Check(p.b.Query(false, actions[i], Press), "pre-wheel command press");
            p.Tick(X, 0, 0, -30, false, 0);
            Check(p.b.Query(false, actions[i], Release), "X stole release " + actions[i]);
            p.Idle(X);
            Check(!p.b.Query(false, actions[i], Release), "duplicate release");
            p.Idle(0);
            p.Tick(X, 0, 28, 0, true, 0);
            p.Tick(0, 0, 0, 0, true, 32);
        }
    }

    static void Combat(bool swap)
    {
        Pair p = new Pair(swap);
        int hit = swap ? Right : Left;
        int cast = swap ? Left : Right;
        p.Tick(hit, 0, 0, 0, false, 0);
        Check(p.b.Attacking && p.b.Query(false, MoveKey, Press), "weapon press");
        p.Tick(hit|X, 0, 0, -30, false, 0);
        Check(p.b.Attacking, "trigger during attack");
        p.Idle(X);
        Check(p.b.Query(false, MoveKey, Release), "weapon release");
        p.Idle(0);
        p.Tick(Area, 0, 0, 0, false, 0);
        Check(p.b.Casting && p.b.Query(false, ShiftKey, Down), "area press");
        p.Tick(Area|X, 0, 0, 0, false, 0);
        p.Idle(X);
        Check(p.b.Query(false, CastKey, Release) && p.b.Query(false, ShiftKey, Down), "area release");
        p.Idle(0);
        p.Tick(cast, 0, 0, 0, false, 0);
        p.Tick(cast|Shift, 16, 0, 0, false, 1);
        Check(p.b.Casting && !p.b.Query(false, ShiftKey, Down), "layer cannot change live cast");
        p.Idle(hit);
        Check(p.b.Query(false, CastKey, Release), "switch closes original cast");
        p.Idle(hit);
        p.Idle(0);
        p.Tick(Self, 0, 0, 0, false, 0);
        p.Tick(Self|X, 0, 0, 0, false, 0);
        p.Idle(X);
        Check(p.b.Query(false, SelfKey, Release), "self release with trigger held");
        p.Idle(0);
        p.Tick(Use, 0, 0, 0, false, 0);
        Check(p.b.UsePressed && p.b.RouteUse(false, true), "V after cancellation");
    }

    public static int Main()
    {
        try { Run(); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    static void Run()
    {
        Keyboard();
        Sectors();
        Boundaries();
        for (int i = 0; i < 2; ++i)
        {
            Clicks(i != 0);
            Cancellation(i != 0);
            Combat(i != 0);
            ReleaseAndOpen(i != 0);
        }
        Console.WriteLine("PASS: SpellDial and FpsButtons, {0} checks", checks);
    }
}
