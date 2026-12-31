using System;
using MagickaFirstPerson;

// Offline probe for the fps_v3 hint-plan enumerator. It uses the real
// SpellPreset (native queue rules) and no game runtime. The same loop is in
// src/V3Control.cs BuildV3HintPlan/BuildV3HintPlan-equivalent code.
internal static class V3HintTests
{
    static int checks;
    static void Check(bool ok, string why)
    {
        ++checks;
        if (!ok) throw new Exception("V3Hint: " + why);
    }

    static int Enumerate(SpellPreset probe, int target, int[] actions, int[] snaps)
    {
        probe.Cancel();
        snaps[0] = 0;
        actions[0] = 0;
        if (!probe.Start(target, 0)) return -1;
        int actual = 0, steps = 0;
        while (probe.Active && steps < 23)
        {
            int emit = -1;
            for (int tries = 0; tries < 4 && emit < 0; ++tries)
                emit = probe.Next(actual, .25f, true, false, 255);
            if (emit < 0) { probe.Cancel(); return -1; }
            actual = probe.Expected;
            if (!probe.Confirm(actual)) { probe.Cancel(); return -1; }
            actions[steps] = emit;
            ++steps;
            snaps[steps] = actual;
        }
        bool complete = probe.Complete;
        probe.Cancel();
        return complete ? steps : -1;
    }

    static void Expect(int target, int steps, int[] exact)
    {
        SpellPreset probe = new SpellPreset();
        int[] actions = new int[24];
        int[] snaps = new int[25];
        int got = Enumerate(probe, target, actions, snaps);
        Check(got == steps, "target 0x" + target.ToString("X") + " steps " + got + " != " + steps);
        Check(snaps[steps] == target, "final snapshot 0x" + target.ToString("X"));
        for (int i = 0; i < steps; ++i)
        {
            if (exact != null) Check(actions[i] == exact[i], "step " + i + " action");
            Check(snaps[i + 1] != snaps[i] || actions[i] < 0, "snapshot changed at " + i);
        }
    }

    static void Main()
    {
        // Fire; Life x5; armor Shield+Earth x3+Fire; QRQRASE.
        Expect(0x4, 1, new int[] { 7 });
        Expect(0x77777, 5, new int[] { 1, 1, 1, 1, 1 });
        Expect(0x41118, 5, new int[] { 2, 6, 6, 6, 7 });
        // SpellPreset uses a canonical plan; only length and final target are
        // asserted here because the exact order can vary with merged Ice.
        Expect(0x86599, 7, null);
        Expect(0x44444, 5, new int[] { 7, 7, 7, 7, 7 });
        Expect(0x99999, 10, null);
        // The four built-in combat hints (strong beam, charge, armor, heal)
        // must be buildable from the first room, before any Magick unlocks.
        Expect(0x655aa, 7, new int[] { 0, 7, 0, 7, 4, 4, 5 });
        Check(V3HintKeys.Ingredients(0x655aa) == "Пар ×2  +  Молния ×2  +  Волшебство", "beam slots");
        Check(V3HintKeys.Ingredients(0x86599) == "Лёд ×2  +  Молния  +  Волшебство  +  Щит", "sword slots");
        Check(V3HintKeys.Ingredients(0x41118) == "Щит  +  Земля ×3  +  Огонь", "armor slots");
        Check(V3HintKeys.Ingredients(0x77777) == "Жизнь ×5", "heal slots");
        Check(V3HintKeys.Ingredients(0x565) == "Молния  +  Волшебство  +  Молния", "ordered magick");
        foreach (int bad in new int[] { -1, 0, 0x104, 0xF, 0x111111 })
            Check(V3HintKeys.Ingredients(bad) == null, "invalid hint");
        Expect(0x66668, 5, new int[] { 2, 5, 5, 5, 5 });
        // Every base hint's canonical prefix must be a distinct HUD snapshot,
        // because Shift completion looks the current queue up by snapshot.
        int[] baseTargets = { 0x655aa, 0x86599, 0x41118, 0x77777 };
        foreach (int target in baseTargets)
        {
            SpellPreset baseProbe = new SpellPreset();
            int[] baseActions = new int[24];
            int[] baseSnaps = new int[25];
            int baseSteps = Enumerate(baseProbe, target, baseActions, baseSnaps);
            Check(baseSteps > 0, "base hint 0x" + target.ToString("X") + " plan");
            Check(baseSnaps[baseSteps] == target, "base hint final 0x" + target.ToString("X"));
            for (int k = 0; k < baseSteps; ++k)
                for (int j = k + 1; j <= baseSteps; ++j)
                    Check(baseSnaps[j] != baseSnaps[k], "repeated base snapshot at 0x" + target.ToString("X"));
        }
        // Every step of the QRQRASE plan can be addressed as a continuation
        // point, which is the snapshot lookup used by the Shift hint feeder.
        SpellPreset p = new SpellPreset();
        int[] a = new int[24];
        int[] s = new int[25];
        int n = Enumerate(p, 0x86599, a, s);
        Check(n == 7, "QRQRASE plan length");
        for (int k = 0; k < n; ++k)
        {
            Check(s[k] != s[n], "prefix " + k + " differs from final");
            for (int j = k + 1; j < n; ++j)
                Check(s[j] != s[k], "no repeated snapshot on canonical path");
        }
        // A queue transition made by a partial manual build cannot be confused
        // with the final target unless it is actually that snapshot.
        Check(s[0] == 0 && s[n] == 0x86599, "QRQRASE start/final snapshots");
        // Pure hint helpers must accept Ice (9) and Steam (10) and produce the
        // same keys a player types with the fps_v3 direct layout.
        Check(V3HintKeys.Pack(new int[] { 512, 512, 16, 16, 32 }) == 0x655aa,
            "strong beam pack (Steam x2 + Lightning x2 + Arcane)");
        Check(V3HintKeys.ForPacked(0x655aa) == "1 B 1 B Q Q E","steam uses B");
        Check(V3HintKeys.ForPacked(0x41118) == "3 R R R B","armor uses B");
        V3HintKeys.InteractOnF=false;
        Check(V3HintKeys.ForPacked(0x655aa) == "1 F 1 F Q Q E",
            "strong beam display keys 1F1FQQE");
        V3HintKeys.InteractOnF=true;
        Check(V3HintKeys.Pack(new int[] { 256, 256, 16, 32, 128 }) == 0x86599,
            "charge pack (Ice x2 + Lightning + Arcane + Shield)");
        Check(V3HintKeys.ForPacked(0x86599) == "1 4 1 4 Q E 3", "charge display keys");
        Check(V3HintKeys.Pack(new int[] { 2, 64 }) == 0x72, "Water+Life pack");
        Check(V3HintKeys.Pack(new int[] { 1024 }) == 0, "unknown element bit rejected");
        Check(V3HintKeys.Pack(new int[] { 3 }) == 0, "multi-bit element rejected");
        Check(V3HintKeys.Pack(new int[] { 1, 1, 1, 1, 1, 1 }) == 0, "six slots rejected");
        Check(V3HintKeys.Pack(null) == 0, "null combo rejected");
        Check(V3HintKeys.ForPacked(0) == null, "empty snapshot rejected");
        // Native Life heals an active shield instead of HP. Both a normal
        // shield and solid stone armor must block the X heal command.
        Check(!V3HintKeys.HealAllowed(true, false), "self shield blocks heal");
        Check(!V3HintKeys.HealAllowed(true, true), "solid self shield blocks heal");
        Check(!V3HintKeys.HealAllowed(false, true), "solid shield alone blocks heal");
        Check(V3HintKeys.HealAllowed(false, false), "no shield allows heal");
        // Tutorial/polymorph gate for the built-in hints uses the same required
        // element mask as native Magick preparation: Ice=Water|Cold, Steam=Water|Fire.
        Check(V3HintKeys.Required(0x655aa) == 58, "strong beam required mask");
        Check(V3HintKeys.Required(0x86599) == 182, "charge required mask");
        Check(V3HintKeys.Required(0x41118) == 137, "armor required mask");
        Check(V3HintKeys.Required(0x77777) == 64, "heal required mask");
        Check(V3HintKeys.Required(0x4) == 8, "Fire required mask");
        Check(V3HintKeys.Required(0) == 0, "empty required mask");
        Console.WriteLine("PASS V3 hint-plan probe: {0} checks", checks);
    }
}
