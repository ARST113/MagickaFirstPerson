// Verify the actual compiled CLR2 overlay (no GPU, no game launch).
using System;
using System.Linq;
using Mono.Cecil;

internal static class VerifyHandsOverlayIL
{
    private static int Calls(MethodDefinition method, string targetType, string name)
    {
        return method.Body.Instructions.Count(instruction =>
        {
            MethodReference call = instruction.Operand as MethodReference;
            return call != null && call.Name == name &&
                call.DeclaringType.FullName == targetType;
        });
    }

    private static void Require(bool condition, string explanation)
    {
        if (!condition) throw new InvalidOperationException(explanation);
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 1)
                throw new ArgumentException("Usage: VerifyHandsOverlayIL.exe CLR2-runtime.dll");
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(args[0]))
            {
                TypeDefinition type = assembly.MainModule.GetType("MagickaFirstPerson.HandsOverlay");
                Require(type != null, "Overlay class missing");
                MethodDefinition foreground = type.Methods.Single(m => m.Name == "DrawForeground");
                string overlay = type.FullName;
                Require(Calls(foreground, overlay, "Quad") == 4,
                    "Expected only four reticle quads; flat hands/staff returned");
                Require(!type.Methods.Any(m => m.Name == "SlantedQuad"),
                    "Synthetic hand/staff primitive remains in compiled overlay");
                Require(Calls(foreground, "MagickaFirstPerson.RuntimeHooks", "get_HandsEnabled") == 0,
                    "F9 unexpectedly draws a synthetic viewmodel");
                Require(Calls(foreground, "Microsoft.Xna.Framework.Graphics.Effect", "Begin") == 1,
                    "Expected a single guarded Effect.Begin");
                Require(Calls(foreground, "Microsoft.Xna.Framework.Graphics.Effect", "End") == 1,
                    "Missing Effect.End");
                string rs = "Microsoft.Xna.Framework.Graphics.RenderState";
                Require(Calls(foreground, rs, "set_AlphaTestEnable") >= 2,
                    "AlphaTest state must be set and restored");
                Require(Calls(foreground, rs, "set_ScissorTestEnable") >= 2,
                    "Scissor state must be set and restored");
                Require(Calls(foreground, rs, "set_ColorWriteChannels") >= 2,
                    "Color-write state must be set and restored");
                Require(Calls(foreground, rs, "set_FillMode") >= 2,
                    "Fill mode must be set and restored");
                Console.WriteLine("PASS CLR2 overlay IL: reticle-only=4 quads, synthetic hands=0, render-state restore hooks present");
            }
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL overlay IL: " + error);
            return 1;
        }
    }
}
