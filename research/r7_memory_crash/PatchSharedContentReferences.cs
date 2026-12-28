using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Standalone offline integration candidate for original Magicka 1.10.4.2
// SharedContentManager.CommonContentManager.Load<T> reference-count mismatch.
// NEVER run against original game EXE. Input must be an already IL-patched staged EXE;
// output must be a new, distinct file. Apply LAA PE flag after this Cecil rewrite.
internal static class PatchSharedContentReferences
{
    static int Main(string[] args)
    {
        try
        {
            if (args.Length != 2)
                throw new ArgumentException("Usage: PatchSharedContentReferences.exe <Magicka.FPS.staged.exe> <new-output.exe>");
            string source = Path.GetFullPath(args[0]);
            string destination = Path.GetFullPath(args[1]);
            if (!String.Equals(Path.GetFileName(source), "Magicka.FPS.staged.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Input must be a staged Magicka.FPS.staged.exe");
            if (String.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("In-place mutation is prohibited");
            if (File.Exists(destination)) throw new IOException("Output file exists: " + destination);
            if (Path.GetFileName(destination).Equals("Magicka.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Output cannot be named Magicka.exe");

            var initialHash = Sha(source);
            using (var asm = AssemblyDefinition.ReadAssembly(source))
            {
                if (asm.Name.Name != "Magicka" || asm.Name.Version.ToString() != "1.10.4.2" ||
                    asm.MainModule.Architecture != TargetArchitecture.I386)
                    throw new InvalidOperationException("Unexpected Magicka version or I386 target");
                var manager = asm.MainModule.Types.Single(t => t.FullName == "Magicka.SharedContentManager");
                var common = manager.NestedTypes.Single(t => t.Name == "CommonContentManager");
                var method = common.Methods.Single(m => m.Name == "Load" && m.HasGenericParameters && m.Parameters.Count == 1);
                var steps = method.Body.Instructions;
                int found = 0;
                for (int i = 0; i + 8 < steps.Count; ++i)
                {
                    var called = steps[i].Operand as MethodReference;
                    if (steps[i].OpCode != OpCodes.Callvirt || called == null ||
                        called.Name != "Contains" ||
                        !called.DeclaringType.FullName.StartsWith("System.Collections.Generic.List`1<", StringComparison.Ordinal) ||
                        !called.DeclaringType.FullName.Contains("ReferencedAsset"))
                        continue;

                    var branch = steps[i+1];
                    if (branch.OpCode != OpCodes.Brtrue && branch.OpCode != OpCodes.Brtrue_S)
                        throw new InvalidOperationException("Unexpected list Contains branch opcode");
                    // This exact native IL skips a List.Add(referencedAsset) if already present.
                    // The later References++ counts EVERY nested Load, therefore unload's
                    // Dec() must iterate EVERY nested Load as well: keep duplicate entries.
                    var skippedTo = branch.Operand as Instruction;
                    if (skippedTo == null || steps.IndexOf(skippedTo) != i + 9)
                        throw new InvalidOperationException("Unexpected Contains branch target");
                    var addCall = steps[i+8].Operand as MethodReference;
                    if (steps[i+8].OpCode != OpCodes.Callvirt || addCall == null ||
                        addCall.Name != "Add" || addCall.DeclaringType.FullName != called.DeclaringType.FullName)
                        throw new InvalidOperationException("Missing expected Children.Add after Contains");
                    // Replacing brtrue with pop preserves the IL stack (bool consumed),
                    // always falls through to Children.Add, and leaves EVERY other call,
                    // reference count, reader, dispose and game method unchanged.
                    branch.OpCode = OpCodes.Pop;
                    branch.Operand = null;
                    found++;
                }
                if (found != 1) throw new InvalidOperationException("Expected one native reference guard, found " + found);
                asm.Write(destination);
            }
            if (Sha(source) != initialHash) throw new InvalidOperationException("Input SHA256 changed while patching");
            Console.WriteLine("SHARED_CONTENT_REFCOUNT_PATCH_PASS native_contains_guard=1 source_sha256=" + initialHash + " output_sha256=" + Sha(destination));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("SHARED_CONTENT_REFCOUNT_PATCH_FAIL " + ex);
            return 1;
        }
    }

    static string Sha(string file)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }
}
