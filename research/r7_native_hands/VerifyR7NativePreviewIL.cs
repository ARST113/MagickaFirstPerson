// Offline proof for the integrated CLR2/x86 native-hands candidate. No game launch.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class VerifyR7NativePreviewIL
{
    private const string Native = "FirstPersonMod.Research.Hands.NativeHandsCandidate";
    private const string Hooks = "MagickaFirstPerson.RuntimeHooks";
    private const string Overlay = "MagickaFirstPerson.HandsOverlay";

    private static void Need(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static bool Calls(Instruction op, string owner, string method, int args)
    {
        MethodReference member = op.Operand as MethodReference;
        return member != null && member.Name == method &&
            member.DeclaringType.FullName == owner && member.Parameters.Count == args;
    }

    private static int Count(MethodDefinition method, string owner, string name, int args)
    {
        return method.Body.Instructions.Count(i => Calls(i, owner, name, args));
    }

    private static MethodDefinition Method(TypeDefinition type, string name, int args)
    {
        MethodDefinition[] matches = type.Methods.Where(m =>
            m.Name == name && m.Parameters.Count == args).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException("Expected one method " + type.FullName +
                "::" + name + "/" + args + ", found " + matches.Length);
        return matches[0];
    }

    private static int Index(MethodDefinition method, string owner, string name, int args)
    {
        Instruction[] statements = method.Body.Instructions.ToArray();
        return Array.FindIndex(statements, i => Calls(i, owner, name, args));
    }

    private static void RejectProbeOnlyLatch(TypeDefinition type)
    {
        foreach (MethodDefinition method in type.Methods.Where(m => m.HasBody))
        {
            Instruction[] statements = method.Body.Instructions.ToArray();
            for (int i = 1; i < statements.Length; i++)
            {
                FieldReference field = statements[i].Operand as FieldReference;
                if (field == null || field.Name != "ProbeOnly" ||
                    statements[i].OpCode != OpCodes.Stsfld) continue;
                Need(statements[i - 1].OpCode != OpCodes.Ldc_I4_1,
                    "Runtime error path can permanently set ProbeOnly=true: " + method.FullName);
            }
        }
    }

    public static int Main(string[] argv)
    {
        try
        {
            Need(argv.Length == 2,
                "Usage: VerifyR7NativePreviewIL <MagickaFirstPerson.dll> <staged Magicka.exe>");
            using (AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(argv[0]))
            using (AssemblyDefinition game = AssemblyDefinition.ReadAssembly(argv[1]))
            {
                TypeDefinition candidate = mod.MainModule.GetType(Native);
                Need(candidate != null, "Native renderer missing in CLR2 runtime");
                FieldDefinition defaultProbe = candidate.Fields.Single(f => f.Name == "DefaultProbeOnly");
                Need(defaultProbe.HasConstant && Equals(defaultProbe.Constant, false),
                    "Integrated draw build must default ProbeOnly to false");
                Need(candidate.Methods.Count(m => m.Name == "Draw") == 1,
                    "Native renderer must expose only the scene/channel Draw overload");
                MethodDefinition drawNative = Method(candidate, "Draw", 3);
                Need(Count(drawNative, Hooks, "get_HandsEnabled", 0) == 1,
                    "Native render must respect F9");
                Need(Count(drawNative, Hooks, "get_RenderActive", 0) == 1,
                    "Native render must respect FPS camera active state");
                Need(Count(drawNative,
                    "FirstPersonMod.Research.Hands.NativeGeometryProbe", "OnRender", 1) == 1,
                    "Native readback/material probe missing");
                MethodDefinition renderNative = Method(candidate, "RenderNative", 4);
                Need(Count(renderNative, "PolygonHead.Camera", "GetViewMatrix", 2) == 1,
                    "Native renderer must use the real camera view matrix");
                Need(Count(renderNative,
                    "FirstPersonMod.Research.Hands.NativeViewmodelAnchor", "TryBuildFromCamera", 7) == 1,
                    "Native renderer must use the camera-space hand anchor");
                RejectProbeOnlyLatch(candidate);
                Need(!mod.MainModule.Types.SelectMany(t => t.Methods)
                    .Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
                    .Any(i => (i.Operand as MethodReference) != null &&
                        ((MethodReference)i.Operand).Name == "SuppressWorldMesh"),
                    "World-item suppression accidentally enabled");

                TypeDefinition hooks = mod.MainModule.GetType(Hooks);
                Need(hooks != null, "RuntimeHooks missing in mod");
                MethodDefinition hideItem = Method(hooks, "HideEquippedWorldItem", 1);
                Need(Count(hideItem, Native, "ShouldRenderItem", 1) == 1,
                    "World-item hiding must share the native viewmodel readiness predicate");

                TypeDefinition gameType = game.MainModule.GetType("Magicka.Game");
                Need(gameType != null, "Game missing in staged EXE");
                MethodDefinition drawGame = Method(gameType, "Draw", 1);
                Need(Count(drawGame, Native, "Draw", 3) == 1,
                    "Integrated native draw hook missing");
                Need(Count(drawGame, Overlay, "Draw", 1) == 1,
                    "Original HUD lost");
                int nativeIndex = Index(drawGame, Native, "Draw", 3);
                int overlayIndex = Index(drawGame, Overlay, "Draw", 1);
                Need(nativeIndex >= 0 && overlayIndex >= 0 && nativeIndex < overlayIndex,
                    "Crosshair must be drawn on top of native hands");
                MethodDefinition resetting = Method(gameType, "mGraphics_DeviceResetting", 2);
                Need(Count(resetting, Native, "Reset", 0) == 1,
                    "GraphicsDevice reset must invalidate native viewmodel resources");
                Console.WriteLine("PASS R7 integrated native IL camera-space=1 " +
                    "shared-item-predicate=1 device-reset=1 probe-latch=0");
            }
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL_CLOSED " + error.ToString());
            return 1;
        }
    }
}
