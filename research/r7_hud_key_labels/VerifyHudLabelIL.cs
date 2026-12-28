// Read-only, source-pinned verification of the HUD label refresh proposal.
// Compile with csc4/Mono.Cecil. Does not load Magicka, XNA, a game window,
// content files or any mod assembly for execution.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class VerifyHudLabelIL
{
    private const string ExpectedOriginalSha =
        "D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3";
    private static int assertions;

    private static void Assert(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new Exception(message);
    }

    private static string Sha(string file)
    {
        using (FileStream stream = File.OpenRead(file))
        using (SHA256 hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
    }

    private static TypeDefinition Type(ModuleDefinition module, string name)
    {
        TypeDefinition type = module.GetType(name);
        Assert(type != null, "Native type missing: " + name);
        return type;
    }

    private static TypeDefinition Nested(TypeDefinition parent, string name)
    {
        TypeDefinition type = parent.NestedTypes.SingleOrDefault(t => t.Name == name);
        Assert(type != null, "Native nested type missing: " + parent.FullName + "/" + name);
        return type;
    }

    private static MethodDefinition Method(TypeDefinition type, string name)
    {
        MethodDefinition method = type.Methods.SingleOrDefault(m => m.Name == name);
        Assert(method != null && method.HasBody, "Native method missing: " + type.FullName + "." + name);
        return method;
    }

    private static int Calls(MethodDefinition caller, string owner, string name)
    {
        return caller.Body.Instructions.Count(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName == owner &&
            ((MethodReference)i.Operand).Name == name);
    }

    private static int CallsByName(MethodDefinition caller, string name)
    {
        return caller.Body.Instructions.Count(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == name);
    }

    private static int FieldReads(MethodDefinition caller, string field)
    {
        return caller.Body.Instructions.Count(i => i.OpCode == OpCodes.Ldsfld &&
            i.Operand is FieldReference && ((FieldReference)i.Operand).Name == field);
    }

    private static void VerifyNativeHUD(ModuleDefinition native)
    {
        TypeDefinition keyboard = Type(native, "Magicka.GameLogic.Controls.KeyboardMouseController");
        TypeDefinition keyboardHud = Type(native, "Magicka.GameLogic.UI.KeyboardHUD");
        TypeDefinition renderer = Nested(keyboardHud, "RenderData");
        TypeDefinition hudManager = Type(native,
            "Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager");
        TypeDefinition options = Type(native,
            "Magicka.GameLogic.GameStates.Menu.Main.Options.SubMenuOptionsKeyboard");

        MethodDefinition keyToString = Method(keyboard, "KeyToString");
        Assert(FieldReads(keyToString, "mKeyboardBindings") == 1,
            "KeyToString must read current native mKeyboardBindings");
        Assert(keyToString.ReturnType.FullName == "System.String", "KeyToString changed signature");

        TypeDefinition singleton = Type(native, "Magicka.Misc.Singleton`1");
        MethodDefinition hasInstance = Method(singleton, "get_HasInstance");
        Assert(hasInstance.IsPublic && hasInstance.IsStatic &&
            hasInstance.ReturnType.FullName == "System.Boolean" &&
            FieldReads(hasInstance, "sInstance") == 1,
            "Native HasInstance must be a safe, nonconstructing singleton check");
        Assert(CallsByName(hasInstance, "get_Instance") == 0 &&
            !hasInstance.Body.Instructions.Any(i => i.OpCode == OpCodes.Newobj),
            "Native HasInstance must not create HUDManager");

        MethodDefinition update = Method(keyboardHud, "UpdateControls");
        Assert(Calls(update, keyboard.FullName, "KeyToString") == 8,
            "KeyboardHUD.UpdateControls must query all 8 native bindings");
        Assert(CallsByName(update, "SetText") == 8,
            "KeyboardHUD.UpdateControls must replace all 8 Text glyphs");
        Assert(Calls(Method(keyboardHud, ".ctor"), keyboardHud.FullName, "UpdateControls") == 1,
            "KeyboardHUD refresh must occur at construction only");
        Assert(CallsByName(Method(renderer, "DrawIcon"), "KeyToString") == 0,
            "KeyboardHUD render must be using cached glyphs");

        MethodDefinition managerRefresh = Method(hudManager, "UpdateControls");
        Assert(managerRefresh.IsPublic &&
            Calls(managerRefresh, keyboardHud.FullName, "UpdateControls") == 1,
            "Public HUDManager.UpdateControls must forward to native KeyboardHUD");
        Assert(CallsByName(managerRefresh, "get_OriginalHUDActive") == 1,
            "HUDManager must refresh only original HUD");
        MethodDefinition optionsExit = Method(options, "OnExit");
        Assert(Calls(optionsExit, hudManager.FullName, "UpdateControls") == 1,
            "Native keyboard options OnExit must use same refresh API");

        TypeDefinition tutorial = Type(native, "Magicka.Graphics.TutorialManager");
        TypeDefinition hint = Nested(tutorial, "HintRenderData");
        MethodDefinition hintDraw = Method(hint, "RenderIconKeyBoard");
        Assert(Calls(hintDraw, keyboard.FullName, "KeyToString") >= 11,
            "Native tutorial element hint glyphs should read live native bindings");
    }

    private static void VerifyCandidate(ModuleDefinition native, ModuleDefinition candidate)
    {
        Assert(candidate.RuntimeVersion == "v2.0.50727", "Candidate CLR2 runtime required");
        TypeDefinition hooks = Type(candidate, "MagickaFirstPerson.RuntimeHooks");
        MethodDefinition sync = Method(hooks, "RefreshNativeElementKeyLabels");
        string hud = "Magicka.CoreFramework.GameSystem.HUDCustomisation.HUDManager";
        Assert(Calls(sync, hud, "UpdateControls") == 1,
            "HUD refresh must call exactly the native HUDManager.UpdateControls");
        Assert(CallsByName(sync, "get_Instance") == 1,
            "HUD refresh should resolve a single native HUDManager instance");
        Assert(CallsByName(sync, "get_HasInstance") == 1,
            "HUD refresh must not instantiate HUDManager on the input thread");
        Assert(sync.Body.ExceptionHandlers.Count(h => h.HandlerType == ExceptionHandlerType.Catch &&
            h.CatchType != null && h.CatchType.FullName == "System.Exception") == 1,
            "HUD update exception must not break gameplay input");

        MethodDefinition remap = Method(hooks, "RemapBindings");
        MethodDefinition restore = Method(hooks, "RestoreBindings");
        MethodDefinition beforeInput = Method(hooks, "BeforeInput");
        Assert(Calls(remap, hooks.FullName, "RefreshNativeElementKeyLabels") == 1,
            "Refresh HUD once after committing FPS key remap");
        Assert(Calls(restore, hooks.FullName, "RefreshNativeElementKeyLabels") == 1,
            "Refresh HUD once after restoring native bindings on F8 OFF");
        Assert(Calls(restore, "System.Array", "Copy") == 1,
            "Full original binding snapshot must still be restored");
        Assert(Calls(remap, hooks.FullName, "ChangeBinding") == 9,
            "All 8 elements plus Boost must remain mapped by native SetKey");
        Assert(Calls(beforeInput, hooks.FullName, "RestoreBindings") >= 1,
            "F8 OFF / input exit must continue to restore native bindings");

        // This patch changes only the mod runtime. The original native input
        // still contains all eight Conjure* calls, and the mod adds none.
        MethodDefinition input = Method(Type(native,
            "Magicka.GameLogic.Controls.KeyboardMouseController"), "Update");
        string avatar = "Magicka.GameLogic.Entities.Avatar";
        string[] elements = { "Water", "Life", "Shield", "Cold", "Lightning",
            "Arcane", "Earth", "Fire" };
        foreach (string element in elements)
        {
            string name = "Conjure" + element;
            Assert(Calls(input, avatar, name) == 1,
                "Native spell input must retain " + name);
            Assert(candidate.Types.SelectMany(t => t.Methods).Where(m => m.HasBody)
                .All(m => Calls(m, avatar, name) == 0),
                "Candidate must not reimplement native conjuring: " + name);
        }
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: VerifyHudLabelIL <pristine Magicka.exe> <isolated CLR2 candidate dll>");
            return 2;
        }
        try
        {
            Assert(Sha(args[0]) == ExpectedOriginalSha, "Native Magicka.exe SHA mismatch");
            using (AssemblyDefinition original = AssemblyDefinition.ReadAssembly(args[0]))
            using (AssemblyDefinition candidate = AssemblyDefinition.ReadAssembly(args[1]))
            {
                VerifyNativeHUD(original.MainModule);
                VerifyCandidate(original.MainModule, candidate.MainModule);
            }
            Console.WriteLine("PASS_R7_HUD_LABELS: " + assertions +
                " assertions; native cached HUD refresh, dynamic tutorial, F8 rollback, CLR2, original spell dispatch");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL_R7_HUD_LABELS: " + error);
            return 1;
        }
    }
}
