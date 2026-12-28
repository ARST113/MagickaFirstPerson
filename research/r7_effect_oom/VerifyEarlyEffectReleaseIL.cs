// Independent offline structural proof against original and patched PolygonHead.
// No game, shaders, graphics device or side effects. Mono.Cecil 0.11.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class VerifyEarlyEffectReleaseIL
{
    static void Require(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    static bool IsCall(Instruction i, string type, string name)
    {
        var m = i.Operand as MethodReference;
        return m != null && m.DeclaringType.FullName == type && m.Name == name;
    }
    static void CheckExternalCallers(TypeDefinition type)
    {
        foreach (var m in type.Methods)
        {
            if (!m.HasBody) continue;
            foreach (var i in m.Body.Instructions)
            {
                if (!IsCall(i, "PolygonHead.Models.BiTreeRootNode", "get_Effect")) continue;
                bool allowed = type.FullName == "PolygonHead.Models.BiTreeModel/RenderData" && m.Name == ".ctor";
                allowed |= type.FullName == "PolygonHead.Models.BiTreeModel" && (m.Name == "Dispose" || m.Name == "Read");
                Require(allowed, "Unmodeled external user of Root.Effect: " + m.FullName);
            }
        }
        foreach (var nested in type.NestedTypes) CheckExternalCallers(nested);
    }
    static void CheckMaterial(TypeDefinition type)
    {
        Require(type.IsValueType && type.Fields.All(f => !f.FieldType.FullName.EndsWith("Effect") &&
            !f.FieldType.FullName.Contains("EffectParameter")),
            "Material snapshot stores an effect wrapper instead of copied fields: " + type.FullName);
        var fetch = type.Methods.Single(m => m.Name == "FetchFromEffect");
        Require(fetch.HasBody && fetch.Body.Instructions.Any(i => i.OpCode == OpCodes.Stfld),
            "Missing material copy semantics: " + type.FullName);
    }
    static void Main(string[] args)
    {
        if (args.Length != 3) throw new ArgumentException("Usage: VerifyEarlyEffectReleaseIL <source PolygonHead> <candidate PolygonHead> <original Magicka.exe>");
        using (var a = AssemblyDefinition.ReadAssembly(args[0]))
        using (var b = AssemblyDefinition.ReadAssembly(args[1]))
        using (var magicka = AssemblyDefinition.ReadAssembly(args[2]))
        {
            foreach (var asm in new [] { a, b, magicka })
                foreach (var type in asm.MainModule.Types) CheckExternalCallers(type);
            var model = b.MainModule.Types.Single(t => t.FullName == "PolygonHead.Models.BiTreeModel");
            var read = model.Methods.Single(m => m.Name == "Read" && m.IsStatic);
            var ops = read.Body.Instructions.ToArray();
            int rootIndex = Array.FindIndex(ops, i => IsCall(i, "PolygonHead.Models.BiTreeRootNode", ".ctor"));
            int[] snapshots = ops.Select((ins, i) => new { ins, i })
                .Where(x => IsCall(x.ins, "PolygonHead.Models.BiTreeModel/RenderData", ".ctor"))
                .Select(x => x.i).ToArray();
            int disposed = Array.FindIndex(ops, i => IsCall(i, "Microsoft.Xna.Framework.Graphics.Effect", "Dispose"));
            Require(rootIndex >= 0 && snapshots.Length == 3 && disposed > snapshots[2] &&
                snapshots[0] > rootIndex && snapshots[0] < snapshots[1] && snapshots[1] < snapshots[2],
                "One root must be followed by three snapshots, then native Effect.Dispose");
            Require(ops.Count(i => IsCall(i,"Microsoft.Xna.Framework.Graphics.Effect","Dispose")) == 1,
                "Exactly one explicit Effect.Dispose in read loop");
            Require(read.Body.ExceptionHandlers.Count == 1, "Expected one exception-safe finally handler");
            var handler = read.Body.ExceptionHandlers[0];
            Require(handler.HandlerType == ExceptionHandlerType.Finally &&
                Array.IndexOf(ops, handler.TryStart) == snapshots[0] - 9 &&
                Array.IndexOf(ops, handler.TryEnd) < disposed &&
                Array.IndexOf(ops, handler.HandlerEnd) > disposed &&
                Array.IndexOf(ops, handler.HandlerStart) < disposed &&
                ops.Any(i => i.OpCode == OpCodes.Endfinally),
                "Finally must wrap all three snapshot constructors and release the clone");
            Require(ops.Any(i => i.OpCode == OpCodes.Blt && (Instruction)i.Operand == ops[rootIndex - 5]),
                "Root-reading loop target unexpectedly changed");

            var dispose = model.Methods.Single(m => m.Name == "Dispose" && m.Parameters.Count == 0);
            Require(dispose.Body.Instructions.Any(i => IsCall(i,"Microsoft.Xna.Framework.Graphics.Effect","get_IsDisposed")),
                "BiTreeModel.Dispose must guard already-disposed root Effect");
            CheckMaterial(b.MainModule.Types.Single(t => t.FullName == "PolygonHead.Effects.RenderDeferredMaterial"));
            CheckMaterial(b.MainModule.Types.Single(t => t.FullName == "PolygonHead.Effects.AdditiveMaterial"));
            Console.WriteLine("EARLY_EFFECT_RELEASE_STATIC_PROOF_PASS: 3 snapshots/root, guarded-effect disposal in finally, no unmodeled Root.Effect callers, copied material fields");
        }
    }
}
