// Offline-only Cecil adapter for the already integrated R7 refcount candidate.
// Input untouched; output MUST be a nonexistent file under the NEW research stage.
// Only Magicka.Game.Draw gains 2 IL instructions; all native item world queues
// and the SharedContentManager refcount fix remain from the input R7 stage.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

internal static class PatchR7NativeDrawOnly
{
    private const string ExpectedRefcountR7 =
        "3693DE59F923C411E5598D9C41E9F079E0BBDD011A3BF2138A24098E1335C018";
    private const string OriginalVanilla =
        "D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3";
    private static string Hash(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream file = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static MethodDefinition Find(AssemblyDefinition assembly,
        string typeName, string methodName, int parameters)
    {
        TypeDefinition type = assembly.MainModule.GetType(typeName);
        Require(type != null, "Missing type " + typeName);
        MethodDefinition[] methods = type.Methods.Where(m =>
            m.Name == methodName && m.Parameters.Count == parameters).ToArray();
        Require(methods.Length == 1, "Expected exactly one method " + typeName + "." + methodName);
        return methods[0];
    }

    private static bool Calls(Instruction instruction, string typeName, string methodName)
    {
        MethodReference method = instruction.Operand as MethodReference;
        return method != null && method.Name == methodName &&
            method.DeclaringType.FullName == typeName;
    }

    private static string Semantic(MethodDefinition method)
    {
        if (!method.HasBody) return "NO_BODY";
        // This validator intentionally compares every non-Game.Draw native
        // method by its original Cecil instruction/opcode sequence, including
        // branch operands as target instruction index rather than byte offset.
        var instructions = method.Body.Instructions;
        return String.Join(";", instructions.Select(i =>
        {
            Instruction target = i.Operand as Instruction;
            if (target != null)
                return i.OpCode.Code + ":" + instructions.IndexOf(target);
            Instruction[] targets = i.Operand as Instruction[];
            if (targets != null)
                return i.OpCode.Code + ":" +
                    String.Join(",", targets.Select(t => instructions.IndexOf(t).ToString()).ToArray());
            return i.OpCode.Code + ":" +
                (i.Operand == null ? "" : i.Operand.ToString());
        }).ToArray());
    }

    private static void CompareEveryOtherMethod(AssemblyDefinition original,
        AssemblyDefinition patched)
    {
        // Integrated source uses top-level game types. Direct recursive
        // type enumeration includes nested state-machine and render types.
        var sourceTypes = original.MainModule.Types.ToArray();
        var outputTypes = patched.MainModule.Types.ToArray();
        Require(sourceTypes.Length == outputTypes.Length, "Changed game type count");
        for (int i = 0; i < sourceTypes.Length; i++)
            CompareType(sourceTypes[i], outputTypes[i]);
    }

    private static void CompareType(TypeDefinition source, TypeDefinition output)
    {
        Require(source.FullName == output.FullName &&
                source.Methods.Count == output.Methods.Count &&
                source.NestedTypes.Count == output.NestedTypes.Count,
            "Game type or method structure changed: " + source.FullName);
        for (int j = 0; j < source.Methods.Count; j++)
        {
            MethodDefinition before = source.Methods[j];
            MethodDefinition after = output.Methods[j];
            Require(before.FullName == after.FullName,
                "Method identity changed " + before.FullName);
            if (before.DeclaringType.FullName == "Magicka.Game" &&
                before.Name == "Draw" && before.Parameters.Count == 1)
                continue;
            Require(Semantic(before) == Semantic(after),
                "Unexpected change outside Game.Draw: " + before.FullName);
        }
        for (int k = 0; k < source.NestedTypes.Count; k++)
            CompareType(source.NestedTypes[k], output.NestedTypes[k]);
    }

    public static int Main(string[] args)
    {
        try
        {
            Require(args.Length == 3,
                "Usage: PatchR7NativeDrawOnly baseline-r7-refcount-Magicka.exe preview-DLL NEW-output.exe");
            string vanilla = Path.GetFullPath(args[0]);
            string mod = Path.GetFullPath(args[1]);
            string dest = Path.GetFullPath(args[2]);
            Require(vanilla != dest && dest != mod && vanilla != mod,
                "Source, mod, output must be distinct");
            Require(!File.Exists(dest), "Output exists; refusing overwrite");
            Require(Directory.Exists(Path.GetDirectoryName(dest)),
                "Output directory missing");
            string sourceHash = Hash(vanilla);
            Require(sourceHash == ExpectedRefcountR7 && sourceHash != OriginalVanilla,
                "R7_refcount candidate hash changed or wrong baseline: " + sourceHash);

            DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(vanilla));
            resolver.AddSearchDirectory(Path.GetDirectoryName(mod));
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(vanilla,
                new ReaderParameters { AssemblyResolver = resolver }))
            using (AssemblyDefinition overlay = AssemblyDefinition.ReadAssembly(mod))
            {
                MethodDefinition draw = Find(assembly, "Magicka.Game", "Draw", 1);
                MethodDefinition native = Find(overlay,
                    "FirstPersonMod.Research.Hands.NativeHandsCandidate", "Draw", 1);
                Require(native.IsPublic && native.IsStatic &&
                        native.ReturnType.FullName == "System.Void" &&
                        native.Parameters[0].ParameterType.FullName == "System.Object",
                    "Native render probe must be public static void Draw(object)");
                Require(draw.Body.Instructions.Count(i => Calls(i,
                    "PolygonHead.RenderManager", "RenderScene")) == 1,
                    "Expected exactly one original RenderScene");
                Instruction[] hud = draw.Body.Instructions.Where(i => Calls(i,
                    "MagickaFirstPerson.HandsOverlay", "Draw")).ToArray();
                Require(hud.Length == 1,
                    "Expected existing R7 HUD hook at one unique site");
                // At the existing static HandsOverlay.Draw(object) call site,
                // the game receiver is already on the IL stack. Insert an
                // independent ldarg.0/call pair immediately BEFORE that call:
                // it consumes only its own receiver and leaves the original
                // HUD receiver untouched. This works regardless of whether
                // the native IL used ldarg.0, ldarg.s or a local.
                MethodReference hudMethod = (MethodReference)hud[0].Operand;
                Require(hudMethod.Parameters.Count == 1 &&
                        hudMethod.Parameters[0].ParameterType.FullName == "System.Object" &&
                        hudMethod.ReturnType.FullName == "System.Void",
                    "Existing R7 HUD stack contract changed");
                Require(draw.Body.Instructions.Count(i => Calls(i,
                    "FirstPersonMod.Research.Hands.NativeHandsCandidate", "Draw")) == 0,
                    "Native trial already installed");
                // Validate existing R7 controls/body hooks are still installed.
                MethodDefinition body = Find(assembly,
                    "Magicka.GameLogic.Entities.Character", "UpdateRenderData", 3);
                Require(body.Body.Instructions.Count(i => Calls(i,
                    "MagickaFirstPerson.RuntimeHooks", "HideThirdPersonBody")) == 2,
                    "Expected integrated R7 body suppression");

                draw.Body.SimplifyMacros();
                ILProcessor il = draw.Body.GetILProcessor();
                Instruction ldarg = il.Create(OpCodes.Ldarg_0);
                il.InsertBefore(hud[0], ldarg);
                il.InsertAfter(ldarg, il.Create(OpCodes.Call,
                    assembly.MainModule.ImportReference(native)));
                draw.Body.OptimizeMacros();
                assembly.Write(dest, new WriterParameters { WriteSymbols = false });
            }

            using (AssemblyDefinition before = AssemblyDefinition.ReadAssembly(vanilla))
            using (AssemblyDefinition after = AssemblyDefinition.ReadAssembly(dest))
            {
                CompareEveryOtherMethod(before, after);
                MethodDefinition draw = Find(after, "Magicka.Game", "Draw", 1);
                Require(draw.Body.Instructions.Count(i => Calls(i,
                    "FirstPersonMod.Research.Hands.NativeHandsCandidate", "Draw")) == 1,
                    "Native probe not found in output game Draw");
                Require(draw.Body.Instructions.Count(i => Calls(i,
                    "MagickaFirstPerson.HandsOverlay", "Draw")) == 1,
                    "Lost existing HUD hook");
                Instruction[] calls = draw.Body.Instructions.ToArray();
                Require(Array.FindIndex(calls, i => Calls(i,
                    "FirstPersonMod.Research.Hands.NativeHandsCandidate", "Draw")) <
                    Array.FindIndex(calls, i => Calls(i,
                    "MagickaFirstPerson.HandsOverlay", "Draw")),
                    "Crosshair must be painted after native hands");
            }
            Console.WriteLine("PASS R7_refcount additive native F9 Draw hook=1; all other native method IL identical");
            Console.WriteLine("OUTPUT_SHA256=" + Hash(dest));
            Console.WriteLine("OUTPUT=" + dest);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL_CLOSED " + error);
            return 1;
        }
    }
}
