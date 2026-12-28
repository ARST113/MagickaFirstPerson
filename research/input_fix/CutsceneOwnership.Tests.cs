using System;
using System.Reflection;
using MagickaFirstPerson;

internal static class CutsceneOwnershipTests
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception("Cutscene ownership: " + detail);
    }

    public static int Main()
    {
        int checkedCases = 0;
        for (int mask = 0; mask < 32; mask++)
        {
            bool cutscene = (mask & 1) != 0;
            bool enabled = (mask & 2) != 0;
            bool remapped = (mask & 4) != 0;
            bool alive = (mask & 8) != 0;
            bool matching = (mask & 16) != 0;
            bool preserve = RuntimeHooks.ShouldPreserveCutsceneView(cutscene,
                enabled, remapped, alive, matching);
            Check(preserve == (mask == 31), "incorrect ownership condition " + mask);
            checkedCases++;
        }

        // A unit-tested predicate is insufficient if the actual pre-input
        // hook stops calling it. Require the compiled callback to invoke it.
        MethodInfo callback = typeof(RuntimeHooks).GetMethod("BeforeInput");
        MethodInfo guard = typeof(RuntimeHooks).GetMethod("ShouldPreserveCutsceneView",
            BindingFlags.NonPublic | BindingFlags.Static);
        Check(callback != null && guard != null, "hook or guard missing");
        byte[] il = callback.GetMethodBody().GetILAsByteArray();
        byte[] token = BitConverter.GetBytes(guard.MetadataToken);
        bool referenced = false;
        for (int i = 0; i + 4 < il.Length; i++)
        {
            // 0x28 = call, followed by the target method's metadata token.
            if (il[i] == 0x28 && il[i+1] == token[0] && il[i+2] == token[1] &&
                il[i+3] == token[2] && il[i+4] == token[3]) referenced = true;
        }
        Check(referenced, "BeforeInput must call the cutscene preservation guard");
        Console.WriteLine("PASS cutscene ownership: 32 policy cases and compiled hook linkage");
        return 0;
    }
}
