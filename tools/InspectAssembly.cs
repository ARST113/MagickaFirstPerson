using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class InspectAssembly
{
    private static IEnumerable<TypeDefinition> AllTypes(IEnumerable<TypeDefinition> types)
    {
        foreach (var type in types)
        {
            yield return type;
            foreach (var child in AllTypes(type.NestedTypes))
                yield return child;
        }
    }

    public static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: InspectAssembly.exe <assembly> <typeFilter> [methodFilter] [--il]");
            return 2;
        }

        var assembly = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { ReadSymbols = false });
        var typeFilter = args[1];
        var methodFilter = args.Length >= 3 && args[2] != "--il" ? args[2] : null;
        var il = args.Any(a => a == "--il");
        foreach (var type in AllTypes(assembly.MainModule.Types))
        {
            if (type.FullName.IndexOf(typeFilter, StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            Console.WriteLine("TYPE " + type.FullName + " BASE " + (type.BaseType == null ? "<none>" : type.BaseType.FullName));
            if (methodFilter == null)
            {
                foreach (var field in type.Fields)
                    Console.WriteLine(" FIELD " + field.Attributes + " " + field.FieldType.FullName + " " + field.Name);
                foreach (var property in type.Properties)
                    Console.WriteLine(" PROPERTY " + property.PropertyType.FullName + " " + property.Name);
            }

            foreach (var method in type.Methods)
            {
                if (methodFilter != null && method.Name.IndexOf(methodFilter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                Console.WriteLine(" METHOD " + method.Attributes + " " + method.FullName);
                if (!il || !method.HasBody)
                    continue;
                foreach (var instruction in method.Body.Instructions)
                    Console.WriteLine("   IL_" + instruction.Offset.ToString("X4") + ": " + instruction.OpCode + " " + instruction.Operand);
                foreach (var handler in method.Body.ExceptionHandlers)
                    Console.WriteLine("   EXCEPTION " + handler.HandlerType + " " + handler.TryStart + " => " + handler.HandlerStart);
            }
        }
        return 0;
    }
}
