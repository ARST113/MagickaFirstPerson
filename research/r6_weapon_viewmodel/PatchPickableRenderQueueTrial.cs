// OFFLINE RESEARCH ONLY: validate and patch a copy of native Magicka.exe.
// Never use this probe output as a deployed game executable.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

internal static class PatchPickableRenderQueueTrial
{
    private const string PristineHash =
        "D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3";
    private const string Pickable = "Magicka.GameLogic.Entities.Items.Pickable";
    private const string Gate = "FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate";

    private static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }

    private static MethodDefinition Method(AssemblyDefinition assembly,
        string typeName, string methodName, int parameters)
    {
        TypeDefinition type = assembly.MainModule.GetType(typeName);
        if (type == null)
            throw new InvalidOperationException("Missing type: " + typeName);
        var methods = type.Methods.Where(m =>
            m.Name == methodName && m.Parameters.Count == parameters).ToList();
        if (methods.Count != 1)
            throw new InvalidOperationException("Expected one method: " +
                typeName + "::" + methodName + ", found " + methods.Count);
        return methods[0];
    }

    private static bool IsSceneQueue(Instruction instruction)
    {
        MethodReference method = instruction.Operand as MethodReference;
        return method != null && method.DeclaringType.FullName == "PolygonHead.Scene" &&
            (method.Name == "AddRenderableObject" ||
             method.Name == "AddRenderableAdditiveObject");
    }

    private static void VerifyNative(AssemblyDefinition assembly)
    {
        MethodDefinition pickable = Method(assembly, Pickable, "Update", 2);
        if (!pickable.HasBody || pickable.Body.Instructions.Count(IsSceneQueue) != 2 ||
            pickable.Body.Instructions.Count(i =>
            {
                MethodReference method = i.Operand as MethodReference;
                return method != null && method.DeclaringType.FullName == "PolygonHead.Scene" &&
                    method.Name == "AddRenderableObject";
            }) != 1)
            throw new InvalidOperationException("Native Pickable.Update queue topology changed");
        MethodDefinition item = Method(assembly,
            "Magicka.GameLogic.Entities.Items.Item", "Update", 2);
        if (item.Body.Instructions.Count(i =>
            {
                MethodReference method = i.Operand as MethodReference;
                return method != null && method.DeclaringType.FullName == Pickable &&
                    method.Name == "Update";
            }) != 1)
            throw new InvalidOperationException("Item.Update no longer calls base Pickable.Update");
        Console.WriteLine("NATIVE PASS: Pickable.Update 1 mesh + 1 highlight enqueue; Item.Update calls base once");
    }

    private static void Patch(AssemblyDefinition assembly, MethodReference gate)
    {
        MethodDefinition method = Method(assembly, Pickable, "Update", 2);
        method.Body.SimplifyMacros();
        var calls = method.Body.Instructions.Where(IsSceneQueue).ToList();
        if (calls.Count != 2)
            throw new InvalidOperationException("Expected 2 Pickable enqueue calls");
        var il = method.Body.GetILProcessor();
        foreach (Instruction call in calls)
        {
            // Stack at original call = Scene, DataChannel, RenderData.
            // Evaluate gate without touching these three arguments.
            Instruction after = call.Next;
            il.InsertBefore(call, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(call, il.Create(OpCodes.Call, gate));
            il.InsertBefore(call, il.Create(OpCodes.Brfalse, call));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Br, after));
        }
        method.Body.OptimizeMacros();
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 3)
                throw new ArgumentException("Usage: tool pristine-Magicka.exe gate.dll new-probe.exe");
            string originalPath = Path.GetFullPath(args[0]);
            string gatePath = Path.GetFullPath(args[1]);
            string output = Path.GetFullPath(args[2]);
            if (File.Exists(output) || originalPath == output || gatePath == output)
                throw new InvalidOperationException("Output must be a NEW file");
            if (Hash(originalPath) != PristineHash)
                throw new InvalidOperationException("Input is not pinned pristine 1.10.4.2: " +
                    Hash(originalPath));
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(originalPath));
            resolver.AddSearchDirectory(Path.GetDirectoryName(gatePath));
            using (AssemblyDefinition native = AssemblyDefinition.ReadAssembly(originalPath,
                new ReaderParameters { InMemory = true, AssemblyResolver = resolver }))
            using (AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(gatePath,
                new ReaderParameters { InMemory = true, AssemblyResolver = resolver }))
            {
                VerifyNative(native);
                MethodDefinition method = Method(mod, Gate, "SuppressWorldMesh", 1);
                if (!method.IsStatic || method.ReturnType.FullName != "System.Boolean" ||
                    method.Parameters[0].ParameterType.FullName != "System.Object")
                    throw new InvalidOperationException("Wrong gate method signature");
                MethodReference imported = native.MainModule.ImportReference(method);
                Patch(native, imported);
                native.Write(output);
            }
            using (AssemblyDefinition verified = AssemblyDefinition.ReadAssembly(output))
            {
                MethodDefinition updated = Method(verified, Pickable, "Update", 2);
                int gates = updated.Body.Instructions.Count(i =>
                {
                    MethodReference method = i.Operand as MethodReference;
                    return method != null && method.DeclaringType.FullName == Gate &&
                        method.Name == "SuppressWorldMesh";
                });
                if (gates != 2 || updated.Body.Instructions.Count(IsSceneQueue) != 2)
                    throw new InvalidOperationException("Patched binary failed gate/count verification");
                Console.WriteLine("PATCH PASS: 2 gate calls verified; native queue calls retained");
                Console.WriteLine("PROBE_SHA256=" + Hash(output));
                Console.WriteLine("PROBE_PATH=" + output);
            }
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL CLOSED: " + error);
            return 1;
        }
    }
}
