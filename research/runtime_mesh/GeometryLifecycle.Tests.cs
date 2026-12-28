using System;
using MagickaFirstPerson;

internal static class GeometryLifecycleTests
{
    private sealed class Resource : IDisposable
    {
        public int Disposals;
        public void Dispose() { Disposals++; }
    }
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }
    public static int Main()
    {
        RenderResourceSlot<Resource> slot = new RenderResourceSlot<Resource>();
        object scene = new object(), device = new object();
        int creates = 0;
        RenderResourceSlot<Resource>.Factory create = delegate { creates++; return new Resource(); };
        Check(slot.Get(scene, device, false, create) == null && creates == 0, "Disabled must not allocate");
        Resource first = slot.Get(scene, device, true, create);
        Check(first != null && slot.Get(scene, device, true, create) == first && creates == 1,
            "One resource per scene/device");
        Resource second = slot.Get(new object(), device, true, create);
        Check(first.Disposals == 1 && second != first, "Scene change must release owned resource");
        Resource third = slot.Get(scene, new object(), true, create);
        Check(second.Disposals == 1, "Device change must release old buffers");
        Check(slot.Get(scene, device, false, create) == null && third.Disposals == 1,
            "FPS off/cutscene/menu must release resource");
        slot.Clear();
        Check(third.Disposals == 1, "Clear must be idempotent");
        int failures = 0;
        RenderResourceSlot<Resource>.Factory fail = delegate { failures++; throw new Exception("allocation failed"); };
        try { slot.Get(scene, device, true, fail); } catch (Exception) { }
        Check(slot.Get(scene, device, true, fail) == null && failures == 1, "Do not retry allocation every frame");
        slot.Clear();
        Check(slot.Get(scene, device, true, create) != null, "Explicit reset permits recovery");
        slot.Clear();
        Console.WriteLine("PASS geometry lifecycle: gating, reuse, scene/device switch, release, failure recovery");
        return 0;
    }
}
