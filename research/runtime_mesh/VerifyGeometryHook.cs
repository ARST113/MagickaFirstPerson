using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class VerifyGeometryHook
{
    public static int Main(string[] args)
    {
        using (var assembly = AssemblyDefinition.ReadAssembly(args[0]))
        {
            var draw = assembly.MainModule.GetType("Magicka.Game").Methods.Single(m => m.Name == "Draw" && m.Parameters.Count == 1);
            foreach (var instruction in draw.Body.Instructions)
            {
                if (instruction.OpCode.OperandType != OperandType.ShortInlineBrTarget) continue;
                var branchTarget = (Instruction)instruction.Operand;
                int distance = branchTarget.Offset - instruction.Offset - instruction.GetSize();
                if (distance < -128 || distance > 127) throw new Exception("Short branch out of range");
            }
            var calls = draw.Body.Instructions.Where(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "BeforeSceneRender").ToList();
            if (calls.Count != 1) throw new Exception("Expected exactly one before-render geometry hook");
            var hook = calls[0];
            var reference = (MethodReference)hook.Operand;
            if (reference.DeclaringType.FullName != "MagickaFirstPerson.RuntimeHooks" ||
                reference.Parameters.Count != 2 || reference.Parameters[0].ParameterType.FullName != "PolygonHead.Scene" ||
                reference.Parameters[1].ParameterType.FullName != "PolygonHead.DataChannel")
                throw new Exception("Geometry hook must receive the actual rendered Scene and DataChannel");
            var p = hook.Next;
            // The four spilled render arguments must be restored unchanged after the hook.
            for (int n = 0; n < 4; n++, p = p.Next)
                if (p.OpCode != OpCodes.Ldloc) throw new Exception("RenderScene argument not restored");
            var target = p.Operand as MethodReference;
            if (target == null || target.Name != "RenderScene" || target.DeclaringType.FullName != "PolygonHead.RenderManager")
                throw new Exception("Geometry hook is not immediately before RenderScene");
            var channelLoad = hook.Previous;
            var sceneLoad = channelLoad.Previous;
            if (channelLoad.OpCode != OpCodes.Ldloc || sceneLoad.OpCode != OpCodes.Ldloc ||
                ((VariableDefinition)channelLoad.Operand).VariableType.FullName != "PolygonHead.DataChannel" ||
                ((VariableDefinition)sceneLoad.Operand).VariableType.FullName != "PolygonHead.Scene")
                throw new Exception("Wrong hook input locals");
            Console.WriteLine("PASS staged IL: exact render Scene/channel, geometry before RenderScene, original arguments restored");
        }
        return 0;
    }
}
