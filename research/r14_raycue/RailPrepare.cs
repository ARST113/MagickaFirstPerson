using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
internal class RailPrepare {
    static int Main(string[] args) {
        try {
            Assembly a=Assembly.LoadFrom(args[0]);
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs e) {return e.Name==a.FullName?a:null;};
            Type t=a.GetType("Magicka.GameLogic.Spells.Railgun",true);
            MethodInfo m=t.GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
            if(m.GetMethodBody().ExceptionHandlingClauses.Count!=1)throw new Exception("missing cleanup");
            RuntimeHelpers.PrepareMethod(m.MethodHandle);
            Console.WriteLine("PASS CLR2 Railgun.Update JIT validation, no invocation");
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
