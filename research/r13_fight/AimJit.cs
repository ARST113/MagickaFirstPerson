// CLR2 offline check. Compile methods without invoking them or loading a scene.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

internal static class AimJit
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
        const string fx="Magicka.GameLogic.Spells.SpellEffects.";
        const string h="MagickaFirstPerson.RuntimeHooks";
        Check(g,fx+"RailGunSpell","CastForce",3);
        Check(g,fx+"RailGunSpell","CastUpdate",3);
        Check(g,fx+"SpraySpell","Execute",2);
        Check(g,fx+"SpraySpell","CastUpdate",3);
        Check(g,fx+"ProjectileSpell","CastUpdate",3);
        Check(g,"Magicka.GameLogic.Entities.Items.Item","Update",2);
        Check(r,h,"AimAllowed",3);
        Check(r,h,"AimEyeHeight",2);
        Check(r,h,"AimBeam",2);
        Check(r,h,"AimSpray",3);
        Check(r,h,"AimSprayArc",8);
        Check(r,h,"AimMissile",7);
        Check(r,h,"AimSpacePistol",4);
        Check(r,h+"+AimMath","Tilt",7);
        Check(r,h+"+AimMath","Slope",3);
        Check(r,h+"+AimMath","Weight",2);
        Check(r,h+"+AimMath","SprayHeight",7);
        Console.WriteLine("PASS 17 CLR2 methods, game entry point not invoked");
    }
}
