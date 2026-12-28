// Offline regression guard: XNA cursor polling belongs to the render snapshot.
// Cecil reads metadata only; this verifier never initializes XNA or Magicka.
using System;
using System.Collections.Generic;
using Mono.Cecil;
class VerifyMouseOwnership
{
    static void Check(TypeDefinition type, List<string> errors, ref int polls, ref int warps)
    {
        foreach (MethodDefinition method in type.Methods)
        {
            if (!method.HasBody) continue;
            foreach (var instruction in method.Body.Instructions)
            {
                MethodReference call = instruction.Operand as MethodReference;
                if (call == null || call.DeclaringType.FullName != "Microsoft.Xna.Framework.Input.Mouse") continue;
                bool owner = type.FullName == "MagickaFirstPerson.RuntimeHooks" && method.Name == "BeginMouseFrame";
                if (call.Name == "GetState")
                {
                    polls++;
                    if (!owner) errors.Add("Concurrent mouse poll outside render snapshot: " + method.FullName);
                }
                if (call.Name == "SetPosition")
                {
                    warps++;
                    bool nativeFallback = type.FullName == "MagickaFirstPerson.RuntimeHooks" && method.Name == "NativeMouseWarp";
                    if (!owner && !nativeFallback) errors.Add("Unexpected cursor warp: " + method.FullName);
                }
            }
        }
        foreach (TypeDefinition nested in type.NestedTypes) Check(nested, errors, ref polls, ref warps);
    }
    static int Main(string[] args)
    {
        try
        {
            List<string> errors = new List<string>(); int polls = 0, warps = 0;
            using (ModuleDefinition module = ModuleDefinition.ReadModule(args[0]))
                foreach (TypeDefinition type in module.Types) Check(type, errors, ref polls, ref warps);
            if (polls == 0 || warps == 0) errors.Add("Runtime cursor capture/recenter is missing");
            foreach (string error in errors) Console.Error.WriteLine(error);
            if (errors.Count != 0) return 1;
            Console.WriteLine("PASS runtime mouse ownership: polling confined to render snapshot; warps confined to snapshot/native fallback");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 2; }
    }
}
