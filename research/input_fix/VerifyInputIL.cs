using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class VerifyInputIL
{
    static void Require(bool value, string name) { if (!value) throw new Exception(name); }
    static MethodDefinition Method(AssemblyDefinition a, string t, string n) { return a.MainModule.GetType(t).Methods.Single(m => m.Name == n); }
    static int Calls(MethodDefinition m, string type, string name)
    { return m.Body.Instructions.Count(i => i.Operand is MethodReference && ((MethodReference)i.Operand).DeclaringType.FullName == type && ((MethodReference)i.Operand).Name == name); }
    static string[] Writes(MethodDefinition m)
    { return m.Body.Instructions.Where(i => i.OpCode == OpCodes.Stfld || i.OpCode == OpCodes.Stsfld).Select(i => ((FieldReference)i.Operand).FullName).ToArray(); }
    static string[] NativeCalls(MethodDefinition m)
    {
        return m.Body.Instructions.Select(i => i.Operand as MethodReference)
            .Where(f => f != null && f.DeclaringType.FullName != "MagickaFirstPerson.RuntimeHooks" && f.Name != "get_Count")
            .Select(f => f.FullName).ToArray();
    }
    static void Main(string[] args)
    {
        using (var original = AssemblyDefinition.ReadAssembly(args[0]))
        using (var patched = AssemblyDefinition.ReadAssembly(args[1]))
        {
            const string hook = "MagickaFirstPerson.RuntimeHooks";
            const string controller = "Magicka.GameLogic.Controls.KeyboardMouseController";
            const string avatar = "Magicka.GameLogic.Entities.Avatar";
            const string beam = "Magicka.GameLogic.Spells.Railgun";
            const string spray = "Magicka.GameLogic.Spells.SpellEffects.SpraySpell";
            const string lightning = "Magicka.GameLogic.Spells.LightningBolt";
            var beamOriginal = Method(original,beam,"Update");
            var beamPatched = Method(patched,beam,"Update");
            Require(Calls(beamPatched,hook,"BeamVisual") == 3, "particle and both beam records");
            Require(Writes(beamOriginal).SequenceEqual(Writes(beamPatched)), "unchanged beam field writes");
            Require(NativeCalls(beamOriginal).SequenceEqual(NativeCalls(beamPatched)), "native beam simulation and draw calls preserved");
            foreach (var call in beamPatched.Body.Instructions.Where(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "BeamVisual"))
            {
                var p = call.Previous;
                for (int k=0; k<3; ++k,p=p.Previous)
                    Require((p.OpCode == OpCodes.Ldloca || p.OpCode == OpCodes.Ldloca_S) &&
                        ((VariableDefinition)p.Operand).Index >= beamOriginal.Body.Variables.Count, "beam hook must reference new locals only");
            }
            Require(Calls(Method(patched,spray,"CastForce"),hook,"StartSprayVisual") == 1, "initial spray");
            Require(Calls(Method(patched,spray,"CastUpdate"),hook,"UpdateSprayVisual") == 1, "continuous spray");
            var bolt = patched.MainModule.GetType(lightning).Methods.Single(m => m.Name == "Cast" && m.Parameters.Count == 10);
            Require(Calls(bolt,hook,"BoltVisual") == 2, "bolt hit and miss branches");
            Console.WriteLine("PASS staff effects: spray, bolt and beam. Only new local copies are passed by reference to BeamVisual");
            var input = Method(patched, controller, "Update");
            var baseline = Method(original, controller, "Update");
            var draw = Method(patched, "Magicka.Game", "Draw");
            var logicUpdate = patched.MainModule.GetType("Magicka.Game").Methods.Single(m =>
                m.Name == "Update" && m.Parameters.Count == 1 &&
                m.Parameters[0].ParameterType.FullName == "System.Single");
            var resetting = Method(patched, "Magicka.Game", "mGraphics_DeviceResetting");
            var bodyMovement = Method(patched, "Magicka.Physics.CharacterBody", "set_Movement");
            var forces = Method(patched, "Magicka.Physics.CharacterBody", "AddExternalForces");
            Require(Calls(bodyMovement, hook, "FilterBodyMovement") == 0,
                "native forced/status movement must not be replaced by a blanket setter hook");
            Require(Calls(forces, hook, "AfterCharacterForces") == 0,
                "native water/slow/ice physics must not be overwritten after integration");
            Require(Calls(draw, hook, "BeginMouseFrame") == 1, "one render-frame capture");
            Require(Calls(draw, "Microsoft.Xna.Framework.Input.Mouse", "GetState") == 0, "no independent native mouse polls during channel wait");
            Require(Calls(draw, hook, "RenderMouseState") == 2, "both native snapshots use the captured frame");
            Require(Calls(draw, hook, "RenderFrameCompleted") == 1, "one post-base-Draw completion hook");
            var nativeDraw = draw.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).DeclaringType.FullName == "Microsoft.Xna.Framework.Game" &&
                ((MethodReference)i.Operand).Name == "Draw");
            var probe = draw.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).DeclaringType.FullName == hook &&
                ((MethodReference)i.Operand).Name == "ProbeRenderFrame");
            Require(probe.Next == nativeDraw, "framebuffer probe must immediately precede base Game.Draw");
            var completion = draw.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).DeclaringType.FullName == hook &&
                ((MethodReference)i.Operand).Name == "RenderFrameCompleted");
            Require(completion.Previous != null &&
                (completion.Previous.OpCode.Code == Code.Ldarg_0 || completion.Previous.OpCode.Code == Code.Ldarg) &&
                completion.Previous.Previous == nativeDraw, "completion hook must follow base Game.Draw");
            Require(Calls(draw, hook, "PresentFrame") == 1, "one instrumented Present wrapper");
            Require(Calls(draw, "Microsoft.Xna.Framework.Game", "EndDraw") == 0,
                "base EndDraw must not cause a second Present");
            Require(Calls(logicUpdate, hook, "LogicUpdateCompleted") == 1,
                "one native logic-update completion diagnostic");
            Require(Calls(resetting, hook, "RenderDeviceResetting") == 1, "one device-reset diagnostic hook");
            Require(Calls(input, avatar, "UpdateMouseDirection") == 0, "no overhead direction writes");
            Require(Calls(input, hook, "NativeMouseDirection") == 2, "both native aim paths routed");
            Require(Calls(input, avatar, "MouseMove") == 0 && Calls(input, hook, "NativeMouseMove") == 1, "native move latch routed");
            Require(Calls(input, "Microsoft.Xna.Framework.Input.Mouse", "SetPosition") == 0 && Calls(input, hook, "NativeMouseWarp") == 1, "target lock warp routed");
            string[] actions = { "ForcePressed", "ForceReleased", "AreaPressed", "AreaReleased", "Attack", "AttackRelease", "Special", "Action", "PickUp", "Interact", "ConjureWater", "ConjureLife", "ConjureShield", "ConjureCold", "ConjureLightning", "ConjureArcane", "ConjureEarth", "ConjureFire" };
            foreach (string action in actions) Require(Calls(baseline, avatar, action) == Calls(input, avatar, action), "preserved native action " + action);
            Console.WriteLine("PASS: render capture/Present diagnostics, native FPS routing and " + actions.Length + " spell/action call counts");
        }
    }
}
