// Offline verifier for the Magicka 1.10.4.2 FPS input remap. Uses Cecil only;
// neither XNA nor the Magicka game is initialized or executed.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class VerifyR7ControlIL
{
    private static int checks;

    private static void Require(bool valid, string label)
    {
        checks++;
        if (!valid) throw new InvalidOperationException(label);
    }

    private static MethodDefinition Method(AssemblyDefinition a, string type, string name)
    {
        TypeDefinition t = a.MainModule.GetType(type);
        Require(t != null, "Missing type " + type);
        MethodDefinition m = t.Methods.SingleOrDefault(x => x.Name == name);
        Require(m != null && m.HasBody, "Missing method " + type + "." + name);
        return m;
    }

    private static int Calls(MethodDefinition m, string methodName)
    {
        return m.Body.Instructions.Count(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == methodName);
    }

    private static bool LoadInt(Instruction i, out int value)
    {
        value = 0;
        switch (i.OpCode.Code)
        {
            case Code.Ldc_I4_0: return true;
            case Code.Ldc_I4_1: value = 1; return true;
            case Code.Ldc_I4_2: value = 2; return true;
            case Code.Ldc_I4_3: value = 3; return true;
            case Code.Ldc_I4_4: value = 4; return true;
            case Code.Ldc_I4_5: value = 5; return true;
            case Code.Ldc_I4_6: value = 6; return true;
            case Code.Ldc_I4_7: value = 7; return true;
            case Code.Ldc_I4_8: value = 8; return true;
            case Code.Ldc_I4_M1: value = -1; return true;
            case Code.Ldc_I4_S: value = (sbyte)i.Operand; return true;
            case Code.Ldc_I4: value = (int)i.Operand; return true;
            default: return false;
        }
    }

    private static Dictionary<string, int> ElementBindings(MethodDefinition remap)
    {
        Dictionary<string, int> result = new Dictionary<string, int>();
        var instructions = remap.Body.Instructions;
        for (int n = 0; n + 2 < instructions.Count; n++)
        {
            if (instructions[n].OpCode != OpCodes.Ldstr) continue;
            int key;
            if (!LoadInt(instructions[n + 1], out key)) continue;
            MethodReference called = instructions[n + 2].Operand as MethodReference;
            if (called == null || called.Name != "ChangeBinding") continue;
            string name = (string)instructions[n].Operand;
            Require(!result.ContainsKey(name), "Duplicate binding " + name);
            result.Add(name, key);
        }
        return result;
    }

    private static void VerifyOriginal(AssemblyDefinition original, AssemblyDefinition mod)
    {
        MethodDefinition input = Method(original,
            "Magicka.GameLogic.Controls.KeyboardMouseController", "Update");
        MethodDefinition before = Method(mod, "MagickaFirstPerson.RuntimeHooks", "BeforeInput");
        MethodDefinition after = Method(mod, "MagickaFirstPerson.RuntimeHooks", "AfterInput");
        Require(before != null && after != null, "FPS input hooks missing");

        string[] required = {
            "ConjureWater", "ConjureLife", "ConjureShield", "ConjureCold",
            "ConjureLightning", "ConjureArcane", "ConjureEarth", "ConjureFire",
            "ForcePressed", "ForceReleased", "AreaPressed", "AreaReleased",
            "Attack", "AttackRelease", "Special", "SpecialRelease",
            "Interact", "PickUp", "Action"
        };
        foreach (string action in required)
        {
            Require(input.Body.Instructions.Any(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).DeclaringType.FullName ==
                    "Magicka.GameLogic.Entities.Avatar" &&
                ((MethodReference)i.Operand).Name == action),
                "Missing original native input branch: " + action);
            Require(!mod.MainModule.Types.SelectMany(t => t.Methods)
                .Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
                .Any(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).DeclaringType.FullName ==
                        "Magicka.GameLogic.Entities.Avatar" &&
                    ((MethodReference)i.Operand).Name == action),
                "Mod bypasses native Avatar dispatch: " + action);
        }
    }

    private static void VerifyRemap(AssemblyDefinition mod)
    {
        TypeDefinition runtime = mod.MainModule.GetType("MagickaFirstPerson.RuntimeHooks");
        Require(runtime != null, "RuntimeHooks missing");
        FieldDefinition swap = runtime.Fields.SingleOrDefault(f => f.Name == "sSwapCastMoveButtons");
        Require(swap != null && swap.FieldType.FullName == "System.Boolean", "swap option missing");
        MethodDefinition remap = Method(mod, runtime.FullName, "RemapBindings");
        MethodDefinition restore = Method(mod, runtime.FullName, "RestoreBindings");
        MethodDefinition config = Method(mod, runtime.FullName, "LoadConfig");
        MethodDefinition post = Method(mod, runtime.FullName, "AfterInput");
        MethodDefinition draw = Method(mod, runtime.FullName, "BeforeSceneRender");

        string[] names = { "Water", "Life", "Shield", "Cold", "Lightning", "Arcane", "Earth", "Fire", "Boost" };
        int[] virtualKeys = { 81, 90, 69, 82, 88, 67, 86, 70, 71 }; // Q/Z/E/R/X/C/V/F/G
        var bindings = ElementBindings(remap);
        Require(bindings.Count == names.Length, "Unexpected number of native key assignments");
        for (int n = 0; n < names.Length; n++)
            Require(bindings.ContainsKey(names[n]) && bindings[names[n]] == virtualKeys[n],
                "Wrong native assignment " + names[n]);
        int[] movement = { 87, 65, 83, 68 }; // W/A/S/D
        foreach (int key in bindings.Values) Require(!movement.Contains(key), "WASD binding conflict");
        Require(!bindings.Values.Contains(32), "Space must remain a standalone jump key");

        Require(config.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr &&
            (string)i.Operand == "swap_cast_move_buttons"), "INI setting missing");
        Require(remap.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldsfld &&
            ((FieldReference)i.Operand).Name == swap.Name), "Mouse swap must be conditional");
        Require(remap.Body.ExceptionHandlers.Any(h => h.HandlerType == ExceptionHandlerType.Catch),
            "Missing remap rollback catch");
        Require(Calls(remap, "Copy") >= 1, "Partial remap must roll back original bindings");
        Require(Calls(restore, "Copy") >= 1, "F8 OFF must restore original bindings");
        Require(post.Body.Instructions.Count(i => i.OpCode == OpCodes.Ldsfld &&
            ((FieldReference)i.Operand).Name == swap.Name) >= 2,
            "HUD cast/attack flags must honor mouse layout");
        Require(draw.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldsfld &&
            ((FieldReference)i.Operand).Name == "sRenderActive"),
            "Cutscene enclosure must follow FPS camera render ownership");
        Require(draw.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldsfld &&
            ((FieldReference)i.Operand).Name == "sDrawActive"),
            "Ordinary enclosure rendering must retain gameplay input gate");
        Require(draw.Body.Instructions.Any(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "get_IsInCutscene"),
            "Inactive input may allow enclosures only during active FPS cutscenes");
        Require(draw.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldsfld &&
            ((FieldReference)i.Operand).Name == "sReconstructedCeilings"),
            "Unverified reconstructed geometry must remain opt-in");
        MethodDefinition cctor = runtime.Methods.SingleOrDefault(m => m.Name == ".cctor");
        if (cctor != null)
            Require(!cctor.Body.Instructions.Any(i => i.OpCode == OpCodes.Stsfld &&
                ((FieldReference)i.Operand).Name == swap.Name),
                "Native RMB casting must be the default");
    }

    public static int Main(string[] args)
    {
        if (args.Length != 2) { Console.Error.WriteLine("Usage: VerifyR7ControlIL <original exe> <new runtime dll>"); return 2; }
        try
        {
            using (AssemblyDefinition original = AssemblyDefinition.ReadAssembly(args[0]))
            using (AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(args[1]))
            {
                Require(mod.MainModule.RuntimeVersion == "v2.0.50727", "Runtime must target CLR2");
                VerifyOriginal(original, mod);
                VerifyRemap(mod);
            }
            Console.WriteLine("PASS: " + checks + " offline input/CLR2 invariants; native 8 elements, RMB default, optional swap, rollback");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error);
            return 1;
        }
    }
}
