// CLR2 offline check. Compile methods without invoking them or loading a scene.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

internal static class OutlineJit
{
    static void Check(Assembly a,string name,string method,int count)
    {
        Type t=a.GetType(name,true);
        MethodInfo found=null;
        foreach(MethodInfo m in t.GetMethods(BindingFlags.Instance|BindingFlags.Static|
            BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
        {
            if(m.Name!=method || m.GetParameters().Length!=count) continue;
            if(found!=null) throw new Exception("Ambiguous " + name + "." + method);
            found=m;
        }
        if(found==null) throw new MissingMethodException(name,method);
        RuntimeHelpers.PrepareMethod(found.MethodHandle);
        Console.WriteLine("JIT {0}.{1}",t.Name,method);
    }

    public static void Main(string[] args)
    {
        string candidate=Path.GetFullPath(args[0]);
        string work=Path.GetDirectoryName(candidate), game=Path.GetFullPath(args[1]);
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs evt) {
            string key=new AssemblyName(evt.Name).Name;
            if(key=="Magicka") return Assembly.LoadFrom(candidate);
            foreach(string path in new string[] {work,game})
            {
                string dll=Path.Combine(path,key+".dll");
                if(File.Exists(dll)) return Assembly.LoadFrom(dll);
            }
            return null;
        };
        Assembly g=Assembly.LoadFrom(candidate);
        Assembly r=Assembly.LoadFrom(Path.Combine(work,"MagickaFirstPerson.dll"));
        Check(g,"Magicka.GameLogic.Entities.Avatar","Update",2);
        Check(r,"MagickaFirstPerson.RuntimeHooks","HideThirdPersonBody",1);
        Console.WriteLine("PASS CLR2 JIT for Avatar.Update and HideThirdPersonBody");
    }
}
