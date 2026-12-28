// Offline CLR2 JIT verifier. Does not instantiate Game, GraphicsDevice, Scene or shaders.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

internal static class JitEarlyEffectRelease
{
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 2) return 2;
            string candidate = Path.GetFullPath(args[0]);
            string game = Path.GetFullPath(args[1]);
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs e)
            {
                string name = new AssemblyName(e.Name).Name;
                foreach (string folder in new string[] { Path.GetDirectoryName(candidate), game })
                    foreach (string extension in new string[] { ".dll", ".exe" })
                    {
                        string path = Path.Combine(folder, name + extension);
                        if (File.Exists(path)) return Assembly.LoadFrom(path);
                    }
                return null;
            };
            Assembly a = Assembly.LoadFrom(candidate);
            if (a.GetName().Name != "PolygonHead") throw new InvalidOperationException("Not PolygonHead");
            Type model = a.GetType("PolygonHead.Models.BiTreeModel", true);
            Type renderData = model.GetNestedType("RenderData", BindingFlags.Public | BindingFlags.NonPublic);
            if (renderData == null) throw new InvalidOperationException("Missing nested RenderData");
            MethodInfo read = model.GetMethod("Read", BindingFlags.Static | BindingFlags.Public);
            if (read == null) throw new InvalidOperationException("Missing BiTreeModel.Read");
            RuntimeHelpers.PrepareMethod(read.MethodHandle);
            ConstructorInfo snapshot = renderData.GetConstructor(BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic, null, new Type[] { a.GetType("PolygonHead.Models.BiTreeRootNode") }, null);
            if (snapshot == null) throw new InvalidOperationException("Missing RenderData constructor");
            RuntimeHelpers.PrepareMethod(snapshot.MethodHandle);
            Console.WriteLine("BI_TREE_EARLY_EFFECT_RELEASE_CLR2_JIT_PASS; no game or device launched");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
