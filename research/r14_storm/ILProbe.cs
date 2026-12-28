// Check precisely the new IL hook in memory on a clean original assembly.
// Do not save an altered executable or load any game code.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
internal static class ILProbe {
    // INSERT_PATCH
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    const string Hook="MagickaFirstPerson.RuntimeHooks";
    static string[] Calls(MethodDefinition m){
        return m.Body.Instructions.Where(i=>i.Operand is MethodReference).Select(i=>i.Operand.ToString()).ToArray();
    }
    static string[] Op(MethodDefinition m) {return m.Body.Instructions.Select(i=>i.ToString()).ToArray();}
    static void Main(string[] args) {
        using(var game=AssemblyDefinition.ReadAssembly(args[0]))
        using(var hook=AssemblyDefinition.ReadAssembly(args[1]))
        using(var poly=AssemblyDefinition.ReadAssembly(args[2])) {
            var post=GetMethod(poly,"PolygonHead.Effects.PostProcessingEffect","CreateVertices",0);
            var positions=post.Body.Instructions.Where(i=>i.OpCode==OpCodes.Newobj &&
                ((MethodReference)i.Operand).DeclaringType.FullName=="Microsoft.Xna.Framework.Vector3").ToArray();
            Check(positions.Length==4&&positions.All(i=>i.Previous.OpCode==OpCodes.Ldc_R4&&(float)i.Previous.Operand==1f),"post vertex Z");
            var render=poly.MainModule.GetType("PolygonHead.RenderManager").Methods.Single(m=>m.Name=="RenderScene"&&m.Body.Instructions.Count>100);
            var stages=render.Body.Instructions.Where(i=>i.Operand is MethodReference).ToArray();
            int add=Array.FindIndex(stages,i=>AimCall(i,"PolygonHead.Scene","DrawAdditive"));
            int effect=Array.FindIndex(stages,i=>AimCall(i,"PolygonHead.Scene","DrawPost"));
            Check(add>=0&&effect>add,"post after sky");
            Check(!stages.Skip(add).Take(effect-add).Any(i=>{
                var m=(MethodReference)i.Operand;
                return m.Name=="Clear"||m.Name=="set_DepthStencilBuffer";}),"depth buffer cleared before DrawPost");
            Console.WriteLine("PASS native post quad Z=1, Scene.DrawAdditive before particles and DrawPost with same depth binding");
            var update=GetMethod(game,"Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Blizzard","Update",2);
            var before=Op(update);
            var draw=GetMethod(game,BlizzardDrawType,"Draw",7);
            var calls=Calls(draw);
            var constants=draw.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldc_R4).Select(i=>(float)i.Operand).ToArray();
            Check(constants.Contains(180f)&&constants.Contains(240f)&&constants.Contains(1.4f)&&constants.Contains(1.8f)&&constants.Contains(2f),"fog profile");
            InstallBlizzardSky(game,hook);
            VerifyAim(game,BlizzardDrawType,"Draw",7,"DrawBlizzardFog",1);
            var at=draw.Body.Instructions.Single(i=>AimCall(i,Hook,"DrawBlizzardFog"));
            Check(at.OpCode==OpCodes.Call&&AimField(at.Previous,OpCodes.Ldfld,"mEffect")&&
                at.Previous.Previous.OpCode==OpCodes.Ldarg_0,"fog argument");
            var target=(MethodReference)at.Operand;
            Check(target.Parameters.Count==5&&target.Parameters[4].ParameterType.FullName=="PolygonHead.Effects.FogEffect","fog signature");
            Check(!target.HasThis&&target.ReturnType.FullName=="System.Void","hook return");
            Check(calls.Where(s=>!s.Contains("::DrawPrimitives(")).SequenceEqual(Calls(draw).Where(s=>!s.Contains("::DrawBlizzardFog("))),"native calls");
            Check(before.SequenceEqual(Op(update)),"gameplay");
            bool stopped=false;
            try{InstallBlizzardSky(game,hook);}catch(InvalidOperationException){stopped=true;}
            Check(stopped,"duplicate patch");
            Console.WriteLine("PASS original Blizzard.Draw, only DrawPrimitives replaced in memory, parameters, post pass lifecycle, native Update and reapply guard");
        }
    }
}
