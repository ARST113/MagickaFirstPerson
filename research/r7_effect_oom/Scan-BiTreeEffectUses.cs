// Read-only Mono.Cecil cross-assembly symbol scan; requires no game runtime.
using System;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class ScanBiTreeEffectUses
{
    static void Scan(TypeDefinition type)
    {
        foreach (var method in type.Methods)
        {
            if (!method.HasBody) continue;
            foreach (var ins in method.Body.Instructions)
            {
                var mr = ins.Operand as MemberReference;
                if (mr == null || mr.DeclaringType == null) continue;
                var d = mr.DeclaringType.FullName;
                bool isTree = d == "PolygonHead.Models.BiTreeRootNode";
                bool isModel = d == "PolygonHead.Models.BiTreeModel";
                if ((isTree && (mr.Name == "get_Effect" || mr.Name == "mEffect" || mr.Name == "get_Trees")) ||
                    (isModel && mr.Name == "get_Trees"))
                    Console.WriteLine("{0} | {1} | {2} {3}", method.FullName, mr.FullName, ins.OpCode, ins.Offset);
            }
        }
        foreach (var nested in type.NestedTypes) Scan(nested);
    }
    static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        foreach (var file in args)
        {
            Console.WriteLine("===== " + file + " =====");
            using (var asm = AssemblyDefinition.ReadAssembly(file))
                foreach (var type in asm.MainModule.Types) Scan(type);
        }
        return 0;
    }
}
