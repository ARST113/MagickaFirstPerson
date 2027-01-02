using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

// Apply to a compatible local game assembly. Always emit to a NEW file.
internal static class PatchMagicka
{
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

    private static void InstallDoorReach(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,"Magicka.GameLogic.Entities.Avatar","FindInteractable",1);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var get = m.Body.Instructions.Single(i =>
            AimCall(i,"Magicka.Levels.Triggers.Interactable","get_Locator"));
        var read = m.Body.Instructions.Single(i =>
            AimCall(i,"Microsoft.Xna.Framework.Matrix","get_Translation"));
        if (m.Parameters[0].ParameterType.MetadataType != MetadataType.Boolean ||
            get.Previous.OpCode != OpCodes.Ldloc ||
            ((VariableDefinition)get.Previous.Operand).VariableType.FullName != "Magicka.Levels.Triggers.Interactable" ||
            read.Previous.Previous.Previous.Previous != get ||
            !AimField(read.Previous,OpCodes.Ldflda,"Transform") || read.Next.OpCode != OpCodes.Stloc)
            throw new InvalidOperationException("Unexpected Avatar.FindInteractable locator");
        var il = m.Body.GetILProcessor();
        var at = read.Next;
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,(VariableDefinition)get.Previous.Operand));
        il.InsertBefore(at,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"DoorReachPoint",4))));
        m.Body.OptimizeMacros();
    }

    private static MethodDefinition TriggerPicker(MethodDefinition input)
    {
        return input.DeclaringType.Methods.Single(m => m.Name == "FindInteractable" &&
            m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "JigLibX.Geometry.Segment&");
    }

    private static void InstallRearTrigger(MethodDefinition input, AssemblyDefinition mod, VariableDefinition usable)
    {
        var pick = TriggerPicker(input);
        EnsureUnmodified(pick);
        pick.Body.SimplifyMacros();
        var distance = pick.Body.Instructions.Single(i =>
            AimCall(i,"JigLibX.Geometry.Distance","PointSegmentDistanceSq"));
        var locator = distance.Next.Next.Next;
        if (distance.Previous.OpCode != OpCodes.Ldobj || locator.OpCode != OpCodes.Ldloca ||
            !AimField(locator.Next,OpCodes.Ldfld,"Radius") ||
            ((VariableDefinition)locator.Operand).VariableType.FullName != "Magicka.Levels.Locator")
            throw new InvalidOperationException("Unexpected trigger distance");
        var il = pick.Body.GetILProcessor();
        il.InsertBefore(distance,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(distance,il.Create(OpCodes.Ldloca,(VariableDefinition)locator.Operand));
        il.InsertBefore(distance,il.Create(OpCodes.Ldfld,(FieldReference)locator.Next.Operand));
        distance.Operand = input.Module.ImportReference(GetHook(mod,"TriggerDistance",4));
        pick.Body.OptimizeMacros();

        // Resolve only the final Shift branch, after this tick's native range checks.
        var release = input.Body.Instructions.First(i =>
            AimCall(i,"Magicka.GameLogic.Entities.Avatar","ForceReleased"));
        var shift = release.Previous.Previous.Previous.Previous;
        if (shift.OpCode != OpCodes.Ldloc || shift.Next.OpCode != OpCodes.Brfalse ||
            ((VariableDefinition)shift.Operand).VariableType.MetadataType != MetadataType.Boolean ||
            !AimCall(shift.Previous.Previous,"Magicka.GameLogic.GameStates.PlayState","get_IsInCutscene"))
            throw new InvalidOperationException("Unexpected weapon guard");
        il = input.Body.GetILProcessor();
        var check = il.Create(OpCodes.Ldloc,usable);
        il.InsertAfter(shift,check);
        il.InsertAfter(check,il.Create(OpCodes.Call,input.Module.ImportReference(GetHook(mod,"ResolveRearPress",2))));
    }

    private static void InstallNativeMouseRouting(MethodDefinition input, AssemblyDefinition mod)
    {
        input.Body.SimplifyMacros();
        var il = input.Body.GetILProcessor();
        int directions = 0, moves = 0, warps = 0, visibility = 0;
        int buttons = 0, targetQueries = 0, boostIcons = 0;
        int elements = 0, shortcuts = 0;
        var elementQuery = input.Module.ImportReference(GetHook(mod, "RouteElement", 2));
        var shortcutQuery = input.Module.ImportReference(GetHook(mod, "RouteShortcut", 2));
        // Replace only the label lookup for a ready native magick. Keep
        // NotifierButton.Show, its visibility guards and all other UI intact.
        var label = input.Body.Instructions.Single(i =>
            AimCall(i,"Magicka.Localization.LanguageManager","GetString") &&
            i.Previous.OpCode == OpCodes.Ldelem_I4 &&
            AimCall(i.Previous.Previous,"Magicka.GameLogic.Entities.Avatar","get_MagickType") &&
            AimField(i.Previous.Previous.Previous.Previous.Previous,OpCodes.Ldsfld,"NAME_LOCALIZATION"));
        label.OpCode = OpCodes.Call;
        label.Operand = input.Module.ImportReference(GetHook(mod,"ReadyMagickName",2));
        var glyphs = input.Module.GetType("Magicka.ButtonChar").Fields;
        int spaceIcon = Convert.ToInt32(glyphs.Single(f => f.Name == "SpaceBar").Constant);
        int noIcon = Convert.ToInt32(glyphs.Single(f => f.Name == "None").Constant);
        var routeButton = input.Module.ImportReference(GetHook(mod, "RouteButton", 3));
        foreach (var instruction in input.Body.Instructions.ToList())
        {
            var call = instruction.Operand as MethodReference;
            if (call == null) continue;
            if (call.Name == "Show" && call.DeclaringType.FullName == "Magicka.Graphics.NotifierButton" &&
                call.Parameters.Count == 3 && call.Parameters[1].ParameterType.FullName == "Magicka.ButtonChar")
            {
                var button = instruction.Previous.Previous;
                if (button.OpCode == OpCodes.Ldc_I4 && (int)button.Operand == spaceIcon)
                {
                    var empty = il.Create(OpCodes.Ldc_I4, noIcon);
                    il.InsertAfter(button, empty);
                    il.InsertAfter(empty, il.Create(OpCodes.Call,
                        input.Module.ImportReference(GetHook(mod, "BoostButtonIcon", 2))));
                    boostIcons++;
                }
            }
            if (call.DeclaringType == input.DeclaringType &&
                (call.Name == "IsDown" || call.Name == "IsPressed" || call.Name == "IsReleased") &&
                call.Parameters.Count == 2 && call.Parameters[0].ParameterType.FullName == "Magicka.KeyboardBindings")
            {
                var key = instruction.Previous.Previous;
                if (key.OpCode != OpCodes.Ldc_I4 || instruction.Previous.OpCode != OpCodes.Ldloca)
                    throw new InvalidOperationException("Unexpected controller query");
                int action = (int)key.Operand;
                if (call.Name == "IsPressed" && action >= 0 && action < 8)
                {
                    if ((elements & (1 << action)) != 0 || instruction.Next.OpCode != OpCodes.Brfalse)
                        throw new InvalidOperationException("Unexpected element input " + action);
                    var slot = il.Create(OpCodes.Ldc_I4, action);
                    il.InsertAfter(instruction, slot);
                    il.InsertAfter(slot, il.Create(OpCodes.Call, elementQuery));
                    elements |= 1 << action;
                }
                if (call.Name == "IsPressed" && (action == 10 || action == 15 || action == 16))
                {
                    var shortcut = il.Create(OpCodes.Ldc_I4, action);
                    il.InsertAfter(instruction, shortcut);
                    il.InsertAfter(shortcut, il.Create(OpCodes.Call, shortcutQuery));
                    shortcuts++;
                }
                if (action == 8 || action == 9 || action == 11 || action == 13)
                {
                    var binding = il.Create(OpCodes.Ldc_I4, action);
                    var edge = il.Create(OpCodes.Ldc_I4, call.Name == "IsPressed" ? 1 :
                        call.Name == "IsReleased" ? 2 : 0);
                    il.InsertAfter(instruction, binding);
                    il.InsertAfter(binding, edge);
                    var routed = il.Create(OpCodes.Call, routeButton);
                    il.InsertAfter(edge, routed);
                    // The non-weapon Move press guards !avatar.Chanting, then
                    // reads the exact bool that selects the native usable target.
                    // Locate the local by its use, not by an assumed slot number.
                    if (action == 11 && call.Name == "IsPressed")
                    {
                        var guard = routed.Next.Next.Next.Next;
                        var getter = guard.Operand as MethodReference;
                        if (getter != null && getter.Name == "get_Chanting")
                        {
                            var flag = guard.Next.Next;
                            var local = flag.Operand as VariableDefinition;
                            if (routed.Next.OpCode != OpCodes.Brfalse || guard.Next.OpCode != OpCodes.Brtrue ||
                                flag.OpCode != OpCodes.Ldloc || local == null ||
                                local.VariableType.MetadataType != MetadataType.Boolean ||
                                flag.Next.OpCode != OpCodes.Brfalse)
                                throw new InvalidOperationException("Unexpected interaction guard");
                            var target = il.Create(OpCodes.Ldloc, local);
                            il.InsertAfter(routed, target);
                            il.InsertAfter(target, il.Create(OpCodes.Call,
                                input.Module.ImportReference(GetHook(mod, "RouteUse", 2))));
                            InstallRearTrigger(input,mod,local);
                            targetQueries++;
                        }
                    }
                    buttons++;
                }
            }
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
        if (boostIcons != 2) throw new InvalidOperationException("Unexpected boost prompts: " + boostIcons);
        if (targetQueries != 1) throw new InvalidOperationException("Unexpected interaction branch count: " + targetQueries);
        if (buttons != 12) throw new InvalidOperationException("Unexpected FPS action routes: " + buttons);
        if (elements != 255 || shortcuts != 3)
            throw new InvalidOperationException("Unexpected element/shortcut routes " + elements + "/" + shortcuts);
        Console.WriteLine("FPS button queries routed: " + buttons);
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

    private static void InstallNativeFocus(AssemblyDefinition game, AssemblyDefinition mod)
    {
        const string special = "Magicka.GameLogic.Entities.Abilities.SpecialAbilities.";
        var hook = game.MainModule.ImportReference(GetHook(mod, "NativeFocusCamera", 1));
        foreach (var method in new[] {
            GetMethod(game, "Magicka.GameLogic.GameStates.PlayState", "BeginCutscene", 3),
            GetMethod(game, "Magicka.GameLogic.Entities.Bosses.Grimnir", "UpdateBoss", 3),
            GetMethod(game, special + "SummonDeath", "Execute", 1),
            GetMethod(game, special + "Rain", "Execute", 0),
            GetMethod(game, special + "Rain", "Update", 2),
            GetMethod(game, special + "HealingRain", "Execute", 0),
            GetMethod(game, special + "HealingRain", "Update", 2)
        })
        {
            EnsureUnmodified(method);
            var code = method.Body.Instructions;
            var offset = code.Single(i => i.OpCode == OpCodes.Ldsfld &&
                ((FieldReference)i.Operand).FullName ==
                "Microsoft.Xna.Framework.Vector3 Magicka.Graphics.MagickCamera::CAMERAOFFSET");
            var read = code.Single(i => i.OpCode == OpCodes.Callvirt &&
                ((MethodReference)i.Operand).FullName ==
                "Microsoft.Xna.Framework.Vector3 PolygonHead.Camera::get_Position()");
            if (Math.Abs(read.Offset - offset.Offset) > 24 ||
                (read.Previous.OpCode != OpCodes.Ldfld && read.Previous.OpCode != OpCodes.Callvirt) ||
                (read.Previous.OpCode == OpCodes.Ldfld ?
                    ((FieldReference)read.Previous.Operand).FieldType.FullName :
                    ((MethodReference)read.Previous.Operand).ReturnType.FullName) !=
                    "Magicka.Graphics.MagickCamera")
                throw new InvalidOperationException("Unexpected camera source in " + method.FullName);
            // Same stack signature, leave the game's own offset math intact.
            read.OpCode = OpCodes.Call;
            read.Operand = hook;
        }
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

    // Suppress only the hidden owner's extra draw submissions. Keep timers,
    // transforms and lighting intact. Skipping the world ribbon also bypasses
    // its zero-length projection in PreRenderUpdate. ChargeStrip checks length.
    private static void InstallLocalTrailGuard(MethodDefinition method, string data, MethodReference hide)
    {
        method.Body.SimplifyMacros();
        var call = method.Body.Instructions.Single(i =>
            AimCall(i,"PolygonHead.Scene","AddRenderableAdditiveObject") &&
            i.Previous.OpCode == OpCodes.Ldloc &&
            ((VariableDefinition)i.Previous.Operand).VariableType.FullName ==
                method.DeclaringType.FullName + "/" + data);
        var first = call.Previous.Previous.Previous.Previous.Previous;
        if (first.OpCode != OpCodes.Ldarg || first.Operand != method.Body.ThisParameter ||
            !AimField(first.Next,OpCodes.Ldfld,"mPlayState") ||
            !AimCall(first.Next.Next,"Magicka.GameLogic.GameStates.GameState","get_Scene") ||
            call.Previous.Previous.OpCode != OpCodes.Ldarg ||
            call.Previous.Previous.Operand != method.Parameters[0] ||
            call.Next.OpCode != OpCodes.Br)
            throw new InvalidOperationException("Unexpected queue layout for " + data);
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first,il.Create(OpCodes.Call,hide));
        il.InsertBefore(first,il.Create(OpCodes.Brtrue,call.Next));
        method.Body.OptimizeMacros();
    }

    // Avatar.Update queues a second, depth-tested silhouette independently
    // of Character.UpdateRenderData. Keep the targeting projection untouched.
    private static void InstallAvatarOutlineHook(MethodDefinition method, MethodReference hideBody)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        var projections = method.Body.Instructions.Where(i =>
            AimCall(i,"PolygonHead.Scene","AddProjection")).ToArray();
        var call = projections.Single(i => i.Previous.OpCode == OpCodes.Ldloc &&
            ((VariableDefinition)i.Previous.Operand).VariableType.FullName ==
                "Magicka.GameLogic.Entities.Avatar/OutlineRenderData");
        var first = call.Previous.Previous.Previous.Previous.Previous;
        if (projections.Length != 2 || first.OpCode != OpCodes.Ldarg ||
            first.Operand != method.Body.ThisParameter ||
            !AimField(first.Next,OpCodes.Ldfld,"mPlayState") ||
            !AimCall(first.Next.Next,"Magicka.GameLogic.GameStates.GameState","get_Scene") ||
            call.Previous.Previous.OpCode != OpCodes.Ldarg ||
            call.Previous.Previous.Operand != method.Parameters[0])
            throw new InvalidOperationException("Unexpected Avatar.Update projection layout");
        // Both branch endpoints have an empty evaluation stack.
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first,il.Create(OpCodes.Call,hideBody));
        il.InsertBefore(first,il.Create(OpCodes.Brtrue,call.Next));
        method.Body.OptimizeMacros();
        Console.WriteLine("Avatar.Update: local outline suppression=1, targeting unchanged");
    }

    // Branch only around the draw submission. In particular keep spell icon
    // animation, tome changes, shield decay/removal and other players intact.
    private static void InstallDamageCue(AssemblyDefinition game, AssemblyDefinition mod)
    {
        const string character = "Magicka.GameLogic.Entities.Character";
        var m = GetMethod(game,"Magicka.GameLogic.Entities.Avatar","InternalDamage",5);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var hp = game.MainModule.GetType(character).Fields.Single(f => f.Name == "mHitPoints" &&
            f.IsFamily && f.FieldType.MetadataType == MetadataType.Single);
        var apply = m.Body.Instructions.Single(i => AimCall(i,character,"InternalDamage"));
        var result = apply.Next.Operand as VariableDefinition;
        if (m.Parameters[0].ParameterType.FullName != "Magicka.GameLogic.Damage" ||
            m.Parameters[1].ParameterType.FullName != "Magicka.GameLogic.Entities.Entity" ||
            m.Parameters[3].ParameterType.FullName != AimVec || apply.Next.OpCode != OpCodes.Stloc ||
            result == null || result.VariableType.FullName != "Magicka.DamageResult")
            throw new InvalidOperationException("Unexpected local damage site");
        var before = new VariableDefinition(m.Module.TypeSystem.Single);
        m.Body.Variables.Add(before);
        var il = m.Body.GetILProcessor();
        var entry = m.Body.Instructions.First();
        il.InsertBefore(entry,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(entry,il.Create(OpCodes.Ldfld,hp));
        il.InsertBefore(entry,il.Create(OpCodes.Stloc,before));
        var at = apply.Next.Next;
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg,m.Parameters[1]));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg,m.Parameters[3]));
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,before));
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,result));
        AimMode(game,il,at);
        il.InsertBefore(at,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"DamageTaken",6))));
        m.Body.OptimizeMacros();
    }

    private const string ElementHud = "Magicka.GameLogic.UI.KeyboardHUD/RenderData";

    private static void InstallElementKeys(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var draw = GetMethod(game,ElementHud,"Draw",1);
        var icon = GetMethod(game,ElementHud,"DrawIcon",4);
        EnsureUnmodified(draw);
        EnsureUnmodified(icon);
        icon.Body.SimplifyMacros();
        var code = icon.Body.Instructions;
        var color = code.Single(i => AimCall(i,"PolygonHead.Effects.GUIBasicEffect","set_Color"));
        // Community Patch delegates the icon loop and label rendering to helpers.
        // Remap the label argument there, leaving the glyph cache and UI scaling intact.
        var label = code.SingleOrDefault(i => AimCall(i,ElementHud,"CommunityPatchDrawLabel"));
        var glyph = label == null ? code.Single(i => AimField(i,OpCodes.Ldfld,"mKeyTexts")).Next
                                  : label.Previous;
        var loop = draw;
        if (draw.Body.Instructions.Any(i => AimCall(i,ElementHud,"CommunityPatchDrawIcons")))
            loop = GetMethod(game,ElementHud,"CommunityPatchDrawIcons",0);
        if (loop.Body.Instructions.Count(i => AimCall(i,ElementHud,"DrawIcon")) != 8 ||
            icon.Parameters[1].ParameterType.MetadataType != MetadataType.Int32 ||
            color.Previous.OpCode != OpCodes.Newobj || color.Offset >= glyph.Offset ||
            ((MethodReference)color.Previous.Operand).DeclaringType.FullName != "Microsoft.Xna.Framework.Vector4" ||
            glyph.OpCode != OpCodes.Ldarg || glyph.Operand != icon.Parameters[1] ||
            (label == null ? glyph.Next.OpCode != OpCodes.Ldelem_Ref :
                ((MethodReference)label.Operand).Parameters.Count != 1 ||
                ((MethodReference)label.Operand).Parameters[0].ParameterType.MetadataType != MetadataType.Int32))
            throw new InvalidOperationException("Unexpected keyboard element HUD");

        var layer = new FieldDefinition("mFpsUpperKeys",FieldAttributes.Private,game.MainModule.TypeSystem.Boolean);
        draw.DeclaringType.Fields.Add(layer);
        var pre = draw.Body.GetILProcessor();
        var at = draw.Body.Instructions.First();
        pre.InsertBefore(at,pre.Create(OpCodes.Ldarg_0));
        pre.InsertBefore(at,pre.Create(OpCodes.Call,game.MainModule.ImportReference(GetHook(mod,"ShowUpperElementKeys",0))));
        pre.InsertBefore(at,pre.Create(OpCodes.Stfld,layer));

        // Keep the original icon, texture and cooldown indices. Only change
        // the transient RGB and the final lookup into the native text cache.
        var text = new VariableDefinition(game.MainModule.TypeSystem.Int32);
        icon.Body.Variables.Add(text);
        var il = icon.Body.GetILProcessor();
        il.InsertBefore(color,il.Create(OpCodes.Ldarg,icon.Parameters[1]));
        il.InsertBefore(color,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(color,il.Create(OpCodes.Ldfld,layer));
        il.InsertBefore(color,il.Create(OpCodes.Ldloca,text));
        il.InsertBefore(color,il.Create(OpCodes.Call,game.MainModule.ImportReference(GetHook(mod,"ElementKeyColor",4))));
        glyph.OpCode = OpCodes.Ldloc;
        glyph.Operand = text;
        icon.Body.OptimizeMacros();
    }

    private const string WorldBars = "Magicka.GameLogic.UI.Healthbars/RenderData";
    private const string WorldNumbers = "Magicka.GameLogic.UI.FloatingTextManager/RenderData";

    private static void InstallWorldIndicators(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var hook = game.MainModule.ImportReference(GetHook(mod,"VisibleWorldIndicators",10));
        foreach (string type in new[] { WorldBars, WorldNumbers })
        {
            bool bars = type == WorldBars;
            var prepare = GetMethod(game,type,"PreRenderUpdate",5);
            var draw = GetMethod(game,type,"Draw",1);
            EnsureUnmodified(prepare);
            EnsureUnmodified(draw);
            var owner = draw.DeclaringType;
            var vp = prepare.Parameters[2];
            if (vp.ParameterType.FullName != "Microsoft.Xna.Framework.Matrix&" ||
                owner.Fields.Any(f => f.Name == "mFpsIndicatorProjection"))
                throw new InvalidOperationException("Unexpected indicator projection in " + type);

            // Each render-data channel owns its own camera matrix. Do not query
            // the next logic frame's camera or read back an EffectParameter.
            var matrix = new FieldDefinition("mFpsIndicatorProjection", FieldAttributes.Private,
                ((ByReferenceType)vp.ParameterType).ElementType);
            owner.Fields.Add(matrix);
            var save = prepare.Body.GetILProcessor();
            var entry = prepare.Body.Instructions.First();
            save.InsertBefore(entry,save.Create(OpCodes.Ldarg_0));
            save.InsertBefore(entry,save.Create(OpCodes.Ldarg,vp));
            save.InsertBefore(entry,save.Create(OpCodes.Ldobj,matrix.FieldType));
            save.InsertBefore(entry,save.Create(OpCodes.Stfld,matrix));

            draw.Body.SimplifyMacros();
            var il = draw.Body.GetILProcessor();
            var code = draw.Body.Instructions;
            var index = draw.Body.Variables[0];
            var count = draw.Body.Variables[1];
            var copies = code.Where(i => AimCall(i,"System.Array","Copy")).ToArray();
            var advance = code.Single(i => i.OpCode == OpCodes.Ldloc && i.Operand == index &&
                i.Next.OpCode == OpCodes.Ldc_I4 && (int)i.Next.Operand == 40 &&
                i.Next.Next.OpCode == OpCodes.Add && i.Next.Next.Next.OpCode == OpCodes.Stloc &&
                i.Next.Next.Next.Operand == index);
            if (copies.Length != 4 || copies.Any(i => i.Previous.OpCode != OpCodes.Ldloc ||
                i.Previous.Operand != count) || copies[3].Offset >= advance.Offset ||
                !AimField(copies[3].Next.Next,OpCodes.Ldfld,"mEffect") ||
                count.VariableType.MetadataType != MetadataType.Int32 ||
                index.VariableType.MetadataType != MetadataType.Int32)
                throw new InvalidOperationException("Unexpected indicator batch in " + type);

            // Compact the four temporary arrays after Array.Copy and before
            // uploading the effect. Skip empty batches via the native increment.
            var at = copies[3].Next;
            il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(at,il.Create(OpCodes.Ldflda,matrix));
            il.InsertBefore(at,il.Create(OpCodes.Ldloc,count));
            il.InsertBefore(at,il.Create(OpCodes.Ldloc,index));
            string[] fields = { bars ? "mHealthbarsToDraw" : "mNrOfNumbers",
                "mWorldPositions","mBatchScales","mBatchColors",
                bars ? "mBatchOffsets" : "mBatchValues",
                bars ? "mBatchPositions" : null, bars ? null : "mBatchPositions" };
            for (int j = 0; j < fields.Length; ++j)
            {
                if (fields[j] == null) { il.InsertBefore(at,il.Create(OpCodes.Ldnull)); continue; }
                var field = owner.Fields.Single(f => f.Name == fields[j]);
                if (field.FieldType.FullName != hook.Parameters[j + 3].ParameterType.FullName)
                    throw new InvalidOperationException("Unexpected indicator field " + field.FullName);
                il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(at,il.Create(OpCodes.Ldfld,field));
            }
            il.InsertBefore(at,il.Create(OpCodes.Call,hook));
            il.InsertBefore(at,il.Create(OpCodes.Stloc,count));
            il.InsertBefore(at,il.Create(OpCodes.Ldloc,count));
            il.InsertBefore(at,il.Create(OpCodes.Brfalse,advance));
            draw.Body.OptimizeMacros();
        }
    }

    private static MethodDefinition FairyBox(AssemblyDefinition game)
    {
        return game.MainModule.GetType("Magicka.Graphics.TextBox").Methods.Single(m =>
            m.Name == "Initialize" && m.Parameters.Count == 7 &&
            m.Parameters[5].ParameterType.FullName == "System.Int32");
    }

    private static void InstallFairyCaption(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var box = FairyBox(game);
        EnsureUnmodified(box);
        box.Body.SimplifyMacros();
        var body = box.Body.Instructions;
        var line = body.Single(i => AimCall(i,"Magicka.Localization.LanguageManager","ParseReferences")).Next;
        var name = body.Single(i => AimCall(i,"PolygonHead.Text","SetText") &&
            AimField(i.Previous.Previous,OpCodes.Ldfld,"mOwnerName"));
        if (!AimField(line,OpCodes.Stfld,"mString") ||
            ((MethodReference)name.Operand).FullName != "System.Void PolygonHead.Text::SetText(System.String)")
            throw new InvalidOperationException("Unexpected fairy dialogue layout");
        var il = box.Body.GetILProcessor();
        var hook = game.MainModule.ImportReference(GetHook(mod,"FairyCaption",2));
        foreach (var target in new[]{line,name})
        {
            il.InsertBefore(target,il.Create(OpCodes.Ldarg,box.Parameters[5]));
            il.InsertBefore(target,il.Create(OpCodes.Call,hook));
        }
        box.Body.OptimizeMacros();
    }

    private static void InstallLocalDialog(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var update = GetMethod(game,"Magicka.Graphics.TextBox","Update",3);
        EnsureUnmodified(update);
        update.Body.SimplifyMacros();
        var il = update.Body.GetILProcessor();
        var submit = update.Body.Instructions.Single(i =>
            AimCall(i,"PolygonHead.Scene","AddRenderableGUIObject"));
        var data = submit.Previous.Operand as VariableDefinition;
        var at = submit.Previous.Previous.Previous.Previous;
        if (submit.Previous.OpCode != OpCodes.Ldloc || data == null ||
            data.VariableType.FullName != "Magicka.Graphics.TextBox/RenderData" ||
            at.OpCode != OpCodes.Ldarg || at.Operand != update.Body.ThisParameter ||
            !AimField(at.Next,OpCodes.Ldfld,"mScene") ||
            !AimField(at.Previous,OpCodes.Stfld,"Y"))
            throw new InvalidOperationException("Unexpected speech box submission");
        var type = data.VariableType.Resolve();
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        foreach (var name in new[] { "mSize", "mWorldPosition", "mIsScreenPos", "mForceOnScreen" })
        {
            var field = type.Fields.Single(f => f.Name == name);
            il.InsertBefore(at,il.Create(OpCodes.Ldloc,data));
            il.InsertBefore(at,il.Create(name == "mSize" ? OpCodes.Ldfld : OpCodes.Ldflda,field));
        }
        il.InsertBefore(at,il.Create(OpCodes.Call,
            game.MainModule.ImportReference(GetHook(mod,"PositionLocalDialog",5))));
        update.Body.OptimizeMacros();

        // The game clips forced dialog boxes after projecting them into
        // pixels. Insert only on the forced path. All other paths jump to ret.
        var project = type.Methods.Single(m => m.Name == "PreRenderUpdate" &&
            m.Parameters.Count == 5);
        EnsureUnmodified(project);
        project.Body.SimplifyMacros();
        var end = project.Body.Instructions.Single(i => i.OpCode == OpCodes.Ret);
        var forced = project.Body.Instructions.Single(i => AimField(i,OpCodes.Ldfld,"mForceOnScreen"));
        if (forced.Next.OpCode != OpCodes.Brfalse || forced.Next.Operand != end ||
            !AimField(end.Previous,OpCodes.Stfld,"Y") ||
            !AimCall(end.Previous.Previous,"System.Math","Min"))
            throw new InvalidOperationException("Unexpected world dialog projection");
        var renderIL = project.Body.GetILProcessor();
        foreach (var name in new[] { "mPosition", "mSize", "mIsScreenPos", "mShowName" })
        {
            var field = type.Fields.Single(f => f.Name == name);
            renderIL.InsertBefore(end,renderIL.Create(OpCodes.Ldarg_0));
            renderIL.InsertBefore(end,renderIL.Create(name == "mPosition" ? OpCodes.Ldflda : OpCodes.Ldfld,field));
        }
        renderIL.InsertBefore(end,renderIL.Create(OpCodes.Call,
            game.MainModule.ImportReference(GetHook(mod,"AvoidSpellIcons",4))));
        project.Body.OptimizeMacros();
    }

    private static void InstallLocalWorldHud(AssemblyDefinition game, MethodReference hook)
    {
        const string bars = "Magicka.GameLogic.UI.Healthbars";
        const string icons = "Magicka.GameLogic.UI.IconRenderer";
        const string shield = "Magicka.GameLogic.Entities.Character/SelfShield";
        foreach (string type in new[] { "Magicka.GameLogic.Entities.Avatar", shield, icons })
        {
            var method = GetMethod(game,type,"Update",2);
            if (type != "Magicka.GameLogic.Entities.Avatar") EnsureUnmodified(method);
            method.Body.SimplifyMacros();
            var code = method.Body.Instructions;
            var il = method.Body.GetILProcessor();
            var first = code.Single(i => AimCall(i,type == icons ?
                "Magicka.GameLogic.GameStates.GameStateManager" : bars,"get_Instance"));
            var call = code.Single(i => type == icons ?
                AimCall(i,"PolygonHead.Scene","AddRenderableGUIObject") : AimCall(i,bars,"AddHealthBar"));
            if (first.Offset >= call.Offset || ((MethodReference)call.Operand).ReturnType.FullName != "System.Void")
                throw new InvalidOperationException("Unexpected world HUD layout: " + type);
            Instruction owner;
            if (type == icons)
            {
                var store = code.Single(i => AimCall(i,"Magicka.GameLogic.Player","get_Avatar")).Next;
                if (store.OpCode != OpCodes.Stloc || store.Offset >= first.Offset ||
                    ((VariableDefinition)store.Operand).VariableType.FullName != "Magicka.GameLogic.Entities.Avatar")
                    throw new InvalidOperationException("Unexpected IconRenderer owner");
                owner = il.Create(OpCodes.Ldloc,(VariableDefinition)store.Operand);
            }
            else owner = il.Create(type == shield ? OpCodes.Ldarg_1 : OpCodes.Ldarg_0);
            il.InsertBefore(first,owner);
            il.InsertBefore(first,il.Create(OpCodes.Call,hook));
            il.InsertBefore(first,il.Create(OpCodes.Brtrue,call.Next));
            method.Body.OptimizeMacros();
        }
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
        // Earth, Ice and IcedEarth share a skinned shell. Carry the local FPS
        // decision on this character's current render channel. Keep the queue,
        // DrawShadow, normal shield and all combat/status updates intact.
        var shell = method.DeclaringType.NestedTypes.Single(t => t.Name == "BarrierSkinRenderData");
        var local = method.Body.Variables.Single(v => v.VariableType.FullName == shell.FullName);
        var store = method.Body.Instructions.Single(i => i.OpCode == OpCodes.Stloc && i.Operand == local);
        if (store.Previous.OpCode != OpCodes.Ldelem_Ref)
            throw new InvalidOperationException("Unexpected armor render channel");
        var hidden = new FieldDefinition("HideFpsShell", FieldAttributes.Assembly, method.Module.TypeSystem.Boolean);
        shell.Fields.Add(hidden);
        processor.InsertBefore(store, processor.Create(OpCodes.Dup));
        processor.InsertBefore(store, processor.Create(OpCodes.Ldarg_0));
        processor.InsertBefore(store, processor.Create(OpCodes.Call, hook));
        processor.InsertBefore(store, processor.Create(OpCodes.Stfld, hidden));

        var draw = shell.Methods.Single(m => m.Name == "Draw" && m.Parameters.Count == 2);
        var il = draw.Body.GetILProcessor();
        var first = draw.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldfld, hidden));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
        il.InsertBefore(first, il.Create(OpCodes.Ret));

        // DrawDepth and DrawShadows both invoke DrawShadow. Skip only the
        // former for the hidden local shell. Its animated forearm otherwise
        // cuts a hole in the native sky map and soft particles during casts.
        // Scene.DrawDepth rejects negative techniques, also within batches.
        var depth = new MethodDefinition("get_DepthTechnique", MethodAttributes.Public |
            MethodAttributes.HideBySig | MethodAttributes.Virtual | MethodAttributes.SpecialName,
            method.Module.TypeSystem.Int32);
        shell.Methods.Add(depth);
        shell.Properties.Add(new PropertyDefinition("DepthTechnique", PropertyAttributes.None,
            method.Module.TypeSystem.Int32) { GetMethod = depth });
        var inherited = new MethodReference(depth.Name, depth.ReturnType, shell.BaseType) { HasThis = true };
        var body = depth.Body.GetILProcessor();
        var original = body.Create(OpCodes.Ldarg_0);
        body.Emit(OpCodes.Ldarg_0);
        body.Emit(OpCodes.Ldfld, hidden);
        body.Emit(OpCodes.Brfalse_S, original);
        body.Emit(OpCodes.Ldc_I4_M1);
        body.Emit(OpCodes.Ret);
        body.Append(original);
        body.Emit(OpCodes.Call, inherited);
        body.Emit(OpCodes.Ret);
        method.Body.OptimizeMacros();
        Console.WriteLine("Character.UpdateRenderData: body queues=2, armor draw guard=1, armor depth guard=1");
    }

    // Suppress the original world-mesh enqueue for the local avatar's equipped
    // items (weapon slot 0, staff slot 1) while the FPS camera is active.
    // Never skips Item.Update: spell attachment, cooldowns and physics run as normal.
    // The highlight (additive) queue is suppressed by the same logic so the
    // golden equipment glow does not float at the player's death position.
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
            throw new InvalidOperationException(
                "Unexpected native Pickable.Update AddRenderable site count: " + calls.Count);
        var il = method.Body.GetILProcessor();
        foreach (var call in calls)
        {
            var after = call.Next;
            // Stack before Scene.AddRenderable*: Scene, DataChannel, RenderData (== item self).
            // Ldarg_0 pushes the Pickable 'this' (the Item) for the hook to inspect.
            il.InsertBefore(call, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(call, il.Create(OpCodes.Call, hook));
            il.InsertBefore(call, il.Create(OpCodes.Brfalse, call)); // false → proceed normally
            il.InsertBefore(call, il.Create(OpCodes.Pop));           // discard RenderData
            il.InsertBefore(call, il.Create(OpCodes.Pop));           // discard DataChannel
            il.InsertBefore(call, il.Create(OpCodes.Pop));           // discard Scene
            il.InsertBefore(call, il.Create(OpCodes.Br, after));     // skip AddRenderable*
        }
        method.Body.OptimizeMacros();
        Console.WriteLine("Pickable.Update: local equipped world/outline suppression hooks=2");
    }

    private const string AimRailType = "Magicka.GameLogic.Spells.SpellEffects.RailGunSpell";
    private const string AimProjectileType = "Magicka.GameLogic.Spells.SpellEffects.ProjectileSpell";
    private const string AimItemType = "Magicka.GameLogic.Entities.Items.Item";
    private const string AimVec = "Microsoft.Xna.Framework.Vector3";

    private static bool AimCall(Instruction ins, string owner, string name)
    {
        MethodReference m = ins.Operand as MethodReference;
        return m != null && (ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt) &&
            m.Name == name && m.DeclaringType.FullName == owner;
    }

    private static bool AimField(Instruction ins, OpCode op, string name)
    {
        FieldReference f = ins.Operand as FieldReference;
        return ins.OpCode == op && f != null && f.Name == name;
    }

    private static VariableDefinition AimVector(Instruction ins)
    {
        VariableDefinition v = ins.Operand as VariableDefinition;
        if (ins.OpCode != OpCodes.Ldloca || v == null || v.VariableType.FullName != AimVec)
            throw new InvalidOperationException("Unexpected aim vector " + ins);
        return v;
    }

    private static void AimMode(AssemblyDefinition game, ILProcessor il, Instruction at)
    {
        il.InsertBefore(at,il.Create(OpCodes.Call,
            GetMethod(game,"Magicka.Network.NetworkManager","get_Instance",0)));
        il.InsertBefore(at,il.Create(OpCodes.Callvirt,
            GetMethod(game,"Magicka.Network.NetworkManager","get_State",0)));
    }

    private static void InstallBeamAim(AssemblyDefinition game, AssemblyDefinition mod)
    {
        // Only the root force cast. Child beams, reflections and self effects
        // also use directions, but must never read the camera here.
        foreach (string name in new [] { "CastForce", "CastUpdate" })
        {
            var m = GetMethod(game,AimRailType,name,3);
            EnsureUnmodified(m);
            m.Body.SimplifyMacros();
            var at = m.Body.Instructions.Single(i =>
                AimCall(i,"Magicka.GameLogic.Entities.ISpellCaster","get_Direction") &&
                (name == "CastForce" ||
                 AimCall(i.Next,"Magicka.GameLogic.Spells.Railgun","set_Direction")));
            if (at.Previous.OpCode != OpCodes.Ldarg || at.Previous.Operand != m.Parameters[1])
                throw new InvalidOperationException("Unexpected rail owner");
            AimMode(game,m.Body.GetILProcessor(),at);
            at.OpCode = OpCodes.Call;
            at.Operand = m.Module.ImportReference(GetHook(mod,"AimBeam",2));
            m.Body.OptimizeMacros();
        }
    }

    private static void InstallSprayAim(AssemblyDefinition game, AssemblyDefinition mod)
    {
        foreach (string name in new [] { "Execute", "CastUpdate" })
        {
            bool execute = name == "Execute";
            var m = GetMethod(game,SprayType,name,execute ? 2 : 3);
            if (execute) EnsureUnmodified(m);
            else if (m.Body.Instructions.Count(i => AimCall(i,"MagickaFirstPerson.RuntimeHooks",
                "UpdateSprayVisual")) != 1)
                throw new InvalidOperationException("Install spray visual first");
            m.Body.SimplifyMacros();
            var il = m.Body.GetILProcessor();
            var code = m.Body.Instructions;
            // Execute clips against the level and shields. CastUpdate performs
            // an independent clip for effects and decals in the force branch.
            var at = execute ?
                code.Single(i => AimField(i,OpCodes.Stfld,"Origin")).Next :
                code.First(i => AimCall(i,"Microsoft.Xna.Framework.Matrix",
                                      "CreateWorld")).Previous.Previous.Previous.Previous;
            if ((execute && (at.Next.OpCode != OpCodes.Ldarg ||
                 at.Next.Operand != m.Parameters[1])) ||
                (!execute && !AimCall(at.Previous.Previous,AimVec,"get_Up")))
                throw new InvalidOperationException("Unexpected spray clip " + name);
            var v = AimVector(execute ? at : at.Next);
            il.InsertBefore(at,il.Create(OpCodes.Ldarg,m.Parameters[execute ? 0 : 1]));
            il.InsertBefore(at,il.Create(OpCodes.Ldloca,v));
            AimMode(game,il,at);
            il.InsertBefore(at,il.Create(OpCodes.Call,
                m.Module.ImportReference(GetHook(mod,"AimSpray",3))));
            if (execute)
            {
                var tilted = new VariableDefinition(m.Module.TypeSystem.Boolean);
                m.Body.Variables.Add(tilted);
                il.InsertBefore(at,il.Create(OpCodes.Stloc,tilted));
                var arcs = code.Where(i => AimCall(i,"Magicka.GameLogic.Entities.IDamageable",
                                                    "ArcIntersect")).ToArray();
                if (arcs.Length != 2) throw new InvalidOperationException("Unexpected spray arcs");
                foreach (var arc in arcs)
                {
                    il.InsertBefore(arc,il.Create(OpCodes.Ldloc,tilted));
                    arc.OpCode = OpCodes.Call;
                    arc.Operand = m.Module.ImportReference(GetHook(mod,"AimSprayArc",8));
                }
            }
            else il.InsertBefore(at,il.Create(OpCodes.Pop));
            m.Body.OptimizeMacros();
        }
    }

    private const string DreamBoss = "Magicka.GameLogic.Entities.Bosses.Grimnir";

    private const string CheckpointPlay = "Magicka.GameLogic.GameStates.PlayState";
    private static void InstallRuinCheckpoint(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,CheckpointPlay,"ApplyState",2);
        EnsureUnmodified(m);
        var checkpoint = m.DeclaringType.Fields.Single(f => f.Name == "mCheckpointState");
        var ret = m.Body.Instructions.Single(i => i.OpCode == OpCodes.Ret);
        if (!AimCall(ret.Previous,CheckpointPlay+"/State","ApplyState") ||
            checkpoint.FieldType.FullName != m.Parameters[0].ParameterType.FullName)
            throw new InvalidOperationException("Unexpected checkpoint restore");
        // Only a completed checkpoint load. A level reset uses mLevelStartState
        // and a combat fairy never calls PlayState.ApplyState.
        var il = m.Body.GetILProcessor();
        il.InsertBefore(ret,il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(ret,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(ret,il.Create(OpCodes.Ldfld,checkpoint));
        il.InsertBefore(ret,il.Create(OpCodes.Bne_Un_S,ret));
        il.InsertBefore(ret,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(ret,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"RuinCheckpoint",1))));
    }

    private static void InstallDreamArrival(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,DreamBoss,"TeleportPlayers",1);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var il = m.Body.GetILProcessor();
        var move = m.Body.Instructions.Single(i => AimCall(i,"JigLibX.Physics.Body","MoveTo"));
        var body = move.Previous.Previous.Previous;
        var ids = m.DeclaringType.Fields.Single(f => f.IsStatic && f.Name == "MINION_SPAWN_HASH");
        if (!AimCall(body,"Magicka.GameLogic.Entities.Entity","get_Body") ||
            !AimCall(body.Previous,"Magicka.GameLogic.Player","get_Avatar") ||
            move.Previous.OpCode != OpCodes.Ldloc || move.Previous.Previous.OpCode != OpCodes.Ldloc ||
            m.Parameters[0].ParameterType.MetadataType != MetadataType.Int32 ||
            !(ids.FieldType is ArrayType) || ((ArrayType)ids.FieldType).Rank != 2)
            throw new InvalidOperationException("Unexpected dream teleport layout");
        // Preserve the very same player on stack while native MoveTo runs.
        // Dead / inactive player branches keep targeting the loop increment.
        il.InsertBefore(body,il.Create(OpCodes.Dup));
        var after = move.Next;
        il.InsertBefore(after,il.Create(OpCodes.Ldarg,m.Parameters[0]));
        il.InsertBefore(after,il.Create(OpCodes.Ldsfld,ids));
        AimMode(game,il,after);
        il.InsertBefore(after,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"DreamArrival",4))));
        m.Body.OptimizeMacros();
    }

    private static void InstallMissileAim(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,AimProjectileType,"CastUpdate",3);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var il = m.Body.GetILProcessor();
        var code = m.Body.Instructions;
        var call = code.Single(i => AimCall(i,AimProjectileType,"SpawnMissile"));
        var args = code.Skip(code.IndexOf(call)-11).Take(11).ToArray();
        if (args[0].OpCode != OpCodes.Ldloca || args[1].OpCode != OpCodes.Ldarg ||
            args[1].Operand != m.Parameters[1] || args[2].OpCode != OpCodes.Ldc_R4 ||
            !AimField(args[6],OpCodes.Ldflda,"mSpell") ||
            !AimField(args[8],OpCodes.Ldfld,"mRadius") ||
            !AimField(args[10],OpCodes.Ldfld,"mNumTotalProjectiles"))
            throw new InvalidOperationException("Unexpected projectile arguments");
        var at = args[0];
        var castType = code.First(i => AimField(i,OpCodes.Ldfld,"mCastType"));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg,m.Parameters[1]));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldfld,(FieldReference)castType.Operand));
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,AimVector(args[3])));
        il.InsertBefore(at,il.Create(OpCodes.Ldloca,AimVector(args[4])));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldflda,(FieldReference)args[6].Operand));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldfld,(FieldReference)args[8].Operand));
        AimMode(game,il,at);
        il.InsertBefore(at,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"AimMissile",7))));
        // The native SpawnMissile has already populated the trail references.
        // Never skip the spawn or touch its source, direction, or damage.
        var after = call.Next;
        var missile = (VariableDefinition)args[0].Operand;
        if (missile.VariableType.FullName != "Magicka.GameLogic.Entities.MissileEntity")
            throw new InvalidOperationException("Unexpected projectile reference");
        il.InsertBefore(after,il.Create(OpCodes.Ldloc,missile));
        il.InsertBefore(after,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(after,il.Create(OpCodes.Ldfld,(FieldReference)args[10].Operand));
        AimMode(game,il,after);
        il.InsertBefore(after,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"IceVolleyVisual",3))));
        m.Body.OptimizeMacros();
    }

    private static void InstallPistolAim(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,AimItemType,"Update",2);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var il = m.Body.GetILProcessor();
        var code = m.Body.Instructions;
        // Initial shot only. Keep both random draws, FireShot recursion, portals,
        // deflection, target exclusion, tracer origin, clip and accuracy untouched.
        var accuracy = code.Single(i => AimField(i,OpCodes.Ldfld,"mGunCurrentAccuracy"));
        var at = accuracy.Previous.Previous;
        var shot = code.Single(i => AimCall(i,AimItemType,"FireShot"));
        var origin = AimVector(code[code.IndexOf(shot)-7]);
        var dir = AimVector(code[code.IndexOf(shot)-6]);
        if (at.OpCode != OpCodes.Ldc_R4 || !AimCall(at.Previous,AimVec,"Normalize") ||
            AimVector(at.Previous.Previous) != dir || code.IndexOf(shot) <= code.IndexOf(at))
            throw new InvalidOperationException("Unexpected weapon spread");
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,origin));
        il.InsertBefore(at,il.Create(OpCodes.Ldloca,dir));
        AimMode(game,il,at);
        il.InsertBefore(at,il.Create(OpCodes.Call,
            m.Module.ImportReference(GetHook(mod,"AimSpacePistol",4))));
        m.Body.OptimizeMacros();
    }

    private static void VerifyAim(AssemblyDefinition game, string type, string method,
        int args, string name, int count)
    {
        if (GetMethod(game,type,method,args).Body.Instructions.Count(i =>
            AimCall(i,"MagickaFirstPerson.RuntimeHooks",name)) != count)
            throw new InvalidOperationException("Missing " + name + " in " + type + "." + method);
    }

    private const string SprayType = "Magicka.GameLogic.Spells.SpellEffects.SpraySpell";
    private static void InstallSprayVisual(AssemblyDefinition game, AssemblyDefinition mod, bool start)
    {
        var m = GetMethod(game, SprayType, start ? "CastForce" : "CastUpdate", 3);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var call = m.Body.Instructions.Single(i => {
            var target = i.Operand as MethodReference;
            return target != null && target.DeclaringType.FullName == "Magicka.Graphics.EffectManager" &&
                target.Name == (start ? "StartEffect" : "UpdateOrientation") &&
                target.Parameters.Count == (start ? 4 : 2);
        });
        var first = start ? call.Previous.Previous.Previous : call.Previous;
        var local = first.Operand as VariableDefinition;
        string type = "Microsoft.Xna.Framework." + (start ? "Vector3" : "Matrix");
        if (m.Parameters[1].ParameterType.Name != "ISpellCaster" ||
            first.OpCode != OpCodes.Ldloca || local == null || local.VariableType.FullName != type ||
            (start && (first.Next.OpCode != OpCodes.Ldloca ||
              ((VariableDefinition)first.Next.Operand).VariableType.FullName != type)))
            throw new InvalidOperationException("Unexpected spray particle arguments in " + m.Name);
        var il = m.Body.GetILProcessor();
        // The original effect manager and its first argument are still on
        // the stack. Adjust only the local values passed to this renderer.
        il.InsertBefore(first, il.Create(OpCodes.Ldarg,m.Parameters[1]));
        il.InsertBefore(first, il.Create(OpCodes.Ldloca,local));
        if (start) il.InsertBefore(first,il.Create(OpCodes.Ldloca,(VariableDefinition)first.Next.Operand));
        var hook = GetHook(mod,start ? "StartSprayVisual" : "UpdateSprayVisual",start ? 3 : 2);
        il.InsertBefore(first,il.Create(OpCodes.Call,m.Module.ImportReference(hook)));
        m.Body.OptimizeMacros();
        Console.WriteLine("SpraySpell." + m.Name + " particle anchor=1");
    }

    private const string BlizzardDrawType = "Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Blizzard/RenderData";
    private static void InstallBlizzardSky(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,BlizzardDrawType,"Draw",7);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var fog = m.DeclaringType.Fields.Single(f => f.Name == "mEffect" &&
            f.FieldType.FullName == "PolygonHead.Effects.FogEffect");
        var draw = m.Body.Instructions.Single(i => AimCall(i,
            "Microsoft.Xna.Framework.Graphics.GraphicsDevice","DrawPrimitives"));
        var get = draw.Previous.Previous.Previous.Previous;
        if (!AimCall(get,"Microsoft.Xna.Framework.Graphics.Effect","get_GraphicsDevice") ||
            !AimField(get.Previous,OpCodes.Ldfld,"mEffect") ||
            draw.OpCode != OpCodes.Callvirt || draw.Previous.OpCode != OpCodes.Ldc_I4 ||
            (int)draw.Previous.Operand != 2 || draw.Previous.Previous.OpCode != OpCodes.Ldc_I4 ||
            (int)draw.Previous.Previous.Operand != 0 ||
            !AimCall(get.Previous.Previous.Previous,"Microsoft.Xna.Framework.Graphics.EffectPass","Begin"))
            throw new InvalidOperationException("Unexpected Blizzard pass layout");
        var il = m.Body.GetILProcessor();
        il.InsertBefore(draw,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(draw,il.Create(OpCodes.Ldfld,fog));
        draw.OpCode = OpCodes.Call;
        draw.Operand = m.Module.ImportReference(GetHook(mod,"DrawBlizzardFog",5));
        m.Body.OptimizeMacros();
    }

    private const string CastEffectType = "Magicka.GameLogic.Entities.AnimationActions.PlayEffect";
    private static void InstallThunderCast(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,CastEffectType,"InternalExecute",2);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var start = m.Body.Instructions.Single(i => AimCall(i,"Magicka.Graphics.EffectManager","StartEffect"));
        var token = start.Previous.Operand as VariableDefinition;
        var hash = start.Previous.Previous.Previous.Previous;
        if (m.Parameters[0].ParameterType.FullName != "Magicka.GameLogic.Entities.Character" ||
            token == null || start.Previous.OpCode != OpCodes.Ldloca ||
            token.VariableType.FullName != "Magicka.Graphics.VisualEffectReference" ||
            !AimField(hash,OpCodes.Ldfld,"mEffectHash") || start.Next.OpCode != OpCodes.Pop)
            throw new InvalidOperationException("Unexpected animation effect layout");
        var at = start.Next.Next;
        var il = m.Body.GetILProcessor();
        il.InsertBefore(at,il.Create(OpCodes.Ldarg,m.Parameters[0]));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldfld,(FieldReference)hash.Operand));
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,token));
        AimMode(game,il,at);
        il.InsertBefore(at,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"ThunderCastVisual",4))));
        m.Body.OptimizeMacros();
    }

    private const string ScriptFlash = "Magicka.Levels.Triggers.Actions.Flash";
    private const string ScreenFlash = "Magicka.Graphics.Flash";
    private static void InstallWeatherFlash(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var script = GetMethod(game,ScriptFlash,"Execute",0);
        var start = GetMethod(game,ScreenFlash,"Execute",2);
        var tick = GetMethod(game,ScreenFlash,"Update",2);
        EnsureUnmodified(script);
        EnsureUnmodified(start);
        EnsureUnmodified(tick);
        var get = script.Body.Instructions.Single(i => AimCall(i,ScreenFlash,"get_Instance"));
        var run = script.Body.Instructions.Single(i => AimCall(i,ScreenFlash,"Execute"));
        var write = tick.Body.Instructions.Single(i => i.OpCode == OpCodes.Stelem_R4);
        if (!AimField(run.Previous,OpCodes.Ldfld,"mDuration") || run.Next.OpCode != OpCodes.Ret ||
            get != script.Body.Instructions[0] || run.OpCode != OpCodes.Callvirt ||
            !start.Body.Instructions.Any(i => AimField(i,OpCodes.Stfld,"mTTL")) ||
            !tick.Body.Instructions.Any(i => AimField(i,OpCodes.Ldfld,"mIntensities")) ||
            write.Previous.OpCode != OpCodes.Mul || write.Previous.Previous.OpCode != OpCodes.Ldc_R4 ||
            (float)write.Previous.Previous.Operand != .75f)
            throw new InvalidOperationException("Unexpected screen flash layout");

        // All callers, including Thunderbolt, invalidate the old weather tag.
        var source = game.MainModule.ImportReference(GetHook(mod,"WeatherSource",2));
        var il = start.Body.GetILProcessor();
        var at = start.Body.Instructions[0];
        il.InsertBefore(at,il.Create(OpCodes.Ldnull));
        il.InsertBefore(at,il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(at,il.Create(OpCodes.Call,source));

        // Check for a pre-existing pulse before starting a scripted one.
        il = script.Body.GetILProcessor();
        var idle = new VariableDefinition(game.MainModule.TypeSystem.Boolean);
        script.Body.Variables.Add(idle);
        at = get.Next;
        il.InsertBefore(at,il.Create(OpCodes.Dup));
        il.InsertBefore(at,il.Create(OpCodes.Callvirt,GetMethod(game,ScreenFlash,"get_IsDead",0)));
        il.InsertBefore(at,il.Create(OpCodes.Stloc,idle));
        at = run.Next;
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,idle));
        il.InsertBefore(at,il.Create(OpCodes.Call,source));

        il = tick.Body.GetILProcessor();
        il.InsertBefore(write,il.Create(OpCodes.Call,
            game.MainModule.ImportReference(GetHook(mod,"WeatherBrightness",1))));
    }

    private const string DeathRingType = "Magicka.GameLogic.Entities.Bosses.Death/PreMultiDeathState";
    private static void InstallDeathRingFlash(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,DeathRingType,"OnEnter",1);
        EnsureUnmodified(m);
        var get = m.Body.Instructions.Single(i => AimCall(i,ScreenFlash,"get_Instance"));
        var run = m.Body.Instructions.Single(i => AimCall(i,ScreenFlash,"Execute"));
        var owner = get.Next.Next;
        if (get.Next.OpCode != OpCodes.Ldarg_1 || !AimField(owner,OpCodes.Ldfld,"mPlayState") ||
            ((FieldReference)owner.Operand).FieldType.FullName != "Magicka.GameLogic.GameStates.PlayState" ||
            !AimCall(owner.Next,"Magicka.GameLogic.GameStates.GameState","get_Scene") ||
            owner.Next.Next != run.Previous || run.Previous.OpCode != OpCodes.Ldc_R4 ||
            (float)run.Previous.Operand != .2f || run.OpCode != OpCodes.Callvirt)
            throw new InvalidOperationException("Unexpected Death ring warning layout");

        // Flash.Execute clears any prior tag. Never claim an overlapping pulse.
        var il = m.Body.GetILProcessor();
        var idle = new VariableDefinition(game.MainModule.TypeSystem.Boolean);
        m.Body.Variables.Add(idle);
        var at = get.Next;
        il.InsertBefore(at,il.Create(OpCodes.Dup));
        il.InsertBefore(at,il.Create(OpCodes.Callvirt,GetMethod(game,ScreenFlash,"get_IsDead",0)));
        il.InsertBefore(at,il.Create(OpCodes.Stloc,idle));
        at = run.Next;
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(at,il.Create(OpCodes.Ldfld,(FieldReference)owner.Operand));
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,idle));
        il.InsertBefore(at,il.Create(OpCodes.Call,game.MainModule.ImportReference(GetHook(mod,"DeathRingSource",2))));
    }

    private const string ThunderType = "Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Thunderbolt";
    private static void InstallThunderPulse(AssemblyDefinition game, AssemblyDefinition mod)
    {
        const string flash = "Magicka.Graphics.Flash";
        var m = GetMethod(game,ThunderType,"Execute",3);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var get = m.Body.Instructions.Single(i => AimCall(i,flash,"get_Instance"));
        var start = m.Body.Instructions.Single(i => AimCall(i,flash,"Execute"));
        var at = get.Next;
        if (m.Parameters[2].ParameterType.FullName != "Magicka.GameLogic.Entities.ISpellCaster" ||
            at.Next.Next.Next != start || start.Previous.OpCode != OpCodes.Ldc_R4 ||
            (float)start.Previous.Operand != .125f || start.OpCode != OpCodes.Callvirt)
            throw new InvalidOperationException("Unexpected Thunderbolt flash site");

        // Keep the receiver through the original call. A pre-existing
        // scripted flash on the shared singleton must retain stock behavior.
        var il = m.Body.GetILProcessor();
        var idle = new VariableDefinition(m.Module.TypeSystem.Boolean);
        m.Body.Variables.Add(idle);
        il.InsertBefore(at,il.Create(OpCodes.Dup));
        il.InsertBefore(at,il.Create(OpCodes.Dup));
        il.InsertBefore(at,il.Create(OpCodes.Callvirt,GetMethod(game,flash,"get_IsDead",0)));
        il.InsertBefore(at,il.Create(OpCodes.Stloc,idle));
        at = start.Next;
        il.InsertBefore(at,il.Create(OpCodes.Ldloc,idle));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg,m.Parameters[2]));
        AimMode(game,il,at);
        il.InsertBefore(at,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"ThunderPulse",4))));
        m.Body.OptimizeMacros();
    }

    private static void InstallNearArcane(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var type = game.MainModule.GetType("Magicka.GameLogic.Spells.Railgun");
        var m = type.Methods.Single(x => x.Name == "Initialize" && x.Parameters.Count == 6 &&
            x.Parameters[0].ParameterType.FullName == "Magicka.GameLogic.Entities.ISpellCaster");
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var il = m.Body.GetILProcessor();
        var hit = m.Body.Instructions.Single(i => AimField(i,OpCodes.Ldflda,"mHitEffect"));
        var hash = type.Fields.Single(f => f.IsStatic && f.Name == "ARCANEHITEFFECTHASH");
        if (!AimCall(hit.Next, "Magicka.Graphics.EffectManager", "StartEffect") ||
            hit.Next.Next.OpCode != OpCodes.Pop)
            throw new InvalidOperationException("Unexpected railgun impact layout");
        var at = hit.Next.Next.Next;
        il.InsertBefore(at,il.Create(OpCodes.Ldarg,m.Parameters[0]));
        il.InsertBefore(at,il.Create(OpCodes.Ldsfld,hash));
        il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(at,il.Create(OpCodes.Ldfld,(FieldReference)hit.Operand));
        AimMode(game,il,at);
        il.InsertBefore(at,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"NearArcaneVisual",4))));
        m.Body.OptimizeMacros();
    }

    // Bracket only the native contact call. Keep its original five arguments,
    // pop, order, and all hit/physics code. A nested call restores its parent.
    private static void InstallRailContact(MethodDefinition m, AssemblyDefinition mod)
    {
        var code = m.Body.Instructions;
        var hit = code.Single(i => AimCall(i,"Magicka.Helper","Damage"));
        var entry = code[code.IndexOf(hit)-7];
        var attacker = code[code.IndexOf(hit)-4];
        var contact = hit.Previous;
        var after = hit.Next.Next;
        const string entity = "Magicka.GameLogic.Entities.Entity";
        if (hit.Next.OpCode != OpCodes.Pop || entry.OpCode != OpCodes.Ldloc ||
            ((VariableDefinition)entry.Operand).VariableType.FullName != entity ||
            entry.Next.OpCode != OpCodes.Isinst ||
            ((TypeReference)entry.Next.Operand).FullName != "Magicka.GameLogic.Entities.IDamageable" ||
            entry.Next.Next.OpCode != OpCodes.Ldloc ||
            ((VariableDefinition)entry.Next.Next.Operand).VariableType.FullName != "Magicka.GameLogic.DamageCollection5" ||
            attacker.OpCode != OpCodes.Ldloc ||
            ((VariableDefinition)attacker.Operand).VariableType.FullName != entity ||
            !AimField(hit.Previous.Previous,OpCodes.Ldfld,"mTimeStamp") ||
            contact.OpCode != OpCodes.Ldloc || ((VariableDefinition)contact.Operand).VariableType.FullName != AimVec ||
            m.Body.HasExceptionHandlers)
            throw new InvalidOperationException("Unexpected rail damage site");
        var begin = m.Module.ImportReference(GetHook(mod,"BeginRailContact",5));
        var end = m.Module.ImportReference(GetHook(mod,"EndRailContact",1));
        var save = new VariableDefinition(begin.ReturnType);
        m.Body.Variables.Add(save);
        var il = m.Body.GetILProcessor();
        il.InsertBefore(entry,il.Create(OpCodes.Ldloc,(VariableDefinition)entry.Operand));
        il.InsertBefore(entry,il.Create(OpCodes.Ldloc,(VariableDefinition)attacker.Operand));
        il.InsertBefore(entry,il.Create(OpCodes.Ldloc,(VariableDefinition)contact.Operand));
        foreach (string field in new [] { "mPosition", "mDirection" })
        {
            il.InsertBefore(entry,il.Create(OpCodes.Ldarg,m.Body.ThisParameter));
            il.InsertBefore(entry,il.Create(OpCodes.Ldfld,m.DeclaringType.Fields.Single(f =>
                f.Name == field && f.FieldType.FullName == AimVec)));
        }
        il.InsertBefore(entry,il.Create(OpCodes.Call,begin));
        il.InsertBefore(entry,il.Create(OpCodes.Stloc,save));
        il.InsertBefore(after,il.Create(OpCodes.Leave,after));
        var cleanup = il.Create(OpCodes.Ldloc,save);
        il.InsertBefore(after,cleanup);
        il.InsertBefore(after,il.Create(OpCodes.Call,end));
        il.InsertBefore(after,il.Create(OpCodes.Endfinally));
        m.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Finally) {
            TryStart=entry, TryEnd=cleanup, HandlerStart=cleanup, HandlerEnd=after
        });
    }

    private static void InstallBeamVisual(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,"Magicka.GameLogic.Spells.Railgun","Update",2);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var il = m.Body.GetILProcessor();
        var code = m.Body.Instructions;
        var ownerCall = code.First(i => i.OpCode == OpCodes.Call &&
            ((MethodReference)i.Operand).Name == "GetFromHandle");
        var parentField = code.First(i => i.OpCode == OpCodes.Ldfld &&
            ((FieldReference)i.Operand).Name == "mParents");
        var src = code.Single(i => i.OpCode == OpCodes.Ldflda &&
            ((FieldReference)i.Operand).Name == "mSourceEffect");
        var cuts = code.Where(i => i.OpCode == OpCodes.Stfld &&
            ((FieldReference)i.Operand).Name == "Cut").ToList();
        if (cuts.Count != 2 || parentField.Next.OpCode != OpCodes.Callvirt ||
            ((MethodReference)parentField.Next.Operand).Name != "get_Count" ||
            code.IndexOf(ownerCall) >= code.IndexOf(src))
            throw new InvalidOperationException("Unexpected railgun renderer layout");
        var owner = new VariableDefinition(((MethodReference)ownerCall.Operand).ReturnType);
        m.Body.Variables.Add(owner);
        // The game already resolves the caster to obtain PlayState. Retain
        // that reference for this invocation only. Do not query another entity.
        var duplicate = il.Create(OpCodes.Dup);
        il.InsertAfter(ownerCall,duplicate);
        il.InsertAfter(duplicate,il.Create(OpCodes.Stloc,owner));
        var fields = new [] {"mPosition","mDirection","mLength"}.Select(
            name => m.DeclaringType.Fields.Single(f => f.Name == name)).ToArray();
        var locals = fields.Select(f => new VariableDefinition(f.FieldType)).ToArray();
        foreach (var v in locals) m.Body.Variables.Add(v);
        var hook = m.Module.ImportReference(GetHook(mod,"BeamVisual",5));
        // Only rewrite the particle/light submission and the two render
        // records. Locked and exploding beams skip the particle branch.
        foreach (var anchor in new [] {src,cuts[0],cuts[1]})
        {
            bool particles = anchor == src;
            var first = anchor.Next;
            var p = first;
            for (int k = 0; k < (particles ? 2 : 3); ++k)
            {
                if (!particles)
                {
                    if (p.OpCode != OpCodes.Ldloc) throw new InvalidOperationException("Beam render target");
                    p = p.Next;
                }
                if (p.OpCode != OpCodes.Ldarg || p.Operand != m.Body.ThisParameter ||
                    p.Next.OpCode != (particles ? OpCodes.Ldflda : OpCodes.Ldfld) ||
                    p.Next.Operand != fields[k])
                    throw new InvalidOperationException("Unexpected beam segment fields");
                p.OpCode = particles ? OpCodes.Ldloca : OpCodes.Ldloc;
                p.Operand = locals[k];
                p = p.Next;
                p.OpCode = OpCodes.Nop;
                p.Operand = null;
                p = particles ? p.Next : p.Next.Next;
            }
            if (particles)
            {
                // Lerp for the light starts at the same visual point. Do
                // not change the hit-effect position or its direction.
                var lerp = code.Skip(code.IndexOf(p)).First(i => i.OpCode == OpCodes.Call &&
                    ((MethodReference)i.Operand).Name == "Lerp");
                var light = lerp.Previous.Previous.Previous.Previous.Previous;
                if (light.OpCode != OpCodes.Ldflda || light.Operand != fields[0] ||
                    light.Previous.OpCode != OpCodes.Ldarg)
                    throw new InvalidOperationException("Unexpected beam light position");
                light.Previous.OpCode = OpCodes.Nop;
                light.Previous.Operand = null;
                light.OpCode = OpCodes.Ldloca;
                light.Operand = locals[0];
            }
            for (int n=0; n<3; ++n)
            {
                il.InsertBefore(first,il.Create(OpCodes.Ldarg,m.Body.ThisParameter));
                il.InsertBefore(first,il.Create(OpCodes.Ldfld,fields[n]));
                il.InsertBefore(first,il.Create(OpCodes.Stloc,locals[n]));
            }
            il.InsertBefore(first,il.Create(OpCodes.Ldloc,owner));
            il.InsertBefore(first,il.Create(OpCodes.Ldarg,m.Body.ThisParameter));
            il.InsertBefore(first,il.Create(OpCodes.Ldfld,(FieldReference)parentField.Operand));
            il.InsertBefore(first,il.Create(OpCodes.Callvirt,(MethodReference)parentField.Next.Operand));
            foreach (var v in locals) il.InsertBefore(first,il.Create(OpCodes.Ldloca,v));
            il.InsertBefore(first,il.Create(OpCodes.Call,hook));
        }
        InstallRailContact(m,mod);
        m.Body.OptimizeMacros();
        Console.WriteLine("Railgun.Update: source light and particle plus both beam renderers");
    }

    private const string BoltType = "Magicka.GameLogic.Spells.LightningBolt";
    private static void InstallBoltVisual(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,BoltType,"Cast",10);
        EnsureUnmodified(m);
        m.Body.SimplifyMacros();
        var il = m.Body.GetILProcessor();
        var calls = m.Body.Instructions.Where(i => {
            var f = i.Operand as MethodReference;
            return f != null && f.DeclaringType.FullName == BoltType && f.Name == "InitializeEffect";
        }).ToList();
        if (calls.Count != 2 || m.Parameters[1].ParameterType.FullName != "Microsoft.Xna.Framework.Vector3")
            throw new InvalidOperationException("Unexpected lightning layout");
        var start = new VariableDefinition(m.Parameters[1].ParameterType);
        var facing = new VariableDefinition(start.VariableType);
        m.Body.Variables.Add(start);
        m.Body.Variables.Add(facing);
        foreach (int count in new int[] {7,9})
        {
            // Both the hit and miss paths have finished target selection.
            // Pass copies to InitializeEffect. The original locals feed
            // recursive Cast and must retain the native values.
            bool hit = count == 9;
            var call = calls.Single(i => ((MethodReference)i.Operand).Parameters.Count == count);
            var source = call;
            for (int n=0;n<count;n++) source = source.Previous;
            var direction = source.Next;
            var target = direction.Next;
            if (source.OpCode != OpCodes.Ldarga || source.Operand != m.Parameters[1] ||
                (hit && (direction.OpCode != OpCodes.Ldloca || target.OpCode != OpCodes.Ldloca)) ||
                (!hit && (direction.OpCode != OpCodes.Ldarg || direction.Operand != m.Parameters[2])))
                throw new InvalidOperationException("Unexpected lightning effect inputs");
            il.InsertBefore(source,il.Create(OpCodes.Ldarg,m.Parameters[1]));
            il.InsertBefore(source,il.Create(OpCodes.Stloc,start));
            il.InsertBefore(source,hit ? il.Create(OpCodes.Ldloc,(VariableDefinition)direction.Operand)
                                       : il.Create(OpCodes.Ldarg,m.Parameters[2]));
            il.InsertBefore(source,il.Create(OpCodes.Stloc,facing));
            il.InsertBefore(source,il.Create(OpCodes.Ldarg,m.Parameters[0]));
            il.InsertBefore(source,il.Create(OpCodes.Ldloca,start));
            il.InsertBefore(source,il.Create(OpCodes.Ldloca,facing));
            il.InsertBefore(source,il.Create(OpCodes.Ldloc,hit ? (VariableDefinition)target.Operand : start));
            il.InsertBefore(source,il.Create(hit ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0));
            il.InsertBefore(source,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"BoltVisual",5))));
            source.OpCode = OpCodes.Ldloca;
            source.Operand = start;
            direction.OpCode = hit ? OpCodes.Ldloca : OpCodes.Ldloc;
            direction.Operand = facing;
        }
        m.Body.OptimizeMacros();
        Console.WriteLine("LightningBolt.Cast: first bolt visual anchors=2");
    }

    private static VariableDefinition[] InstallReticleDrawHook(MethodDefinition method,
        MethodReference hook)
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
        var renderCall = renderCalls[0];
        var target = (MethodReference)renderCall.Operand;
        if (target.Parameters.Count != 4 ||
            target.Parameters[0].ParameterType.FullName != "PolygonHead.Scene" ||
            target.Parameters[1].ParameterType.FullName != "PolygonHead.DataChannel" ||
            target.Parameters[2].ParameterType.FullName != "Microsoft.Xna.Framework.GameTime&" ||
            target.Parameters[3].ParameterType.FullName != "PolygonHead.Scene")
            throw new InvalidOperationException("Unexpected RenderScene signature");
        var args = target.Parameters.Select(p => new VariableDefinition(p.ParameterType)).ToArray();
        foreach (var local in args) method.Body.Variables.Add(local);
        method.Body.InitLocals = true;
        var processor = method.Body.GetILProcessor();
        for (int n = 3; n >= 0; n--)
            processor.InsertBefore(renderCall, processor.Create(OpCodes.Stloc, args[n]));
        var hudGame = processor.Create(OpCodes.Ldarg_0);
        processor.InsertAfter(renderCall, hudGame);
        processor.InsertAfter(hudGame, processor.Create(OpCodes.Call, hook));
        method.Body.OptimizeMacros();
        Console.WriteLine("Game.Draw: reticle after RenderScene=1");
        return args;
    }

    private static void InstallDeviceResetHook(MethodDefinition method,
        MethodReference reset, MethodReference renderReset)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        var processor = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        processor.InsertBefore(first, processor.Create(OpCodes.Call, renderReset));
        processor.InsertBefore(first, processor.Create(OpCodes.Call, reset));
        method.Body.OptimizeMacros();
        Console.WriteLine("Game.DeviceResetting: render diagnostics and native viewmodel reset hooks=2");
    }

    private static void InstallRenderCompletionHook(MethodDefinition method,
        MethodReference probe, MethodReference complete)
    {
        if (!method.HasBody) throw new InvalidOperationException("No IL body: " + method.FullName);
        if (method.Body.Instructions.Any(i =>
        {
            var called = i.Operand as MethodReference;
            return called != null &&
                called.DeclaringType.FullName == "MagickaFirstPerson.RuntimeHooks" &&
                (called.Name == "ProbeRenderFrame" || called.Name == "RenderFrameCompleted");
        }))
            throw new InvalidOperationException("Already instrumented: " + method.FullName);
        method.Body.SimplifyMacros();
        var nativeDraw = method.Body.Instructions.Where(i =>
        {
            var called = i.Operand as MethodReference;
            return called != null && called.Name == "Draw" &&
                called.DeclaringType.FullName == "Microsoft.Xna.Framework.Game" &&
                called.Parameters.Count == 1;
        }).ToList();
        if (nativeDraw.Count != 1)
            throw new InvalidOperationException("Expected one base Game.Draw call; found " + nativeDraw.Count);
        var processor = method.Body.GetILProcessor();
        var probeLoad = processor.Create(OpCodes.Ldarg_0);
        var probeCall = processor.Create(OpCodes.Call, probe);
        processor.InsertBefore(nativeDraw[0], probeLoad);
        processor.InsertBefore(nativeDraw[0], probeCall);
        var completeLoad = processor.Create(OpCodes.Ldarg_0);
        var completeCall = processor.Create(OpCodes.Call, complete);
        processor.InsertAfter(nativeDraw[0], completeLoad);
        processor.InsertAfter(completeLoad, completeCall);
        method.Body.OptimizeMacros();
        Console.WriteLine("Game.Draw: framebuffer probe and completed native Present path hooks=2");
    }

    private static void InstallPresentHook(MethodDefinition method, MethodReference present)
    {
        if (!method.HasBody) throw new InvalidOperationException("No IL body: " + method.FullName);
        if (method.Body.Instructions.Any(i =>
        {
            var called = i.Operand as MethodReference;
            return called != null && called.DeclaringType.FullName == "MagickaFirstPerson.RuntimeHooks" &&
                called.Name == "PresentFrame";
        }))
            throw new InvalidOperationException("Already instrumented: " + method.FullName);
        method.Body.SimplifyMacros();
        var nativeEndDraw = method.Body.Instructions.Where(i =>
        {
            var called = i.Operand as MethodReference;
            return called != null && called.Name == "EndDraw" &&
                called.DeclaringType.FullName == "Microsoft.Xna.Framework.Game" &&
                called.Parameters.Count == 0;
        }).ToList();
        if (nativeEndDraw.Count != 1)
            throw new InvalidOperationException("Expected one base Game.EndDraw call; found " + nativeEndDraw.Count);
        nativeEndDraw[0].Operand = present;
        method.Body.OptimizeMacros();
        Console.WriteLine("Game.Draw: native EndDraw replaced by instrumented single Present=1");
    }

    private static void InstallLogicCompletionHook(MethodDefinition method, MethodReference complete)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        Instruction lastReturn = null;
        foreach (var instruction in method.Body.Instructions)
            if (instruction.OpCode.Code == Mono.Cecil.Cil.Code.Ret) lastReturn = instruction;
        if (lastReturn == null)
            throw new InvalidOperationException("No ret found in " + method.FullName);
        var il = method.Body.GetILProcessor();
        il.InsertBefore(lastReturn, il.Create(OpCodes.Call, complete));
        method.Body.OptimizeMacros();
        Console.WriteLine("Game.Update: logic completion diagnostic hook=1");
    }

    private static void InstallGeometryDrawHook(MethodDefinition method,
        MethodReference hook, VariableDefinition[] args)
    {
        method.Body.SimplifyMacros();
        // Game.Draw has selected the channel and holds its GraphicsDevice lock.
        var calls = method.Body.Instructions.Where(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "RenderScene" &&
            ((MethodReference)i.Operand).DeclaringType.FullName == "PolygonHead.RenderManager").ToList();
        if (calls.Count != 1) throw new InvalidOperationException("Expected one RenderScene call");
        var call = calls[0];
        var target = (MethodReference)call.Operand;
        if (target.Parameters.Count != 4 || args.Length != 4)
            throw new InvalidOperationException("Unexpected RenderScene signature");
        var il = method.Body.GetILProcessor();
        il.InsertBefore(call, il.Create(OpCodes.Ldloc, args[0]));
        il.InsertBefore(call, il.Create(OpCodes.Ldloc, args[1]));
        il.InsertBefore(call, il.Create(OpCodes.Call, hook));
        foreach (var local in args) il.InsertBefore(call, il.Create(OpCodes.Ldloc, local));
        Console.WriteLine("Game.Draw: native level geometry before RenderScene hook=1");
    }

    // Cecil rebuilds the COFF header. All launch paths, including install.ps1
    // and manual offline builds, need the same x86 large-address-aware image.
    private static void WriteLargeAddressAware(AssemblyDefinition assembly, string output)
    {
        byte[] image;
        using (var buffer = new MemoryStream())
        {
            assembly.Write(buffer, new WriterParameters { WriteSymbols = false });
            image = buffer.ToArray();
        }
        int pe = BitConverter.ToInt32(image, 0x3c);
        if (BitConverter.ToUInt32(image, pe) != 0x4550 ||
            BitConverter.ToUInt16(image, pe + 4) != 0x14c ||
            BitConverter.ToUInt16(image, pe + 24) != 0x10b)
            throw new InvalidDataException("Expected an x86 PE32 image");
        image[pe + 22] |= 0x20; // IMAGE_FILE_LARGE_ADDRESS_AWARE
        int checksum = pe + 24 + 64;
        Array.Clear(image, checksum, 4);
        uint sum = 0;
        for (int i = 0; i < image.Length; i += 2)
        {
            sum += image[i];
            if (i + 1 < image.Length) sum += (uint)image[i + 1] << 8;
            sum = (sum & 0xffff) + (sum >> 16);
        }
        BitConverter.GetBytes(sum + (uint)image.Length).CopyTo(image, checksum);
        using (var file = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
            file.Write(image, 0, image.Length);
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

            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(source));
            resolver.AddSearchDirectory(Path.GetDirectoryName(runtime));
            using (var original = AssemblyDefinition.ReadAssembly(source,
                new ReaderParameters { AssemblyResolver = resolver, InMemory = true, ReadSymbols = false }))
            using (var mod = AssemblyDefinition.ReadAssembly(runtime,
                new ReaderParameters { AssemblyResolver = resolver, InMemory = true, ReadSymbols = false }))
            {
                if (original.MainModule.AssemblyReferences.Any(r => r.Name == "MagickaFirstPerson"))
                    throw new InvalidOperationException("Magicka FPS is already installed in this copy.");
                var before = original.MainModule.ImportReference(GetHook(mod, "BeforeInput", 1));
                var after = original.MainModule.ImportReference(GetHook(mod, "AfterInput", 2));
                var pick = original.MainModule.ImportReference(GetHook(mod, "TryFirstPersonPick", 3));
                var camera = original.MainModule.ImportReference(GetHook(mod, "CameraPose", 3));
                var hideBody = original.MainModule.ImportReference(GetHook(mod, "HideThirdPersonBody", 1));
                var hideItem = original.MainModule.ImportReference(GetHook(mod, "HideEquippedWorldItem", 1));
                var hands = original.MainModule.ImportReference(GetHook(mod, "Draw", 1,
                    "MagickaFirstPerson.HandsOverlay"));
                var nativeReset = original.MainModule.ImportReference(GetHook(mod, "Reset", 0,
                    "FirstPersonMod.Research.Hands.NativeHandsCandidate"));
                var renderReset = original.MainModule.ImportReference(GetHook(mod, "RenderDeviceResetting", 0));
                var renderProbe = original.MainModule.ImportReference(GetHook(mod, "ProbeRenderFrame", 1));
                var renderComplete = original.MainModule.ImportReference(GetHook(mod, "RenderFrameCompleted", 1));
                var presentFrame = original.MainModule.ImportReference(GetHook(mod, "PresentFrame", 1));
                var logicComplete = original.MainModule.ImportReference(GetHook(mod, "LogicUpdateCompleted", 0));
                InstallInputHooks(GetMethod(original,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "Update", 2),
                    before, after);
                InstallNativeMouseRouting(GetMethod(original,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "Update", 2), mod);
                InstallDoorReach(original,mod);
                // Keep the game counter untouched. Filter the one value read
                // by the condition, with access to the actual scene and mode.
                var testCounter = GetMethod(original, "Magicka.Levels.Triggers.Conditions.Counter", "InternalMet", 1);
                EnsureUnmodified(testCounter);
                var readCounter = testCounter.Body.Instructions.Single(i => i.OpCode == OpCodes.Callvirt &&
                    ((MethodReference)i.Operand).FullName == "System.Int32 Magicka.Levels.Level::GetCounterValue(System.Int32)");
                var saveValue = readCounter.Next;
                if (saveValue.OpCode != OpCodes.Stloc_0 || testCounter.Body.Variables[0].VariableType.MetadataType != MetadataType.Int32)
                    throw new InvalidOperationException("Unexpected counter condition layout");
                var counterIl = testCounter.Body.GetILProcessor();
                counterIl.InsertBefore(saveValue,counterIl.Create(OpCodes.Ldarg_0));
                counterIl.InsertBefore(saveValue,counterIl.Create(OpCodes.Call,
                    GetMethod(original,"Magicka.Network.NetworkManager","get_Instance",0)));
                counterIl.InsertBefore(saveValue,counterIl.Create(OpCodes.Callvirt,
                    GetMethod(original,"Magicka.Network.NetworkManager","get_State",0)));
                counterIl.InsertBefore(saveValue,counterIl.Create(OpCodes.Call,
                    original.MainModule.ImportReference(GetHook(mod,"TutorialProgress",3))));
                Console.WriteLine("Counter.InternalMet: offline castle return guard=1");
                // After conditions pass, before mHasTriggered and the repeat timer.
                var execute = GetMethod(original,"Magicka.Levels.Triggers.Trigger","Execute",2);
                EnsureUnmodified(execute);
                execute.Body.SimplifyMacros();
                var commit = execute.Body.Instructions.Single(i => i.OpCode == OpCodes.Stfld &&
                    ((FieldReference)i.Operand).Name == "mHasTriggered").Previous.Previous;
                var reject = commit.Previous.Operand as Instruction;
                if (commit.OpCode != OpCodes.Ldarg || commit.Operand != execute.Body.ThisParameter ||
                    commit.Previous.OpCode != OpCodes.Brfalse || reject == null || reject.OpCode != OpCodes.Ret)
                    throw new InvalidOperationException("Unexpected Trigger.Execute commit point");
                var exitIL = execute.Body.GetILProcessor();
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Ldarg_0));
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Ldfld,
                    execute.DeclaringType.Fields.Single(f => f.Name == "mIDString")));
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Ldarg_0));
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Ldfld,
                    execute.DeclaringType.Fields.Single(f => f.Name == "mGameScene")));
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Ldarg_2));
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Call,
                    GetMethod(original,"Magicka.Network.NetworkManager","get_Instance",0)));
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Callvirt,
                    GetMethod(original,"Magicka.Network.NetworkManager","get_State",0)));
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Call,
                    original.MainModule.ImportReference(GetHook(mod,"DeferVillageExit",4))));
                exitIL.InsertBefore(commit, exitIL.Create(OpCodes.Brtrue, reject));
                execute.Body.OptimizeMacros();
                Console.WriteLine("Trigger.Execute: offline village exit guard=1");
                // Only BottomRight uses a 5% vertical margin. Change its shared
                // centre before the native frame, text and key glyph read it.
                var hintDraw = GetMethod(original, "Magicka.Graphics.TutorialManager/HintRenderData", "Draw", 1);
                EnsureUnmodified(hintDraw);
                var hintBody = hintDraw.Body;
                hintBody.SimplifyMacros();
                var margin = hintBody.Instructions.Single(i => i.OpCode == OpCodes.Ldc_R4 &&
                    (float)i.Operand == .05f && i.Previous.OpCode == OpCodes.Conv_R4 &&
                    i.Previous.Previous.Operand is FieldReference &&
                    ((FieldReference)i.Previous.Previous.Operand).FullName == "System.Int32 Microsoft.Xna.Framework.Point::Y");
                var storeY = hintBody.Instructions.SkipWhile(i => i != margin).First(i => i.OpCode == OpCodes.Stloc);
                if (storeY.Operand != hintBody.Variables[3] || storeY.Previous.OpCode != OpCodes.Conv_R4 ||
                    hintBody.Variables[0].VariableType.FullName != "Microsoft.Xna.Framework.Vector2" ||
                    hintBody.Variables[1].VariableType.FullName != "Microsoft.Xna.Framework.Point" ||
                    hintBody.Variables[3].VariableType.MetadataType != MetadataType.Single)
                    throw new InvalidOperationException("Unexpected tutorial placement");
                var hudIl = hintBody.GetILProcessor();
                // Picking up a spell book uses Position.Top (screen height - 90%).
                var topMargin = hintBody.Instructions.Single(i => i.OpCode == OpCodes.Ldc_R4 &&
                    (float)i.Operand == .9f && i.Previous.OpCode == OpCodes.Conv_R4 &&
                    i.Previous.Previous.Operand is FieldReference &&
                    ((FieldReference)i.Previous.Previous.Operand).FullName == "System.Int32 Microsoft.Xna.Framework.Point::Y");
                var topY = hintBody.Instructions.SkipWhile(i => i != topMargin).First(i => i.OpCode == OpCodes.Stloc);
                if (topY.Operand != hintBody.Variables[3] || topY.Previous.OpCode != OpCodes.Conv_R4)
                    throw new InvalidOperationException("Unexpected spell-book hint placement");
                hudIl.InsertBefore(topY, hudIl.Create(OpCodes.Ldloc, hintBody.Variables[0]));
                hudIl.InsertBefore(topY, hudIl.Create(OpCodes.Ldloc, hintBody.Variables[1]));
                hudIl.InsertBefore(topY, hudIl.Create(OpCodes.Call,
                    original.MainModule.ImportReference(GetHook(mod, "TopHintY", 3))));
                hudIl.InsertBefore(storeY, hudIl.Create(OpCodes.Ldloc, hintBody.Variables[0]));
                hudIl.InsertBefore(storeY, hudIl.Create(OpCodes.Ldloc, hintBody.Variables[1]));
                hudIl.InsertBefore(storeY, hudIl.Create(OpCodes.Call,
                    original.MainModule.ImportReference(GetHook(mod, "TutorialHintY", 3))));
                var boxColors = hintBody.Instructions.Where(i => i.OpCode == OpCodes.Callvirt &&
                    ((MethodReference)i.Operand).FullName ==
                    "System.Void Magicka.Graphics.Effects.TextBoxEffect::set_Color(Microsoft.Xna.Framework.Vector4)").ToArray();
                if (boxColors.Length != 2 || boxColors[0].Previous.OpCode != OpCodes.Ldfld ||
                    ((FieldReference)boxColors[0].Previous.Operand).Name != "mColor")
                    throw new InvalidOperationException("Unexpected tutorial frame tint");
                hudIl.InsertBefore(boxColors[0], hudIl.Create(OpCodes.Call,
                    original.MainModule.ImportReference(GetHook(mod, "HintBackground", 1))));
                hintBody.OptimizeMacros();
                var hint = GetMethod(original, "Magicka.Graphics.TutorialManager", "SetHint", 4);
                EnsureUnmodified(hint);
                if (hint.Parameters[1].ParameterType.FullName != "System.String" ||
                    hint.Parameters[2].ParameterType.Name != "HintAnimations")
                    throw new InvalidOperationException("Unexpected tutorial hint signature");
                var hintIl = hint.Body.GetILProcessor();
                var entry = hint.Body.Instructions.First();
                hintIl.InsertBefore(entry, hintIl.Create(OpCodes.Ldarg, hint.Parameters[1]));
                hintIl.InsertBefore(entry, hintIl.Create(OpCodes.Ldarg, hint.Parameters[2]));
                hintIl.InsertBefore(entry, hintIl.Create(OpCodes.Call,
                    original.MainModule.ImportReference(GetHook(mod, "TutorialText", 2))));
                hintIl.InsertBefore(entry, hintIl.Create(OpCodes.Starg, hint.Parameters[1]));
                hintIl.InsertBefore(entry, hintIl.Create(OpCodes.Ldarg, hint.Parameters[2]));
                hintIl.InsertBefore(entry, hintIl.Create(OpCodes.Ldarg, hint.Parameters[1]));
                hintIl.InsertBefore(entry, hintIl.Create(OpCodes.Call,
                    original.MainModule.ImportReference(GetHook(mod, "TutorialIcons", 2))));
                hintIl.InsertBefore(entry, hintIl.Create(OpCodes.Starg, hint.Parameters[2]));
                InstallMousePickHook(GetMethod(original,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "GetMousePick", 4), pick);
                InstallNativeFocus(original, mod);
                InstallCameraHook(GetMethod(original, "Magicka.Graphics.MagickCamera", "Update", 2),
                    camera);
                InstallBodyRenderHook(GetMethod(original,
                    "Magicka.GameLogic.Entities.Character", "UpdateRenderData", 3), hideBody);
                InstallAvatarOutlineHook(GetMethod(original,
                    "Magicka.GameLogic.Entities.Avatar", "Update", 2), hideBody);
                InstallFairyCaption(original,mod);
                InstallLocalDialog(original,mod);
                InstallLocalWorldHud(original,original.MainModule.ImportReference(GetHook(mod,"HideLocalWorldHud",1)));
                InstallElementKeys(original,mod);
                // Preserve the five resolved slots for the FPS HUD before the
                // native CombineSpell discards their order. No input is changed.
                var combine = GetMethod(original,"Magicka.GameLogic.Entities.Avatar","CombineSpell",0);
                EnsureUnmodified(combine);
                if (combine.Body.Instructions.Count(i => AimCall(i,"Magicka.GameLogic.Spells.SpellManager","Combine")) != 1)
                    throw new InvalidOperationException("Unexpected Avatar.CombineSpell");
                var combineIL = combine.Body.GetILProcessor();
                var combineHead = combine.Body.Instructions[0];
                combineIL.InsertBefore(combineHead, combineIL.Create(OpCodes.Ldarg_0));
                combineIL.InsertBefore(combineHead, combineIL.Create(OpCodes.Call,
                    original.MainModule.ImportReference(GetHook(mod,"CaptureSpellSlots",1))));
                InstallWorldIndicators(original,mod);
                InstallDamageCue(original,mod);
                InstallItemWorldRenderHook(GetMethod(original,
                    "Magicka.GameLogic.Entities.Items.Pickable", "Update", 2), hideItem);
                InstallSprayVisual(original,mod,true);
                InstallSprayVisual(original,mod,false);
                InstallBoltVisual(original,mod);
        InstallBeamVisual(original,mod);
                InstallNearArcane(original,mod);
                InstallWeatherFlash(original,mod);
                InstallDeathRingFlash(original,mod);
                InstallThunderPulse(original,mod);
                InstallBlizzardSky(original,mod);
                InstallThunderCast(original,mod);
                InstallBeamAim(original,mod);
                InstallSprayAim(original,mod);
                InstallMissileAim(original,mod);
                InstallDreamArrival(original,mod);
                InstallRuinCheckpoint(original,mod);
                InstallPistolAim(original,mod);
                InstallLocalTrailGuard(GetMethod(original,"Magicka.GameLogic.Entities.Avatar","Update",2),
                    "AfterImageRenderData",hideBody);
                InstallLocalTrailGuard(GetMethod(original,AimItemType,"Update",2),
                    "ElementRenderData",hideItem);
                var draw = GetMethod(original, "Magicka.Game", "Draw", 1);
                var renderArgs = InstallReticleDrawHook(draw, hands);
                InstallRenderCompletionHook(draw, renderProbe, renderComplete);
                InstallPresentHook(draw, presentFrame);
                var logicUpdate = original.MainModule.GetType("Magicka.Game").Methods.Single(m =>
                    m.Name == "Update" && m.Parameters.Count == 1 &&
                    m.Parameters[0].ParameterType.FullName == "System.Single");
                InstallLogicCompletionHook(logicUpdate, logicComplete);
                InstallDeviceResetHook(GetMethod(original, "Magicka.Game",
                    "mGraphics_DeviceResetting", 2), nativeReset, renderReset);
                InstallRenderMouseCapture(draw, mod);
                InstallGeometryDrawHook(draw,
                    original.MainModule.ImportReference(GetHook(mod, "BeforeSceneRender", 2)),
                    renderArgs);
                InstallLegalNoticeSkip(original,
                    original.MainModule.ImportReference(GetHook(mod, "SkipLegalDocuments", 1)));
                InstallAnimationMoveHook(GetMethod(original, "Magicka.GameLogic.Entities.AnimationActions.Move", "InternalExecute", 2),
                    original.MainModule.ImportReference(GetHook(mod, "AnimationMoveForce", 2)));
                WriteLargeAddressAware(original, output);
            }

            using (var verified = AssemblyDefinition.ReadAssembly(output))
            {
                var input = GetMethod(verified,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "Update", 2);
                var mousePick = GetMethod(verified,
                    "Magicka.GameLogic.Controls.KeyboardMouseController", "GetMousePick", 4);
                if (input.Body.Instructions.Count(i => AimCall(i,"MagickaFirstPerson.RuntimeHooks","ReadyMagickName")) != 1)
                    throw new InvalidOperationException("Missing ready magick label");
                if (TriggerPicker(input).Body.Instructions.Count(i => AimCall(i,"MagickaFirstPerson.RuntimeHooks","TriggerDistance")) != 1 ||
                    input.Body.Instructions.Count(i => AimCall(i,"MagickaFirstPerson.RuntimeHooks","ResolveRearPress")) != 1)
                    throw new InvalidOperationException("Missing rear trigger guards");
                var camera = GetMethod(verified, "Magicka.Graphics.MagickCamera", "Update", 2);
                var character = GetMethod(verified,
                    "Magicka.GameLogic.Entities.Character", "UpdateRenderData", 3);
                var pickable = GetMethod(verified,
                    "Magicka.GameLogic.Entities.Items.Pickable", "Update", 2);
                VerifyAim(verified,"Magicka.GameLogic.Entities.Avatar","FindInteractable",1,"DoorReachPoint",1);
                VerifyAim(verified,"Magicka.GameLogic.Entities.Avatar","Update",2,"HideThirdPersonBody",2);
                VerifyAim(verified,"Magicka.GameLogic.Entities.Avatar","Update",2,"HideLocalWorldHud",1);
                VerifyAim(verified,"Magicka.GameLogic.Entities.Avatar","InternalDamage",5,"DamageTaken",1);
                VerifyAim(verified,"Magicka.GameLogic.Entities.Avatar","CombineSpell",0,"CaptureSpellSlots",1);
                VerifyAim(verified,"Magicka.GameLogic.Entities.Character/SelfShield","Update",2,"HideLocalWorldHud",1);
                if (FairyBox(verified).Body.Instructions.Count(i =>
                    AimCall(i,"MagickaFirstPerson.RuntimeHooks","FairyCaption")) != 2)
                    throw new InvalidOperationException("Missing fairy caption hooks");
                VerifyAim(verified,"Magicka.Graphics.TextBox","Update",3,"PositionLocalDialog",1);
                VerifyAim(verified,"Magicka.Graphics.TextBox/RenderData","PreRenderUpdate",5,"AvoidSpellIcons",1);
                VerifyAim(verified,ElementHud,"Draw",1,"ShowUpperElementKeys",1);
                VerifyAim(verified,ElementHud,"DrawIcon",4,"ElementKeyColor",1);
                VerifyAim(verified,WorldBars,"Draw",1,"VisibleWorldIndicators",1);
                VerifyAim(verified,WorldNumbers,"Draw",1,"VisibleWorldIndicators",1);
                VerifyAim(verified,"Magicka.GameLogic.UI.IconRenderer","Update",2,"HideLocalWorldHud",1);
                VerifyAim(verified,"Magicka.GameLogic.Spells.Railgun","Update",2,"BeginRailContact",1);
                VerifyAim(verified,"Magicka.GameLogic.Spells.Railgun","Update",2,"EndRailContact",1);
                VerifyAim(verified,AimRailType,"CastForce",3,"AimBeam",1);
                if (verified.MainModule.GetType("Magicka.GameLogic.Spells.Railgun").Methods
                    .Where(m => m.Name == "Initialize").SelectMany(m => m.Body.Instructions)
                    .Count(i => AimCall(i,"MagickaFirstPerson.RuntimeHooks","NearArcaneVisual")) != 1)
                    throw new InvalidOperationException("Missing primary arcane impact guard");
                VerifyAim(verified,AimRailType,"CastUpdate",3,"AimBeam",1);
                VerifyAim(verified,ScriptFlash,"Execute",0,"WeatherSource",1);
                VerifyAim(verified,ScreenFlash,"Execute",2,"WeatherSource",1);
                VerifyAim(verified,ScreenFlash,"Update",2,"WeatherBrightness",1);
                VerifyAim(verified,DeathRingType,"OnEnter",1,"DeathRingSource",1);
                VerifyAim(verified,ThunderType,"Execute",3,"ThunderPulse",1);
                VerifyAim(verified,BlizzardDrawType,"Draw",7,"DrawBlizzardFog",1);
                VerifyAim(verified,CastEffectType,"InternalExecute",2,"ThunderCastVisual",1);
                VerifyAim(verified,SprayType,"Execute",2,"AimSpray",1);
                VerifyAim(verified,SprayType,"Execute",2,"AimSprayArc",2);
                VerifyAim(verified,SprayType,"CastUpdate",3,"AimSpray",1);
                VerifyAim(verified,AimProjectileType,"CastUpdate",3,"AimMissile",1);
                VerifyAim(verified,DreamBoss,"TeleportPlayers",1,"DreamArrival",1);
                VerifyAim(verified,CheckpointPlay,"ApplyState",2,"RuinCheckpoint",1);
                VerifyAim(verified,AimProjectileType,"CastUpdate",3,"IceVolleyVisual",1);
                VerifyAim(verified,AimItemType,"Update",2,"AimSpacePistol",1);
                VerifyAim(verified,AimItemType,"Update",2,"HideEquippedWorldItem",1);
                Console.WriteLine("Verified vertical aim: 8 hooks, 6 methods");
                if (GetMethod(verified,BoltType,"Cast",10).Body.Instructions.Count(i =>
                    i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == "BoltVisual") != 2)
                    throw new InvalidOperationException("Unverified lightning anchors");
                foreach (string method in new string[] { "CastForce", "CastUpdate" })
                {
                    string hook = method == "CastForce" ? "StartSprayVisual" : "UpdateSprayVisual";
                    if (GetMethod(verified,SprayType,method,3).Body.Instructions.Count(i =>
                        i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == hook) != 1)
                        throw new InvalidOperationException("Missing spray hook in " + method);
                }
                var resetting = GetMethod(verified, "Magicka.Game",
                    "mGraphics_DeviceResetting", 2);
                var draw = GetMethod(verified, "Magicka.Game", "Draw", 1);
                var logicUpdate = verified.MainModule.GetType("Magicka.Game").Methods.Single(m =>
                    m.Name == "Update" && m.Parameters.Count == 1 &&
                    m.Parameters[0].ParameterType.FullName == "System.Single");
                if (input.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "BeforeInput") != 1 ||
                    input.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "AfterInput") < 1 ||
                    mousePick.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "TryFirstPersonPick") != 1 ||
                    camera.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "CameraPose") != 1 ||
                    character.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).Name == "HideThirdPersonBody") != 3 ||
                    pickable.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).Name == "HideEquippedWorldItem") != 2 ||
                    draw.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).DeclaringType.FullName ==
                            "FirstPersonMod.Research.Hands.NativeHandsCandidate" &&
                        ((MethodReference)i.Operand).Name == "Draw") != 0 ||
                    resetting.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).DeclaringType.FullName ==
                            "FirstPersonMod.Research.Hands.NativeHandsCandidate" &&
                        ((MethodReference)i.Operand).Name == "Reset") != 1 ||
                    resetting.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).DeclaringType.FullName ==
                            "MagickaFirstPerson.RuntimeHooks" &&
                        ((MethodReference)i.Operand).Name == "RenderDeviceResetting") != 1 ||
                    draw.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).DeclaringType.FullName ==
                            "MagickaFirstPerson.RuntimeHooks" &&
                        ((MethodReference)i.Operand).Name == "ProbeRenderFrame") != 1 ||
                    draw.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).DeclaringType.FullName ==
                            "MagickaFirstPerson.RuntimeHooks" &&
                        ((MethodReference)i.Operand).Name == "RenderFrameCompleted") != 1 ||
                    draw.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).DeclaringType.FullName ==
                            "MagickaFirstPerson.RuntimeHooks" &&
                        ((MethodReference)i.Operand).Name == "PresentFrame") != 1 ||
                    draw.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).DeclaringType.FullName ==
                            "Microsoft.Xna.Framework.Game" &&
                        ((MethodReference)i.Operand).Name == "EndDraw") != 0 ||
                    logicUpdate.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).DeclaringType.FullName ==
                            "MagickaFirstPerson.RuntimeHooks" &&
                        ((MethodReference)i.Operand).Name == "LogicUpdateCompleted") != 1 ||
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
