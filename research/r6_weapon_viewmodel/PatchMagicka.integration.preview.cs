using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

// Offline, reproducible IL injection. Run against an original installation of
// Magicka 1.10.4.2 only. Always emit to a NEW file; installer handles backups.
internal static class PatchMagicka
{
    private const string ExpectedHash =
        "D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3";

    private static string Hash(string path)
    {
        using (var hasher = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return BitConverter.ToString(hasher.ComputeHash(stream)).Replace("-", "");
    }

    private static MethodDefinition GetMethod(AssemblyDefinition assembly,
        string fullType, string methodName, int parameters)
    {
        var type = assembly.MainModule.GetType(fullType);
        if (type == null) throw new InvalidOperationException("Missing game type: " + fullType);
        var matches = type.Methods.Where(m =>
            m.Name == methodName && m.Parameters.Count == parameters).ToList();
        if (matches.Count != 1) throw new InvalidOperationException(
            "Expected exactly one method " + fullType + "::" + methodName);
        return matches[0];
    }

    private static MethodDefinition GetHook(AssemblyDefinition mod,
        string name, int parameters, string fullType = "MagickaFirstPerson.RuntimeHooks")
    {
        var type = mod.MainModule.GetType(fullType);
        if (type == null) throw new InvalidOperationException("Runtime hook class not found");
        var method = type.Methods.SingleOrDefault(m =>
            m.Name == name && m.Parameters.Count == parameters);
        if (method == null) throw new InvalidOperationException("Runtime hook missing: " + name);
        return method;
    }

    private static void EnsureUnmodified(MethodDefinition method)
    {
        if (!method.HasBody) throw new InvalidOperationException("No IL body: " + method.FullName);
        if (method.Body.Instructions.Any(i =>
            (i.Operand as MethodReference) != null &&
            ((MethodReference)i.Operand).DeclaringType.FullName == "MagickaFirstPerson.RuntimeHooks"))
            throw new InvalidOperationException("Already instrumented: " + method.FullName);
    }

    private static void InstallInputHooks(MethodDefinition method,
        MethodReference before, MethodReference after)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        var processor = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        processor.InsertBefore(first, processor.Create(OpCodes.Ldarg_0));
        processor.InsertBefore(first, processor.Create(OpCodes.Call, before));

        var returns = method.Body.Instructions.Where(i =>
            i.OpCode == OpCodes.Ret).ToList();
        if (returns.Count < 1)
            throw new InvalidOperationException("No input Update return");
        foreach (var ret in returns)
        {
            var load = processor.Create(OpCodes.Ldarg_0);
            processor.InsertBefore(ret, load);
            processor.InsertBefore(ret, processor.Create(OpCodes.Ldarg_2));
            processor.InsertBefore(ret, processor.Create(OpCodes.Call, after));
            foreach (var instruction in method.Body.Instructions)
            {
                if (instruction == load) continue;
                if (instruction.Operand == ret) instruction.Operand = load;
                var targets = instruction.Operand as Instruction[];
                if (targets == null) continue;
                for (int t = 0; t < targets.Length; t++)
                    if (targets[t] == ret) targets[t] = load;
            }
        }
        method.Body.OptimizeMacros();
        Console.WriteLine("KeyboardMouseController.Update: pre=1, post=" + returns.Count);
    }

    private static void InstallMousePickHook(MethodDefinition method, MethodReference hook)
    {
        EnsureUnmodified(method);
        if (method.ReturnType.FullName != "JigLibX.Geometry.Segment" ||
            method.Parameters.Count != 4 ||
            method.Parameters[3].ParameterType.FullName !=
                "Microsoft.Xna.Framework.Vector3&")
            throw new InvalidOperationException("Unexpected GetMousePick signature.");
        method.Body.SimplifyMacros();
        var il = method.Body.GetILProcessor();
        var originalFirst = method.Body.Instructions[0];
        var pickedSegment = new VariableDefinition(method.ReturnType);
        method.Body.Variables.Add(pickedSegment);
        method.Body.InitLocals = true;

        il.InsertBefore(originalFirst, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(originalFirst,
            il.Create(OpCodes.Ldarg, method.Parameters[3]));
        il.InsertBefore(originalFirst, il.Create(OpCodes.Ldloca, pickedSegment));
        il.InsertBefore(originalFirst, il.Create(OpCodes.Call, hook));
        il.InsertBefore(originalFirst, il.Create(OpCodes.Brfalse, originalFirst));
        il.InsertBefore(originalFirst, il.Create(OpCodes.Ldloc, pickedSegment));
        il.InsertBefore(originalFirst, il.Create(OpCodes.Ret));
        method.Body.OptimizeMacros();
        Console.WriteLine("KeyboardMouseController.GetMousePick: FPS ray fallback hook=1");
    }

    private static void InstallNativeMouseRouting(MethodDefinition input, AssemblyDefinition mod)
    {
        input.Body.SimplifyMacros();
        var il = input.Body.GetILProcessor();
        int directions = 0, moves = 0, warps = 0, visibility = 0;
        foreach (var instruction in input.Body.Instructions.ToList())
        {
            var call = instruction.Operand as MethodReference;
            if (call == null) continue;
            string hook = null;
            if (call.DeclaringType.FullName == "Magicka.GameLogic.Entities.Avatar")
            {
                if (call.Name == "UpdateMouseDirection") { hook = "NativeMouseDirection"; directions++; }
                if (call.Name == "MouseMove") { hook = "NativeMouseMove"; moves++; }
            }
            if (call.DeclaringType.FullName == "Microsoft.Xna.Framework.Input.Mouse" && call.Name == "SetPosition")
            {
                hook = "NativeMouseWarp"; warps++;
                // Original static call has (x,y) on the stack; append owner.
                il.InsertBefore(instruction, il.Create(OpCodes.Ldarg_0));
            }
            if (call.Name == "set_IsMouseVisible" &&
                (call.DeclaringType.FullName == "Microsoft.Xna.Framework.Game" || call.DeclaringType.FullName == "Magicka.Game"))
            {
                // (game, bool) on the stack; static hook takes the same pair.
                instruction.OpCode = OpCodes.Call;
                instruction.Operand = input.Module.ImportReference(GetHook(mod, "NativeMouseVisible", 2));
                visibility++;
                continue;
            }
            if (hook == null) continue;
            int count = hook == "NativeMouseMove" ? 1 : 3;
            instruction.OpCode = OpCodes.Call;
            instruction.Operand = input.Module.ImportReference(GetHook(mod, hook, count));
        }
        if (directions != 2 || moves != 1 || warps != 1 || visibility < 1)
            throw new InvalidOperationException("Unexpected native mouse sites: " + directions + "/" + moves + "/" + warps + "/" + visibility);
        input.Body.OptimizeMacros();
        Console.WriteLine("FPS-only native mouse routing: direction=2, move=1, warp=1, cursor visibility=" + visibility + "; spell/action paths retained");
    }

    private static void InstallRenderMouseCapture(MethodDefinition draw, AssemblyDefinition mod)
    {
        draw.Body.SimplifyMacros();
        var polls = draw.Body.Instructions.Where(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName == "Microsoft.Xna.Framework.Input.Mouse" &&
            ((MethodReference)i.Operand).Name == "GetState").ToList();
        if (polls.Count != 2) throw new InvalidOperationException("Expected two Game.Draw mouse polling sites");
        var snapshot = draw.Module.ImportReference(GetHook(mod, "RenderMouseState", 0));
        foreach (var poll in polls) { poll.OpCode = OpCodes.Call; poll.Operand = snapshot; }
        var il = draw.Body.GetILProcessor();
        il.InsertBefore(draw.Body.Instructions[0], il.Create(OpCodes.Call,
            draw.Module.ImportReference(GetHook(mod, "BeginMouseFrame", 0))));
        draw.Body.OptimizeMacros();
        Console.WriteLine("Game.Draw: one capture/recenter per frame; native wait loop reuses snapshot");
    }

    // value = RuntimeHooks.FilterBodyMovement(this, value) at setter entry.
    private static void InstallMovementAuthority(MethodDefinition setter, MethodReference hook)
    {
        EnsureUnmodified(setter);
        if (setter.Parameters.Count != 1 ||
            setter.Parameters[0].ParameterType.FullName != "Microsoft.Xna.Framework.Vector3")
            throw new InvalidOperationException("Unexpected CharacterBody.set_Movement signature");
        setter.Body.SimplifyMacros();
        var il = setter.Body.GetILProcessor();
        var first = setter.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg, setter.Parameters[0]));
        il.InsertBefore(first, il.Create(OpCodes.Call, hook));
        il.InsertBefore(first, il.Create(OpCodes.Starg, setter.Parameters[0]));
        setter.Body.OptimizeMacros();
        Console.WriteLine("CharacterBody.set_Movement: FPS movement authority hook=1");
    }

    private static void InstallLegalNoticeSkip(AssemblyDefinition game, MethodReference hook)
    {
        var tome = game.MainModule.GetType("Magicka.GameLogic.UI.Tome");
        if (tome == null) throw new InvalidOperationException("Tome missing");
        int sites = 0;
        foreach (var method in tome.Methods.Where(m => m.HasBody))
        {
            var calls = method.Body.Instructions.Where(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "GetUnviewedDocumentList").ToList();
            if (calls.Count == 0) continue;
            method.Body.SimplifyMacros();
            var il = method.Body.GetILProcessor();
            foreach (var call in calls) { il.InsertAfter(call, il.Create(OpCodes.Call, hook)); sites++; }
            method.Body.OptimizeMacros();
        }
        if (sites != 1) throw new InvalidOperationException("Expected one legal-document query in Tome, found " + sites);
        Console.WriteLine("Tome: Paradox legal notice skip hook=1");
    }

    private static void InstallPhysicsClamp(MethodDefinition forces, MethodReference hook)
    {
        EnsureUnmodified(forces);
        forces.Body.SimplifyMacros();
        var gravity = forces.Body.Instructions.Where(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "AddGravityToExternalForce").ToList();
        if (gravity.Count != 1) throw new InvalidOperationException("Expected one AddGravityToExternalForce call");
        // Right after the (void) gravity call; gravity only touches the force
        // accumulator, so the horizontal velocity clamp is unaffected.
        var il = forces.Body.GetILProcessor();
        var call = il.Create(OpCodes.Call, hook);
        il.InsertAfter(gravity[0], call);
        il.InsertAfter(gravity[0], il.Create(OpCodes.Ldarg_0));
        forces.Body.OptimizeMacros();
        Console.WriteLine("CharacterBody.AddExternalForces: FPS grounded velocity clamp hook=1");
    }

    // AnimationActions.Move pushes along facing via AdditionalForce; route it.
    private static void InstallAnimationMoveHook(MethodDefinition execute, MethodReference hook)
    {
        EnsureUnmodified(execute);
        execute.Body.SimplifyMacros();
        var sites = execute.Body.Instructions.Where(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "set_AdditionalForce").ToList();
        if (sites.Count != 1) throw new InvalidOperationException("Expected one AdditionalForce write in Move");
        sites[0].OpCode = OpCodes.Call;
        sites[0].Operand = hook;
        execute.Body.OptimizeMacros();
        Console.WriteLine("AnimationActions.Move: FPS animation push suppression hook=1");
    }

    private static void InstallCameraHook(MethodDefinition method, MethodReference hook)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        var baseUpdate = method.Body.Instructions.Where(i =>
        {
            var called = i.Operand as MethodReference;
            return called != null && called.Name == "Update" &&
                called.DeclaringType.FullName == "PolygonHead.Camera" &&
                called.Parameters.Count == 2;
        }).ToList();
        if (baseUpdate.Count != 1) throw new InvalidOperationException(
            "Expected one base camera Update; found " + baseUpdate.Count);
        var processor = method.Body.GetILProcessor();
        processor.InsertBefore(baseUpdate[0], processor.Create(OpCodes.Ldarg_0));
        processor.InsertBefore(baseUpdate[0], processor.Create(OpCodes.Ldarg_1));
        processor.InsertBefore(baseUpdate[0], processor.Create(OpCodes.Ldarg_2));
        processor.InsertBefore(baseUpdate[0], processor.Create(OpCodes.Call, hook));
        method.Body.OptimizeMacros();
        Console.WriteLine("MagickCamera.Update: first-person pose hook=1");
    }

    private static void InstallBodyRenderHook(MethodDefinition method, MethodReference hook)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        var processor = method.Body.GetILProcessor();
        // Character.UpdateRenderData creates shields, damage effects and
        // status overlays in addition to the avatar body. Early-returning
        // suppresses those effects and makes spells look broken. Skip ONLY
        // the two local-1 mesh enqueue calls, retaining all later updates.
        if (method.Body.Variables.Count < 2)
            throw new InvalidOperationException("Missing body renderData local");
        var bodyLocal = method.Body.Variables[1];
        var bodyCalls = method.Body.Instructions.Where(i =>
        {
            var invoked = i.Operand as MethodReference;
            if (invoked == null ||
                invoked.DeclaringType.FullName != "PolygonHead.Scene" ||
                (invoked.Name != "AddRenderableObject" &&
                 invoked.Name != "AddRenderableAdditiveObject"))
                return false;
            var previous = i.Previous;
            return previous != null && previous.OpCode == OpCodes.Ldloc &&
                previous.Operand == bodyLocal;
        }).ToList();
        if (bodyCalls.Count != 2 ||
            bodyCalls.Count(i => ((MethodReference)i.Operand).Name == "AddRenderableObject") != 1 ||
            bodyCalls.Count(i => ((MethodReference)i.Operand).Name == "AddRenderableAdditiveObject") != 1)
            throw new InvalidOperationException("Expected exactly two avatar-body queue sites; got " +
                bodyCalls.Count);
        foreach (var call in bodyCalls)
        {
            // Stack before original call: Scene, DataChannel, RenderData.
            var owner = processor.Create(OpCodes.Ldarg_0);
            processor.InsertBefore(call, owner);
            processor.InsertBefore(call, processor.Create(OpCodes.Call, hook));
            processor.InsertBefore(call, processor.Create(OpCodes.Brfalse, call));
            processor.InsertBefore(call, processor.Create(OpCodes.Pop)); // RenderData
            processor.InsertBefore(call, processor.Create(OpCodes.Pop)); // Channel
            processor.InsertBefore(call, processor.Create(OpCodes.Pop)); // Scene
            processor.InsertBefore(call, processor.Create(OpCodes.Br, call.Next));
        }
        method.Body.OptimizeMacros();
        Console.WriteLine("Character.UpdateRenderData: body-only queue suppression hooks=2");
    }

    // Original equipped Item mesh is queued independently of Character body.
    // Never skip Item.Update: spell attachment, cooldown and effects need it.
    private static void InstallItemWorldRenderHook(MethodDefinition method, MethodReference hook)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        var calls = method.Body.Instructions.Where(i =>
        {
            var invoked = i.Operand as MethodReference;
            return invoked != null && invoked.DeclaringType.FullName == "PolygonHead.Scene" &&
                (invoked.Name == "AddRenderableObject" ||
                 invoked.Name == "AddRenderableAdditiveObject");
        }).ToList();
        if (calls.Count != 2 ||
            calls.Count(i => ((MethodReference)i.Operand).Name == "AddRenderableObject") != 1 ||
            calls.Count(i => ((MethodReference)i.Operand).Name == "AddRenderableAdditiveObject") != 1)
            throw new InvalidOperationException("Unexpected native Pickable.Update item queues");
        var il = method.Body.GetILProcessor();
        foreach (var call in calls)
        {
            var after = call.Next;
            // Stack before Scene.AddRenderable*: Scene, Channel, RenderData.
            il.InsertBefore(call, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(call, il.Create(OpCodes.Call, hook));
            il.InsertBefore(call, il.Create(OpCodes.Brfalse, call));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Br, after));
        }
        method.Body.OptimizeMacros();
        Console.WriteLine("Pickable.Update: local equipped native world/outline suppression hooks=2");
    }
    private static void InstallHandsDrawHook(MethodDefinition method, MethodReference hook)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        var renderCalls = method.Body.Instructions.Where(i =>
        {
            var called = i.Operand as MethodReference;
            return called != null && called.Name == "RenderScene" &&
                called.DeclaringType.FullName == "PolygonHead.RenderManager";
        }).ToList();
        if (renderCalls.Count != 1) throw new InvalidOperationException(
            "Expected exactly one RenderScene call in Game.Draw");
        var processor = method.Body.GetILProcessor();
        var loadGame = processor.Create(OpCodes.Ldarg_0);
        processor.InsertAfter(renderCalls[0], loadGame);
        processor.InsertAfter(loadGame, processor.Create(OpCodes.Call, hook));
        method.Body.OptimizeMacros();
        Console.WriteLine("Game.Draw: first-person hands overlay hook=1");
    }

    private static void InstallGeometryDrawHook(MethodDefinition method, MethodReference hook)
    {
        method.Body.SimplifyMacros();
        // Game.Draw has selected the channel and holds its GraphicsDevice lock.
        var calls = method.Body.Instructions.Where(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "RenderScene" &&
            ((MethodReference)i.Operand).DeclaringType.FullName == "PolygonHead.RenderManager").ToList();
        if (calls.Count != 1) throw new InvalidOperationException("Expected one RenderScene call");
        var call = calls[0];
        var target = (MethodReference)call.Operand;
        if (target.Parameters.Count != 4 ||
            target.Parameters[0].ParameterType.FullName != "PolygonHead.Scene" ||
            target.Parameters[1].ParameterType.FullName != "PolygonHead.DataChannel" ||
            target.Parameters[2].ParameterType.FullName != "Microsoft.Xna.Framework.GameTime&" ||
            target.Parameters[3].ParameterType.FullName != "PolygonHead.Scene")
            throw new InvalidOperationException("Unexpected RenderScene signature");
        var args = target.Parameters.Select(p => new VariableDefinition(p.ParameterType)).ToArray();
        foreach (var local in args) method.Body.Variables.Add(local);
        method.Body.InitLocals = true;
        var il = method.Body.GetILProcessor();
        // Keep the receiver below our operands on the evaluation stack.
        for (int n = 3; n >= 0; n--) il.InsertBefore(call, il.Create(OpCodes.Stloc, args[n]));
        il.InsertBefore(call, il.Create(OpCodes.Ldloc, args[0]));
        il.InsertBefore(call, il.Create(OpCodes.Ldloc, args[1]));
        il.InsertBefore(call, il.Create(OpCodes.Call, hook));
        foreach (var local in args) il.InsertBefore(call, il.Create(OpCodes.Ldloc, local));
        Console.WriteLine("Game.Draw: native level geometry before RenderScene hook=1");
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 3)
            {
                Console.Error.WriteLine(
                    "Usage: PatchMagicka.exe <original Magicka.exe> <MagickaFirstPerson.dll> <new exe path>");
                return 2;
            }
            var source = Path.GetFullPath(args[0]);
            var runtime = Path.GetFullPath(args[1]);
            var output = Path.GetFullPath(args[2]);
            if (source == output || source == runtime || output == runtime)
                throw new InvalidOperationException("Input and output files must differ");
            if (File.Exists(output))
                throw new InvalidOperationException("Output exists; refusing to overwrite: " + output);
            if (Hash(source) != ExpectedHash)
                throw new InvalidOperationException("Unrecognized Magicka.exe SHA256: " + Hash(source) +
                    ". Expected pristine Magicka v1.10.4.2.");

            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(source));
            resolver.AddSearchDirectory(Path.GetDirectoryName(runtime));
            using (var original = AssemblyDefinition.ReadAssembly(source,
                new ReaderParameters { AssemblyResolver = resolver, InMemory = true, ReadSymbols = false }))
            using (var mod = AssemblyDefinition.ReadAssembly(runtime,
                new ReaderParameters { AssemblyResolver = resolver, InMemory = true, ReadSymbols = false }))
            {
                var before = original.MainModule.ImportReference(GetHook(mod, "BeforeInput", 1));
                var after = original.MainModule.ImportReference(GetHook(mod, "AfterInput", 2));
                var pick = original.MainModule.ImportReference(GetHook(mod, "TryFirstPersonPick", 3));
                var camera = original.MainModule.ImportReference(GetHook(mod, "CameraPose", 3));
                var hideBody = original.MainModule.ImportReference(GetHook(mod, "HideThirdPersonBody", 1));
                var hideItem = original.MainModule.ImportReference(GetHook(mod, "HideEquippedWorldItem", 1));
                var hands = original.MainModule.ImportReference(GetHook(mod, "Draw", 1,
                    "MagickaFirstPerson.HandsOverlay"));
                InstallInputHooks(GetMethod(original,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "Update", 2),
                    before, after);
                InstallNativeMouseRouting(GetMethod(original,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "Update", 2), mod);
                InstallMousePickHook(GetMethod(original,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "GetMousePick", 4), pick);
                InstallCameraHook(GetMethod(original, "Magicka.Graphics.MagickCamera", "Update", 2),
                    camera);
                InstallBodyRenderHook(GetMethod(original,
                    "Magicka.GameLogic.Entities.Character", "UpdateRenderData", 3), hideBody);
                InstallItemWorldRenderHook(GetMethod(original,
                    "Magicka.GameLogic.Entities.Items.Pickable", "Update", 2), hideItem);
                InstallHandsDrawHook(GetMethod(original, "Magicka.Game", "Draw", 1), hands);
                InstallRenderMouseCapture(GetMethod(original, "Magicka.Game", "Draw", 1), mod);
                InstallGeometryDrawHook(GetMethod(original, "Magicka.Game", "Draw", 1),
                    original.MainModule.ImportReference(GetHook(mod, "BeforeSceneRender", 2)));
                InstallLegalNoticeSkip(original,
                    original.MainModule.ImportReference(GetHook(mod, "SkipLegalDocuments", 1)));
                InstallAnimationMoveHook(GetMethod(original, "Magicka.GameLogic.Entities.AnimationActions.Move", "InternalExecute", 2),
                    original.MainModule.ImportReference(GetHook(mod, "AnimationMoveForce", 2)));
                original.Write(output, new WriterParameters { WriteSymbols = false });
            }

            using (var verified = AssemblyDefinition.ReadAssembly(output))
            {
                var input = GetMethod(verified,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "Update", 2);
                var mousePick = GetMethod(verified,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "GetMousePick", 4);
                var camera = GetMethod(verified, "Magicka.Graphics.MagickCamera", "Update", 2);
                var character = GetMethod(verified,
                    "Magicka.GameLogic.Entities.Character", "UpdateRenderData", 3);
                var draw = GetMethod(verified, "Magicka.Game", "Draw", 1);
                var pickable = GetMethod(verified,
                    "Magicka.GameLogic.Entities.Items.Pickable", "Update", 2);
                if (input.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "BeforeInput") != 1 ||
                    input.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "AfterInput") < 1 ||
                    mousePick.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "TryFirstPersonPick") != 1 ||
                    camera.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "CameraPose") != 1 ||
                    pickable.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).Name == "HideEquippedWorldItem") != 2 ||
                    character.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "HideThirdPersonBody") != 2 ||
                    draw.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).DeclaringType.FullName ==
                        "MagickaFirstPerson.HandsOverlay") != 1)
                    throw new InvalidOperationException("Patched IL failed verification");
            }
            Console.WriteLine("Patched output SHA256: " + Hash(output));
            Console.WriteLine("Output: " + output);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
