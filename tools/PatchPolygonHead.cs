using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

// Optional PolygonHead level geometry compatibility patch for first-person.
// Locate the required render methods in the local engine and stage a new file.
internal static class PatchPolygonHead
{
    private static string Hash(string path)
    {
        using (var hash = SHA256.Create())
        using (var file = File.OpenRead(path))
            return BitConverter.ToString(hash.ComputeHash(file)).Replace("-", "");
    }

    private static void PatchSceneMethod(TypeDefinition scene, string name,
        int parameterCount, MethodReference hook, MethodReference opaque)
    {
        var method = scene.Methods.Single(m =>
            m.Name == name && m.Parameters.Count == parameterCount);
        method.Body.SimplifyMacros();
        var graphicsDevice = scene.Fields.Single(f => f.Name == "mDevice" &&
            f.FieldType.FullName == "Microsoft.Xna.Framework.Graphics.GraphicsDevice");
        var assigns = method.Body.Instructions.Where(i =>
        {
            var called = i.Operand as MethodReference;
            return called != null && called.Name == "set_CullMode" &&
                called.DeclaringType.FullName == "Microsoft.Xna.Framework.Graphics.RenderState";
        }).ToList();
        if (assigns.Count != 1)
            throw new InvalidOperationException(name + " should set exactly one cull mode; found " +
                assigns.Count);
        if (method.Body.Instructions.Any(i =>
            i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName == "MagickaFirstPerson.RuntimeHooks"))
            throw new InvalidOperationException("Already patched: " + name);
        var il = method.Body.GetILProcessor();
        var loadThis = il.Create(OpCodes.Ldarg_0);
        var loadDevice = il.Create(OpCodes.Ldfld, graphicsDevice);
        var call = il.Create(OpCodes.Call, hook);
        il.InsertAfter(assigns[0], loadThis);
        il.InsertAfter(loadThis, loadDevice);
        il.InsertAfter(loadDevice, call);
        if (opaque != null)
        {
            var next = call.Next;
            il.InsertBefore(next, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(next, il.Create(OpCodes.Ldfld, graphicsDevice));
            il.InsertBefore(next, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(next, il.Create(OpCodes.Call, opaque));
        }
        method.Body.OptimizeMacros();
        Console.WriteLine(name + ": render both faces when first-person enabled");
    }

    // The final outer loop tests i < count. On the first clean exhaustion
    // (i == count), send one optional light through the stock effect pass.
    // That pass advances i past count. Never mutate mLights or draw shadows.
    private static void PatchNightLight(TypeDefinition scene, TypeDefinition hooks)
    {
        var draw = scene.Methods.Single(m => m.Name == "DrawLights" && m.Parameters.Count == 9);
        var hook = hooks.Methods.Single(m => m.Name == "NightLight" && m.IsStatic &&
            m.Parameters.Count == 2 && m.ReturnType.FullName == "PolygonHead.Lights.Light");
        var device = scene.Fields.Single(f => f.Name == "mDevice");
        draw.Body.SimplifyMacros();
        var body = draw.Body.Instructions;
        var loop = body.Last(i => i.OpCode == OpCodes.Blt);
        var done = loop.Next;
        var index = loop.Previous.Previous;
        var count = loop.Previous;
        var first = body.First(i => i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "ShouldDraw");
        var light = first.Previous.Previous;
        if (done.OpCode != OpCodes.Leave || index.OpCode != OpCodes.Ldloc ||
            count.OpCode != OpCodes.Ldloc || light.OpCode != OpCodes.Ldloc ||
            light.Previous.OpCode != OpCodes.Stloc || light.Previous.Operand != light.Operand ||
            ((VariableDefinition)light.Operand).VariableType.FullName != hook.ReturnType.FullName ||
            ((Instruction)loop.Operand).Next.Next.Operand != index.Operand)
            throw new InvalidOperationException("Unexpected DrawLights iteration");
        var il = draw.Body.GetILProcessor();
        il.InsertBefore(done, il.Create(OpCodes.Ldloc, (VariableDefinition)index.Operand));
        il.InsertBefore(done, il.Create(OpCodes.Ldloc, (VariableDefinition)count.Operand));
        il.InsertBefore(done, il.Create(OpCodes.Bne_Un, done));
        il.InsertBefore(done, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(done, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(done, il.Create(OpCodes.Ldfld, device));
        il.InsertBefore(done, il.Create(OpCodes.Call, scene.Module.ImportReference(hook)));
        il.InsertBefore(done, il.Create(OpCodes.Stloc, (VariableDefinition)light.Operand));
        il.InsertBefore(done, il.Create(OpCodes.Ldloc, (VariableDefinition)light.Operand));
        il.InsertBefore(done, il.Create(OpCodes.Brtrue, light));
        draw.Body.OptimizeMacros();
    }

    private static void PatchLightVolume(AssemblyDefinition engine, TypeDefinition hooks, bool spot)
    {
        var type = engine.MainModule.GetType(spot ? "PolygonHead.Lights.SpotLight" :
            "PolygonHead.Lights.PointLight");
        var draw = type.Methods.Single(m => m.Name == "Draw" && m.Parameters.Count == 5);
        draw.Body.SimplifyMacros();
        var call = draw.Body.Instructions.Single(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "DrawIndexedPrimitives");
        var original = (MethodReference)call.Operand;
        var hook = hooks.Methods.Single(m => m.Name == "DrawLocalLight" && m.IsStatic);
        if (original.DeclaringType.FullName != "Microsoft.Xna.Framework.Graphics.GraphicsDevice" ||
            original.Parameters.Count != 6 || hook.Parameters.Count != 8 ||
            !original.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(
                hook.Parameters.Skip(1).Take(6).Select(p => p.ParameterType.FullName)))
            throw new InvalidOperationException("Unexpected local light draw signature");
        var il = draw.Body.GetILProcessor();
        il.InsertBefore(call, il.Create(spot ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0));
        call.OpCode = OpCodes.Call;
        call.Operand = engine.MainModule.ImportReference(hook);
        draw.Body.OptimizeMacros();
        Console.WriteLine(type.Name + ": isolated light volume hook");
    }

    private static void PatchIndoorFill(AssemblyDefinition engine, TypeDefinition hooks)
    {
        var renderer = engine.MainModule.GetType("PolygonHead.RenderManager");
        var method = renderer.Methods.Single(m => m.Name == "RenderScene" &&
            m.Parameters.Count == 4 && m.Parameters[2].ParameterType.FullName == "System.Single");
        method.Body.SimplifyMacros();
        var lights = method.Body.Instructions.Single(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "DrawLights");
        var clear = method.Body.Instructions.TakeWhile(i => i != lights).Single(i =>
            i.Operand is MethodReference && ((MethodReference)i.Operand).Name == "Clear" &&
            ((MethodReference)i.Operand).DeclaringType.FullName == "Microsoft.Xna.Framework.Graphics.GraphicsDevice");
        var hook = hooks.Methods.Single(m => m.Name == "ClearLightBuffer" && m.IsStatic);
        if (!((MethodReference)clear.Operand).Parameters.Select(p => p.ParameterType.FullName)
            .SequenceEqual(hook.Parameters.Skip(1).Take(4).Select(p => p.ParameterType.FullName)))
            throw new InvalidOperationException("Unexpected light-buffer clear signature");
        var il = method.Body.GetILProcessor();
        il.InsertBefore(clear, il.Create(OpCodes.Ldarg_1));
        clear.OpCode = OpCodes.Call;
        clear.Operand = engine.MainModule.ImportReference(hook);
        // Normally draw into the filtered scene before the first GUI.
        // This leaves the original spell bar, prompts and transitions on top.
        var guis = method.Body.Instructions.Where(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "DrawGui").ToList();
        if (guis.Count != 2) throw new InvalidOperationException("Unexpected DrawGui count");
        var argsEnd = guis[0];
        // Community Patch starts UI scaling with the three scene arguments
        // already on the stack. Draw hands before either set of arguments.
        var scale = argsEnd.Previous.Previous.Operand as MethodReference;
        if (argsEnd.Previous.OpCode == OpCodes.Pop && scale != null &&
            scale.DeclaringType.FullName == "PolygonHead.CommunityPatch.InGameUiRenderScale" &&
            scale.Name == "Begin" && scale.Parameters.Count == 3)
            argsEnd = method.Body.Instructions[method.Body.Instructions.IndexOf(argsEnd) - 7];
        var gui = argsEnd.Previous.Previous.Previous;
        if (gui.OpCode != OpCodes.Ldarg || gui.Operand != method.Parameters[0] ||
            gui.Next.OpCode != OpCodes.Ldarg || gui.Next.Operand != method.Parameters[1] ||
            gui.Next.Next.OpCode != OpCodes.Ldloc)
            throw new InvalidOperationException("Unexpected DrawGui layout");
        var draw = hooks.Methods.Single(m => m.Name == "DrawViewmodel" && m.Parameters.Count == 2);
        // DrawPost leaves the scene on mSecondaryBuffer. The existing
        // mFilterEffect then copies it into mGUIBuffer, before both HUDs.
        var post = method.Body.Instructions.Single(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName == "PolygonHead.Scene" &&
            ((MethodReference)i.Operand).Name == "DrawPost");
        if (post.Offset >= gui.Offset || !method.Body.InitLocals ||
            !method.Body.Instructions.SkipWhile(i => i != post).TakeWhile(i => i != gui)
                .Any(i => i.Operand is FieldReference && ((FieldReference)i.Operand).Name == "mFilterEffect"))
            throw new InvalidOperationException("Unexpected scene filter layout");
        var slow = hooks.Methods.Single(m => m.Name == "DrawSlowViewmodel" && m.IsStatic &&
            m.Parameters.Count == 2 && m.ReturnType.FullName == "System.Boolean");
        var drawn = new VariableDefinition(engine.MainModule.TypeSystem.Boolean);
        method.Body.Variables.Add(drawn);
        var next = post.Next;
        il.InsertBefore(next, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(next, il.Create(OpCodes.Ldarg_2));
        il.InsertBefore(next, il.Create(OpCodes.Call, engine.MainModule.ImportReference(slow)));
        il.InsertBefore(next, il.Create(OpCodes.Stloc, drawn));
        // A per-call local also handles nested renders and state changes
        // between the two passes. Only skip the normal viewmodel draw.
        il.InsertBefore(gui, il.Create(OpCodes.Ldloc, drawn));
        il.InsertBefore(gui, il.Create(OpCodes.Brtrue, gui));
        il.InsertBefore(gui, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(gui, il.Create(OpCodes.Ldarg_2));
        il.InsertBefore(gui, il.Create(OpCodes.Call, engine.MainModule.ImportReference(draw)));
        method.Body.OptimizeMacros();
        Console.WriteLine("RenderScene: indoor light buffer hook");
    }

    // Fallback sky for outdoor scenes without an authored sky map. Runs at
    // DrawAdditive entry: deferred shading and the native sky map are done,
    // the scene depth buffer is still bound, particles are not drawn yet.
    private static void PatchSkyBackground(TypeDefinition scene, AssemblyDefinition mod,
        AssemblyDefinition engine)
    {
        var method = scene.Methods.Single(m => m.Name == "DrawAdditive" &&
            m.Parameters.Count == 3 &&
            m.Parameters[0].ParameterType.FullName == "PolygonHead.DataChannel");
        if (method.Body.Instructions.Any(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName.StartsWith("MagickaFirstPerson.")))
            throw new InvalidOperationException("Already patched: DrawAdditive");
        var sky = mod.MainModule.GetType("MagickaFirstPerson.SkyBackground");
        if (sky == null) throw new InvalidOperationException("SkyBackground missing");
        var draw = sky.Methods.Single(m => m.Name == "Draw" && m.IsStatic &&
            m.Parameters.Count == 2 &&
            m.Parameters[0].ParameterType.FullName == "PolygonHead.Scene" &&
            m.Parameters[1].ParameterType.FullName == "PolygonHead.DataChannel");
        var hook = engine.MainModule.ImportReference(draw);
        method.Body.SimplifyMacros();
        var il = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, hook));
        method.Body.OptimizeMacros();
        Console.WriteLine("DrawAdditive: fallback sky background hook=1");
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 3)
            {
                Console.Error.WriteLine("Usage: PatchPolygonHead.exe <original PolygonHead.dll> " +
                    "<MagickaFirstPerson.dll> <staged PolygonHead.dll>");
                return 2;
            }
            string source = Path.GetFullPath(args[0]);
            string runtime = Path.GetFullPath(args[1]);
            string output = Path.GetFullPath(args[2]);
            if (source == output || source == runtime || output == runtime ||
                File.Exists(output))
                throw new InvalidOperationException("Separate non-existing output is required.");

            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(source));
            resolver.AddSearchDirectory(Path.GetDirectoryName(runtime));
            using (var engine = AssemblyDefinition.ReadAssembly(source,
                new ReaderParameters { InMemory = true, AssemblyResolver = resolver }))
            using (var mod = AssemblyDefinition.ReadAssembly(runtime,
                new ReaderParameters { InMemory = true, AssemblyResolver = resolver }))
            {
                if (engine.MainModule.AssemblyReferences.Any(r => r.Name == "MagickaFirstPerson"))
                    throw new InvalidOperationException("Magicka FPS is already installed in this copy.");
                var type = mod.MainModule.GetType("MagickaFirstPerson.RuntimeHooks");
                if (type == null)
                    throw new InvalidOperationException("RuntimeHooks missing");
                var method = type.Methods.Single(m =>
                    m.Name == "RestoreBackfaces" && m.Parameters.Count == 1 &&
                    m.Parameters[0].ParameterType.FullName ==
                        "Microsoft.Xna.Framework.Graphics.GraphicsDevice");
                var imported = engine.MainModule.ImportReference(method);
                var scene = engine.MainModule.GetType("PolygonHead.Scene");
                if (scene == null)
                    throw new InvalidOperationException("PolygonHead.Scene missing");
                var opaque = engine.MainModule.ImportReference(type.Methods.Single(m =>
                    m.Name == "BeginOpaque" && m.IsStatic && m.Parameters.Count == 2));
                PatchSceneMethod(scene, "DrawDepth", 6, imported, null);
                PatchSceneMethod(scene, "Draw", 3, imported, opaque);
                PatchLightVolume(engine, type, false);
                // Only point lights needed a fix in the live comparison.
                if (mod.MainModule.GetType("MagickaFirstPerson.LightingLab") != null)
                    PatchLightVolume(engine, type, true);
                PatchIndoorFill(engine, type);
                PatchNightLight(scene, type);
                PatchSkyBackground(scene, mod, engine);
                PatchDecalProjection(engine);
                engine.Write(output);
            }
            using (var verified = AssemblyDefinition.ReadAssembly(output))
            {
                var scene = verified.MainModule.GetType("PolygonHead.Scene");
                foreach (string name in new[] { "DrawDepth", "Draw" })
                {
                    var method = scene.Methods.Single(m => m.Name == name);
                    if (method.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).Name == "RestoreBackfaces") != 1)
                        throw new InvalidOperationException("Patched IL missing in " + name);
                    if (method.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).Name == "BeginOpaque") != (name == "Draw" ? 1 : 0))
                        throw new InvalidOperationException("Wrong depth reset placement in " + name);
                }
                VerifyCall(verified, "PolygonHead.Lights.PointLight", "Draw", "DrawLocalLight");
                VerifyCall(verified, "PolygonHead.Scene", "DrawLights", "NightLight");
                VerifyCall(verified, "PolygonHead.RenderManager", "RenderScene", "ClearLightBuffer");
                VerifyCall(verified, "PolygonHead.RenderManager", "RenderScene", "DrawSlowViewmodel");
                VerifyCall(verified, "PolygonHead.RenderManager", "RenderScene", "DrawViewmodel");
                var additive = scene.Methods.Single(m => m.Name == "DrawAdditive" && m.Parameters.Count == 3);
                if (additive.Body.Instructions.Count(i => i.Operand is MethodReference &&
                    ((MethodReference)i.Operand).DeclaringType.FullName == "MagickaFirstPerson.SkyBackground") != 1)
                    throw new InvalidOperationException("Patched IL missing in DrawAdditive");
            }
            Console.WriteLine("PolygonHead staged SHA256: " + Hash(output));
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.ToString());
            return 1;
        }
    }

    private static void VerifyCall(AssemblyDefinition assembly, string type, string method, string target)
    {
        int count = assembly.MainModule.GetType(type).Methods
            .Where(m => m.Name == method && m.HasBody).SelectMany(m => m.Body.Instructions)
            .Count(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference &&
                ((MethodReference)i.Operand).DeclaringType.FullName == "MagickaFirstPerson.RuntimeHooks" &&
                ((MethodReference)i.Operand).Name == target);
        if (count != 1) throw new InvalidOperationException("Missing or repeated hook: " + target);
    }

    // Only the textured decal technique uses this pair. Shadow and light
    // projectors have separate bytecode and constants.
    private static FieldDefinition DecalField(AssemblyDefinition engine)
    {
        TypeDefinition type = engine.MainModule.GetType(
            "PolygonHead.Effects.HardwareInstancedProjectionEffectCode");
        var member = type.Methods.Single(m => m.Name == ".cctor").Body.Instructions
            .Single(i => i.OpCode == OpCodes.Ldtoken).Operand as FieldReference;
        if (member == null) throw new InvalidOperationException("Missing decal program");
        FieldDefinition field = member.Resolve();
        if (field == null || field.Module != engine.MainModule || field.InitialValue.Length != 14480)
            throw new InvalidOperationException("Unknown decal program");
        return field;
    }

    private static void DecalWord(byte[] code, int address, uint before, uint after)
    {
        if (BitConverter.ToUInt32(code, address) != before)
            throw new InvalidOperationException("Unexpected decal shader word at " + address);
        Buffer.BlockCopy(BitConverter.GetBytes(after), 0, code, address, 4);
    }

    private static void PatchDecalProjection(AssemblyDefinition engine)
    {
        FieldDefinition field = DecalField(engine);
        byte[] code = (byte[])field.InitialValue.Clone();
        if (!BitConverter.IsLittleEndian || BitConverter.ToUInt32(code, 11348) != 0xfffe0300u ||
            BitConverter.ToUInt32(code, 9916) != 0xffff0300u)
            throw new InvalidOperationException("Expected a matched SM3 decal shader pair");

        // For a decal box crossing the near plane, the old per-vertex
        // (P-eye)/clip.w was interpolated with perspective a second time.
        // Pass the undivided eye-to-vertex vector in TEXCOORD1. TEXCOORD0
        // already carries clip.w. No inverse projection or assumed range
        // is needed because the depth pass writes -view.z in world units.
        DecalWord(code, 14280, 0x80e40003, 0x80e40001); // world position
        DecalWord(code, 14284, 0x80aa0000, 0x80aa0002); // r2.z == 1
        DecalWord(code, 14320, 0xa0aa00f9, 0xa05500f9); // no 1/500

        // Compute depth / clip.w once per pixel. The existing screen UV
        // code leaves 1/clip.w in r0.w. Fetch depth into r1 first.
        DecalWord(code, 10904, 0x800f0000, 0x800f0001);
        // Combine the X and Y in-bounds tests with one vector product,
        // making room for the new multiply without moving effect records.
        DecalWord(code, 11052, 0x80080000, 0x800c0000); // r0.zw
        DecalWord(code, 11056, 0x80000003, 0x80440003); // r3.xyxy
        DecalWord(code, 11060, 0x80000002, 0x80440002); // r2.xyxy
        DecalWord(code, 11124, 0x80550002, 0x80aa0000); // r0.z
        if (BitConverter.ToUInt32(code, 10916) != 0x04000004u ||
            BitConverter.ToUInt32(code, 11080) != 0x03000005u)
            throw new InvalidOperationException("Unexpected decal interpolation block");
        Buffer.BlockCopy(code, 10916, code, 10932, 11080 - 10916);
        // mul r0.x, r1.x, r0.w
        uint[] mul = { 0x03000005, 0x80010000, 0x80000001, 0x80ff0000 };
        Buffer.BlockCopy(mul, 0, code, 10916, 16);
        field.InitialValue = code;
        Console.WriteLine("Decals: perspective-correct depth projection");
    }
}
