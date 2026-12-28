// Offline IL/state contract for the P1-12 private viewmodel depth pass.
// Reads a scratch-compiled mod assembly; never loads or launches the game.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class VerifyNativeViewmodelDepthIL
{
    private const string Native = "FirstPersonMod.Research.Hands.NativeHandsCandidate";
    private const string Anchor = "FirstPersonMod.Research.Hands.NativeViewmodelAnchor";

    private static int checks;
    private static void Need(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(message);
    }

    private static MethodDefinition Method(TypeDefinition type, string name, int args)
    {
        MethodDefinition[] matches = type.Methods.Where(m =>
            m.Name == name && m.Parameters.Count == args).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException("Expected one method " + type.FullName +
                "::" + name + "/" + args + ", found " + matches.Length + " (" +
                string.Join(", ", type.Methods.Where(m => m.Name == name)
                    .Select(m => m.Parameters.Count.ToString()).ToArray()) + ")");
        return matches[0];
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

    private static int Index(MethodDefinition method, string owner, string name, int args)
    {
        return Array.FindIndex(method.Body.Instructions.ToArray(),
            i => Calls(i, owner, name, args));
    }

    private static int FieldStoreCount(MethodDefinition method, string fieldName)
    {
        return method.Body.Instructions.Count(i => i.OpCode == OpCodes.Stsfld &&
            ((FieldReference)i.Operand).Name == fieldName);
    }

    private static int FieldLoadCount(MethodDefinition method, string fieldName)
    {
        return method.Body.Instructions.Count(i => i.OpCode == OpCodes.Ldfld &&
            ((FieldReference)i.Operand).Name == fieldName);
    }

    private static string FirstLower(string value)
    {
        return char.ToLowerInvariant(value[0]) + value.Substring(1);
    }

    private static bool SetsProperty(MethodDefinition method, string owner, string property)
    {
        return method.Body.Instructions.Any(i =>
            (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) &&
            i.Operand is MethodReference &&
            ((MethodReference)i.Operand).Name == "set_" + property &&
            ((MethodReference)i.Operand).DeclaringType.FullName == owner);
    }

    public static int Main(string[] argv)
    {
        try
        {
            Need(argv.Length == 2,
                "Usage: VerifyNativeViewmodelDepthIL <scratch MagickaFirstPerson.dll> <NativeHandsCandidate.cs>");
            using (AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(argv[0]))
            {
                TypeDefinition candidate = mod.MainModule.GetType(Native);
                TypeDefinition anchor = mod.MainModule.GetType(Anchor);
                Need(candidate != null && anchor != null,
                    "Native viewmodel candidate/anchor missing");
                MethodDefinition render = Method(candidate, "RenderNative", 4);
                MethodDefinition prepassState = Method(candidate, "SetColorPassState", 3);
                MethodDefinition geometry = Method(candidate, "DrawViewmodelGeometry", 9);
                MethodDefinition ensureDepth = Method(candidate, "EnsureDepthTarget", 2);
                MethodDefinition restore = Method(candidate, "RestoreDeviceState", 37);
                MethodDefinition disableDepth = Method(candidate, "DisableDepth", 1);
                MethodDefinition release = Method(candidate, "ReleaseDepthTarget", 0);
                MethodDefinition reset = Method(candidate, "Reset", 0);
                MethodDefinition shouldRender = Method(candidate, "ShouldRenderItem", 1);
                MethodDefinition projection = Method(anchor, "TryBuildViewmodelProjection", 6);
                MethodDefinition depthRange = Method(anchor, "TryBuildViewmodelViewportDepth", 5);

                Need(Count(render, Anchor, "TryBuildFromCamera", 7) == 1,
                    "Camera-space anchor was not preserved");
                Need(Count(render, Anchor, "TryBuildViewmodelProjection", 6) == 1,
                    "Viewmodel must use the validated near/far projection");
                Need(Count(render, "Microsoft.Xna.Framework.Graphics.GraphicsDevice",
                    "SetRenderTarget", 2) >= 2,
                    "Separate private target and composed target switches missing");
                int bindDepth = Index(render,
                    "Microsoft.Xna.Framework.Graphics.GraphicsDevice",
                    "set_DepthStencilBuffer", 1);
                int bindTarget = Array.FindIndex(render.Body.Instructions.ToArray(),
                    i => Calls(i, "Microsoft.Xna.Framework.Graphics.GraphicsDevice",
                        "SetRenderTarget", 2));
                int drawPrepass = Index(render, Native, "DrawViewmodelGeometry", 9);
                bool ownsDepthBind = render.Body.Instructions.Skip(bindDepth - 24).Take(24)
                    .Any(i => i.OpCode == OpCodes.Ldsfld &&
                        ((FieldReference)i.Operand).Name == "sViewmodelDepthBuffer");
                bool ownsTargetBind = render.Body.Instructions.Take(bindTarget).Reverse().Take(8)
                    .Any(i => i.OpCode == OpCodes.Ldsfld &&
                        ((FieldReference)i.Operand).Name == "sViewmodelDepthTarget");
                Need(bindDepth >= 0 && bindTarget > bindDepth &&
                    ownsDepthBind && ownsTargetBind && drawPrepass > bindTarget,
                    "Private depth must be bound before its RT and prepass draw");
                Need(Count(render, "Microsoft.Xna.Framework.Graphics.GraphicsDevice",
                    "Clear", 4) == 1,
                    "Private depth clear missing");
                Need(Count(geometry, Native, "DrawViewmodelGeometry", 9) == 0 &&
                    Count(render, Native, "DrawViewmodelGeometry", 9) == 2,
                    "Exactly one private prepass and one colour pass required");
                Need(ensureDepth.Body.Instructions.Any(i => i.OpCode == OpCodes.Newobj &&
                    ((MethodReference)i.Operand).DeclaringType.FullName ==
                        "Microsoft.Xna.Framework.Graphics.DepthStencilBuffer"),
                    "Private depth surface ownership/allocation missing");
                Need(Count(ensureDepth, "Microsoft.Xna.Framework.Graphics.RenderTarget2D",
                    ".ctor", 8) >= 2,
                    "Private depth render target allocation missing");
                Need(FieldStoreCount(release, "sViewmodelDepthTarget") >= 1 &&
                    FieldStoreCount(release, "sViewmodelDepthBuffer") >= 1,
                    "Depth ownership references must be cleared before Dispose");
                Need(Count(release, Native, "DisposeSafely", 2) >= 1,
                    "Depth resources must be disposed");

                Need(SetsProperty(prepassState,
                    "Microsoft.Xna.Framework.Graphics.RenderState", "DepthBufferEnable"),
                    "Prepass must enable depth testing");
                Need(SetsProperty(prepassState,
                    "Microsoft.Xna.Framework.Graphics.RenderState", "DepthBufferWriteEnable"),
                    "Prepass must write private depth");
                Need(prepassState.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_I4_3) &&
                    Count(prepassState, "Microsoft.Xna.Framework.Graphics.RenderState",
                        "set_DepthBufferFunction", 1) == 1,
                    "Depth compare must remain LessEqual (not globally None)");
                Need(prepassState.Body.Instructions.Any(i => Calls(i,
                    "Microsoft.Xna.Framework.Graphics.RenderState", "set_ColorWriteChannels", 1)),
                    "Depth-only prepass must suppress colour writes");
                Need(SetsProperty(prepassState,
                    "Microsoft.Xna.Framework.Graphics.RenderState", "StencilEnable"),
                    "Depth prepass must disable inherited stencil state");

                Need(SetsProperty(render, "Microsoft.Xna.Framework.Graphics.GraphicsDevice",
                    "Viewport"), "Both passes need explicit viewport depth range");
                string rendererSource = File.ReadAllText(argv[1]);
                Need(rendererSource.Contains("device.Viewport = sSavedViewports[slot];") &&
                    rendererSource.Contains("finally") &&
                    rendererSource.Contains("RestoreDeviceState(device, render"),
                    "Viewport restore/finally path missing");
                Need(rendererSource.Contains("sDevice.SetRenderTarget(0, null);") &&
                    rendererSource.Contains("sDevice.DepthStencilBuffer = null;") &&
                    rendererSource.IndexOf("sDevice.DepthStencilBuffer = null;",
                        StringComparison.Ordinal) > rendererSource.IndexOf(
                        "sDevice.SetRenderTarget(0, null);", StringComparison.Ordinal) &&
                    rendererSource.IndexOf("DisposeSafely(target",
                        StringComparison.Ordinal) > rendererSource.IndexOf(
                        "sDevice.DepthStencilBuffer = null;", StringComparison.Ordinal),
                    "Private RT/depth must be unbound before either is disposed");
                Need(rendererSource.Contains("RestoreRenderTarget(device, slot,") &&
                    rendererSource.Contains("device.SetRenderTarget(slot, target2D);"),
                    "Saved render targets are not restored");
                Need(rendererSource.Contains("sStreamBuffers[slot]") &&
                    rendererSource.Contains("device.Indices = sIndices;") &&
                    rendererSource.Contains("device.VertexDeclaration = sDeclaration;"),
                    "Vertex/index/declaration state restore missing");
                foreach (string property in new string[] {
                    "DepthBufferEnable", "DepthBufferWriteEnable", "DepthBufferFunction",
                    "DepthBias", "SlopeScaleDepthBias", "AlphaBlendEnable", "BlendFunction",
                    "SourceBlend", "DestinationBlend", "SeparateAlphaBlendEnabled",
                    "AlphaTestEnable", "ScissorTestEnable", "CullMode", "FillMode",
                    "ColorWriteChannels", "StencilEnable", "StencilFunction", "StencilFail",
                    "StencilDepthBufferFail", "StencilPass", "ReferenceStencil",
                    "StencilMask", "StencilWriteMask", "TwoSidedStencilMode",
                    "CounterClockwiseStencilFunction", "CounterClockwiseStencilFail",
                    "CounterClockwiseStencilDepthBufferFail", "CounterClockwiseStencilPass",
                    "MultiSampleAntiAlias", "MultiSampleMask" })
                {
                    Need(rendererSource.Contains("= " + FirstLower(property) + ";") &&
                        SetsProperty(render, "Microsoft.Xna.Framework.Graphics.RenderState",
                            property), "RenderState restore/capture missing: " + property);
                }
                Need(SetsProperty(render, "Microsoft.Xna.Framework.Graphics.GraphicsDevice",
                    "ScissorRectangle"), "Scissor rectangle restore missing");
                Need(SetsProperty(render, "Microsoft.Xna.Framework.Graphics.GraphicsDevice",
                    "VertexShader") && SetsProperty(render,
                    "Microsoft.Xna.Framework.Graphics.GraphicsDevice", "PixelShader"),
                    "Shader restore missing");
                Need(SetsProperty(render, "Microsoft.Xna.Framework.Graphics.TextureCollection",
                    "Item"), "Texture sampler restore missing");
                Need(Count(restore, Native, "TryRestore", 2) >= 1,
                    "State restoration must remain exception-safe");

                Need(FieldStoreCount(disableDepth, "sDepthDisabled") >= 1 &&
                    Count(disableDepth, Native, "ReleasePrepared", 0) == 1,
                    "Depth fallback must hide world item and release prepared GPU state");
                Need(!disableDepth.Body.Instructions.Any(i => i.OpCode == OpCodes.Stsfld &&
                    ((FieldReference)i.Operand).Name == "ProbeOnly"),
                    "Depth fallback must not permanently latch ProbeOnly");
                Need(shouldRender.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldsfld &&
                    ((FieldReference)i.Operand).Name == "sDepthDisabled"),
                    "Shared world/viewmodel predicate must honor depth fallback");
                Need(FieldStoreCount(reset, "sDepthDisabled") >= 1 &&
                    Count(reset, Native, "ReleaseDepthTarget", 0) == 1,
                    "Reset must clear fallback and owned depth resources");
                Need(Index(render, "Microsoft.Xna.Framework.Graphics.GraphicsDevice",
                    "SetRenderTarget", 2) < Index(render, Native,
                    "DrawViewmodelGeometry", 9),
                    "Prepass must bind its target before drawing geometry");

                Need(Count(projection, Anchor, "TryBuildViewmodelViewportDepth", 5) == 1,
                    "Projection must validate the same near/far range");
                Need(projection.Body.Instructions.Any(i => Calls(i,
                    "Microsoft.Xna.Framework.Matrix", "CreatePerspectiveFieldOfView", 4)),
                    "Validated viewmodel projection missing");
                Need(depthRange.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_R4 &&
                    Equals(i.Operand, 0f)) && depthRange.Body.Instructions.Any(i =>
                    i.OpCode == OpCodes.Ldc_R4 && Equals(i.Operand, 1f)),
                    "Viewmodel depth range must be [0,1]");

                // Check actual clear/compare/write IL, not merely property
                // presence: Clear(Depth) to far 1, LessEqual (3), prepass
                // writes depth, and colour tests without overwriting it.
                string[] renderLines = File.ReadAllLines(argv[1]);
                int renderStart = Array.FindIndex(renderLines,
                    line => line.Contains("private static void RenderNative("));
                int prepassStart = Array.FindIndex(renderLines,
                    line => line.Contains("private static void SetColorPassState("));
                int geometryStart = Array.FindIndex(renderLines,
                    line => line.Contains("private static void DrawViewmodelGeometry("));
                Need(renderStart >= 0 && prepassStart > renderStart &&
                    geometryStart > prepassStart, "Render/state source bodies missing");
                string renderSource = string.Join("\n",
                    renderLines.Skip(renderStart).Take(prepassStart - renderStart));
                string stateSource = string.Join("\n", renderLines.Skip(prepassStart)
                    .Take(geometryStart - prepassStart));
                int depthClear = renderSource.IndexOf("ClearOptions.DepthBuffer",
                    StringComparison.Ordinal);
                int colorClear = renderSource.IndexOf("ClearOptions.Color", StringComparison.Ordinal);
                int writeFlag = stateSource.IndexOf("DepthBufferWriteEnable = !color;",
                    StringComparison.Ordinal);
                Need(depthClear >= 0 && colorClear < 0 &&
                    renderSource.Substring(depthClear).Contains("ViewmodelFarDepth, 0)"),
                    "Prepass must clear private depth only to far depth 1");
                Need(writeFlag >= 0 && stateSource.IndexOf(
                    "DepthBufferEnable = true;", StringComparison.Ordinal) >= 0 &&
                    stateSource.IndexOf("DepthBufferFunction = CompareFunction.LessEqual;",
                        StringComparison.Ordinal) >= 0 &&
                    stateSource.IndexOf("ColorWriteChannels = color ?",
                        StringComparison.Ordinal) >= 0,
                    "Prepass must write depth only; colour must test without writing");
                Need(Count(prepassState,
                    "Microsoft.Xna.Framework.Graphics.RenderState",
                    "set_DepthBufferFunction", 1) == 1 &&
                    prepassState.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_I4_3 &&
                        i.Next != null && i.Next.OpCode == OpCodes.Call &&
                        ((MethodReference)i.Next.Operand).Name == "set_DepthBufferFunction"),
                    "Prepass depth compare must be LessEqual");
                int prepassDraw = renderSource.IndexOf("DrawViewmodelGeometry(device",
                    StringComparison.Ordinal);
                int colorState = renderSource.IndexOf("SetColorPassState(render, oldScissorRect, true)",
                    StringComparison.Ordinal);
                int colorDraw = colorState < 0 ? -1 : renderSource.IndexOf(
                    "DrawViewmodelGeometry(device", colorState, StringComparison.Ordinal);
                Need(prepassDraw > depthClear && colorState > prepassDraw && colorDraw > colorState,
                    "Prepass and colour draw ordering missing");
                Need(renderSource.IndexOf("MinDepth = ViewmodelNearDepth",
                    StringComparison.Ordinal) >= 0 &&
                    renderSource.IndexOf("MaxDepth = ViewmodelFarDepth",
                    StringComparison.Ordinal) >= 0 &&
                    renderSource.LastIndexOf("MinDepth = ViewmodelNearDepth",
                        StringComparison.Ordinal) > prepassDraw,
                    "Both passes must use the same [0,1] viewport depth");

                Need(!candidate.Methods.Where(m => m.HasBody).SelectMany(m =>
                    m.Body.Instructions).Any(i => Calls(i,
                    "Microsoft.Xna.Framework.Graphics.DepthStencilState", "None", 0)),
                    "Global DepthStencilState.None is forbidden");
                Need(!anchor.Methods.Where(m => m.HasBody).SelectMany(m =>
                    m.Body.Instructions).Any(i => Calls(i,
                    "Microsoft.Xna.Framework.Graphics.DepthStencilState", "None", 0)),
                    "Global DepthStencilState.None is forbidden");
                Console.WriteLine("PASS native viewmodel depth IL/state checks=" + checks);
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
