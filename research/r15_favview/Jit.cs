using System;
using System.Reflection;
using System.Runtime.CompilerServices;
internal static class FavoriteJit
{
    static int Main()
    {
        try {
            Assembly asm=Assembly.LoadFrom("FavoriteCheck.dll");
            Type t=asm.GetType("MagickaFirstPerson.FavoriteView",true);
            MethodInfo[] methods=t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            foreach (MethodInfo method in methods) RuntimeHelpers.PrepareMethod(method.MethodHandle);
            Console.WriteLine("OK CLR "+Environment.Version+" "+(IntPtr.Size*8)+" bit, "+methods.Length+" methods prepared");
            return 0;
        } catch(Exception ex) { Console.WriteLine(ex.ToString()); return 1; }
    }
}
