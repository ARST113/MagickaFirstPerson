using System;
using System.Linq;
using Mono.Cecil;

internal static class DumpBiTreeReadIL
{
    static int Main(string[] args)
    {
        if (args.Length != 1) return 2;
        using (var asm = AssemblyDefinition.ReadAssembly(args[0]))
        {
            var type = asm.MainModule.Types.Single(t => t.FullName == "PolygonHead.Models.BiTreeModel");
            var read = type.Methods.Single(m => m.Name == "Read" && m.IsStatic);
            Console.WriteLine("METHOD " + read.FullName);
            foreach (var v in read.Body.Variables) Console.WriteLine("LOCAL " + v.Index + " " + v.VariableType.FullName);
            int i = 0;
            foreach (var step in read.Body.Instructions)
                Console.WriteLine("[{0}] {1} {2}", i++, step.OpCode, step.Operand ?? "");
        }
        return 0;
    }
}
