// Isolated Mono.Cecil experiment. NEVER edits original game, active stage or an input file.
// Reorders BiTreeModel.Read so each root's 3 RenderData material snapshots are built
// immediately, then releases the now-unneeded D3DX effect clone BEFORE reading next root.
// Full-game behavior still requires live QA; this utility is not an auto-deployment tool.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class PatchEarlyEffectRelease
{
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    private static string Digest(string p)
    {
        using (var s = File.OpenRead(p))
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(s)).Replace("-", "");
    }
    private static MethodReference CallAt(Instruction i, string method)
    {
        var m = i.Operand as MethodReference;
        Require(m != null && m.Name == method, "Unexpected source IL method at " + i.Offset);
        return m;
    }
    private static void Emit(ILProcessor il, OpCode op) { il.Append(Instruction.Create(op)); }
    private static void Emit(ILProcessor il, OpCode op, MethodReference method) { il.Append(Instruction.Create(op, method)); }
    private static void Emit(ILProcessor il, OpCode op, FieldReference field) { il.Append(Instruction.Create(op, field)); }
    private static void Emit(ILProcessor il, OpCode op, TypeReference type) { il.Append(Instruction.Create(op, type)); }

    private static int Main(string[] args)
    {
        try
        {
            Require(args.Length == 2, "Usage: PatchEarlyEffectRelease <staged PolygonHead DLL> <new output candidate DLL>");
            var input = Path.GetFullPath(args[0]);
            var output = Path.GetFullPath(args[1]);
            Require(Path.GetFileName(input).Equals("PolygonHead.FPS.staged.dll", StringComparison.OrdinalIgnoreCase),
                "Only staged PolygonHead.FPS.staged.dll is accepted");
            Require(!String.Equals(input, output, StringComparison.OrdinalIgnoreCase), "In-place editing prohibited");
            Require(!Path.GetFileName(output).Equals("PolygonHead.dll", StringComparison.OrdinalIgnoreCase),
                "Output must not be named PolygonHead.dll");
            Require(!File.Exists(output), "Output already exists");

            var hash = Digest(input);
            using (var a = AssemblyDefinition.ReadAssembly(input))
            {
                Require(a.Name.Name == "PolygonHead" && a.MainModule.Architecture == TargetArchitecture.I386,
                    "Unexpected assembly identity/architecture");
                var model = a.MainModule.Types.Single(t => t.FullName == "PolygonHead.Models.BiTreeModel");
                var root = a.MainModule.Types.Single(t => t.FullName == "PolygonHead.Models.BiTreeRootNode");
                var renderData = model.NestedTypes.Single(t => t.Name == "RenderData");
                var read = model.Methods.Single(m => m.Name == "Read" && m.IsStatic && m.Parameters.Count == 1);
                var disposeMethod = model.Methods.Single(m => m.Name == "Dispose" && m.Parameters.Count == 0);
                var original = read.Body.Instructions.ToArray();
                Require(original.Length == 84 && original[0].OpCode == OpCodes.Newobj &&
                    original[17].OpCode == OpCodes.Stfld && original[26].OpCode == OpCodes.Newobj &&
                    original[37].OpCode == OpCodes.Newarr && original[38].OpCode == OpCodes.Stfld &&
                    original[49].OpCode == OpCodes.Newarr && original[63].OpCode == OpCodes.Newobj &&
                    original[83].OpCode == OpCodes.Ret, "Source Read IL differs from verified 84-instruction template");
                Require(read.Body.Variables.Count == 6 && read.Body.ExceptionHandlers.Count == 0,
                    "Unexpected source locals or exception handlers");
                var modelTrees = (FieldReference)original[17].Operand;
                var modelData = (FieldReference)original[38].Operand;
                var rootCtor = CallAt(original[26], ".ctor");
                var dataCtor = CallAt(original[63], ".ctor");
                Require(rootCtor.DeclaringType.FullName == root.FullName && dataCtor.DeclaringType.FullName == renderData.FullName,
                    "Unexpected root/material constructor");
                var effectGetter = root.Methods.Single(m => m.Name == "get_Effect" && m.Parameters.Count == 0);
                var effectDispose = disposeMethod.Body.Instructions
                    .Select(i => i.Operand as MethodReference)
                    .Single(m => m != null && m.Name == "Dispose" &&
                        m.DeclaringType.FullName == "Microsoft.Xna.Framework.Graphics.Effect");
                var modelCtor = (MethodReference)original[0].Operand;
                Require(modelCtor.DeclaringType.FullName == model.FullName, "Unexpected BiTreeModel constructor");

                // The first 18 instructions are the source-pinned GameScene service-provider
                // lookup, ReadInt32 root count and mBiTrees array allocation; no branches.
                read.Body.Instructions.Clear();
                var il = read.Body.GetILProcessor();
                for (int i = 0; i < 18; i++) il.Append(original[i]);

                // Three material-render channels are stored as three arrays of root count.
                Emit(il, OpCodes.Ldloc_0);
                Emit(il, OpCodes.Ldc_I4_3);
                Emit(il, OpCodes.Newarr, ((ArrayType)modelData.FieldType).ElementType);
                Emit(il, OpCodes.Stfld, modelData);
                for (int j = 0; j < 3; ++j)
                {
                    Emit(il, OpCodes.Ldloc_0);
                    Emit(il, OpCodes.Ldfld, modelData);
                    Emit(il, j == 0 ? OpCodes.Ldc_I4_0 : (j == 1 ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_2));
                    Emit(il, OpCodes.Ldloc_2);
                    Emit(il, OpCodes.Newarr, renderData);
                    Emit(il, OpCodes.Stelem_Ref);
                }

                Emit(il, OpCodes.Ldc_I4_0);
                Emit(il, OpCodes.Stloc_3);
                var loopStart = Instruction.Create(OpCodes.Ldloc_0);
                var loopCheck = Instruction.Create(OpCodes.Ldloc_3);
                il.Append(Instruction.Create(OpCodes.Br, loopCheck));
                il.Append(loopStart);

                // mBiTrees[i] = new BiTreeRootNode(iInput, graphicsDevice);
                Emit(il, OpCodes.Ldfld, modelTrees);
                Emit(il, OpCodes.Ldloc_3);
                Emit(il, OpCodes.Ldarg_0);
                Emit(il, OpCodes.Ldloc_1);
                Emit(il, OpCodes.Newobj, rootCtor);
                Emit(il, OpCodes.Stelem_Ref);

                // Material snapshots previously occurred AFTER all 120+ effect clones;
                // construct the same 3 independent RenderData objects immediately.
                // A finally block releases the already-constructed native effect even if
                // one of those material snapshot constructors fails (e.g. OOM).
                var tryStart = Instruction.Create(OpCodes.Ldloc_0);
                for (int j = 0; j < 3; ++j)
                {
                    if (j == 0) il.Append(tryStart);
                    else Emit(il, OpCodes.Ldloc_0);
                    Emit(il, OpCodes.Ldfld, modelData);
                    Emit(il, j == 0 ? OpCodes.Ldc_I4_0 : (j == 1 ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_2));
                    Emit(il, OpCodes.Ldelem_Ref);
                    Emit(il, OpCodes.Ldloc_3);
                    Emit(il, OpCodes.Ldloc_0);
                    Emit(il, OpCodes.Ldfld, modelTrees);
                    Emit(il, OpCodes.Ldloc_3);
                    Emit(il, OpCodes.Ldelem_Ref);
                    Emit(il, OpCodes.Newobj, dataCtor);
                    Emit(il, OpCodes.Stelem_Ref);
                }

                // All known accesses to Root.Effect are in RenderData::.ctor and Dispose.
                // Each RenderData now owns managed material snapshots, Draw uses the shared
                // RenderManager effect, and native Dispose() is idempotent on scene unload.
                var afterFinally = Instruction.Create(OpCodes.Ldloc_3);
                il.Append(Instruction.Create(OpCodes.Leave, afterFinally));
                var finallyStart = Instruction.Create(OpCodes.Ldloc_0);
                il.Append(finallyStart);
                Emit(il, OpCodes.Ldfld, modelTrees);
                Emit(il, OpCodes.Ldloc_3);
                Emit(il, OpCodes.Ldelem_Ref);
                Emit(il, OpCodes.Callvirt, effectGetter);
                Emit(il, OpCodes.Callvirt, effectDispose);
                Emit(il, OpCodes.Endfinally);

                read.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Finally) {
                    TryStart = tryStart,
                    TryEnd = finallyStart,
                    HandlerStart = finallyStart,
                    HandlerEnd = afterFinally
                });

                il.Append(afterFinally);
                Emit(il, OpCodes.Ldc_I4_1);
                Emit(il, OpCodes.Add);
                Emit(il, OpCodes.Stloc_3);
                il.Append(loopCheck);
                Emit(il, OpCodes.Ldloc_2);
                il.Append(Instruction.Create(OpCodes.Blt, loopStart));
                Emit(il, OpCodes.Ldloc_0);
                Emit(il, OpCodes.Ret);
                read.Body.MaxStackSize = 16;
                a.Write(output);
            }
            Require(Digest(input) == hash, "Input changed while patching");
            Console.WriteLine("BI_TREE_EARLY_EFFECT_RELEASE_CANDIDATE_PASS input_sha256=" + hash + " output_sha256=" + Digest(output));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("BI_TREE_EARLY_EFFECT_RELEASE_CANDIDATE_FAIL " + ex);
            return 1;
        }
    }
}
