using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class InspectSharedRefs
{
    public static int Main(string[] args)
    {
        if (args.Length != 1) return 2;
        using (var a = AssemblyDefinition.ReadAssembly(args[0]))
        {
            var parent = a.MainModule.Types.Single(t => t.FullName == "Magicka.SharedContentManager");
            var common = parent.NestedTypes.Single(t => t.Name == "CommonContentManager");
            var method = common.Methods.Single(m => m.Name == "Load" && m.HasGenericParameters);
            var il = method.Body.Instructions;
            for (int i = 0; i < il.Count; i++)
            {
                var methodCall = il[i].Operand as MethodReference;
                if (methodCall == null || methodCall.Name != "Contains" ||
                    !methodCall.DeclaringType.FullName.Contains("System.Collections.Generic.List")) continue;
                Console.WriteLine("COMMON_LOAD_IL=" + method.FullName);
                for (int j = Math.Max(0,i - 9); j <= Math.Min(il.Count - 1, i + 19); j++)
                    Console.WriteLine("[{0}] {1} {2}", j, il[j].OpCode, il[j].Operand ?? "");
            }
        }
        return 0;
    }
}
