using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

internal static class JitGeometryHook
{
    public static int Main(string[] args)
    {
        string staged = Path.GetFullPath(args[0]);
        string game = Path.GetFullPath(args[1]);
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs eventArgs)
        {
            string name = new AssemblyName(eventArgs.Name).Name;
            foreach (string folder in new string[] { Path.GetDirectoryName(staged), game })
                foreach (string extension in new string[] { ".dll", ".exe" })
                {
                    string path = Path.Combine(folder, name + extension);
                    if (File.Exists(path)) return Assembly.LoadFrom(path);
                }
            return null;
        };
        Assembly assembly = Assembly.LoadFrom(staged);
        MethodInfo draw = assembly.GetType("Magicka.Game").GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic);
        RuntimeHelpers.PrepareMethod(draw.MethodHandle);
        MethodInfo beam = assembly.GetType("Magicka.GameLogic.Spells.Railgun").GetMethod("Update",
            BindingFlags.Instance | BindingFlags.Public);
        RuntimeHelpers.PrepareMethod(beam.MethodHandle);
        Assembly runtime = Assembly.LoadFrom(Path.Combine(Path.GetDirectoryName(staged), "MagickaFirstPerson.dll"));
        foreach (string type in new string[] { "RuntimeHooks", "LevelGeometryOverlay" })
        {
            Type target = runtime.GetType("MagickaFirstPerson." + type);
            string methodName = type == "RuntimeHooks" ? "BeforeSceneRender" : "BeforeRender";
            MethodInfo hook = target.GetMethod(methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            RuntimeHelpers.PrepareMethod(hook.MethodHandle);
        }
        Type jump = runtime.GetType("MagickaFirstPerson.FirstPersonJumpState", false);
        if (jump != null)
        {
            RuntimeHelpers.RunClassConstructor(jump.TypeHandle);
            foreach (string methodName in new string[] { "OnEnter", "Update" })
                RuntimeHelpers.PrepareMethod(jump.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public).MethodHandle);
            if (jump.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public).GetValue(null, null) == null)
                throw new InvalidOperationException("Missing FPS jump state instance");
            Console.WriteLine("PASS CLR2 FPS jump state: native CharacterBody bindings and OnEnter/Update JIT; no game/device initialized");
        }
        Console.WriteLine("PASS CLR2 JIT: patched Game.Draw, Railgun.Update and geometry hooks; no game/device initialized");
        return 0;
    }
}
