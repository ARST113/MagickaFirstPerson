// Read-only stock assemblies. Test the changed renderer hook on an in-memory
// metadata model, then re-read the serialized in-memory method for branch checks.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
class ILProbe
{
    // INSERT_PATCH
    static void Check(bool ok,string reason)
    { if(!ok) throw new InvalidOperationException(reason); }
    static string Name(Instruction i)
    {
        MemberReference m=i.Operand as MemberReference;
        return m==null?"":m.Name;
    }
    static MethodDefinition Renderer(AssemblyDefinition asm)
    {return asm.MainModule.GetType("PolygonHead.RenderManager").Methods.Single(m=>m.Name=="RenderScene" && m.Parameters.Count==4 && m.Parameters[2].ParameterType.FullName=="System.Single");}
    static void Paths(AssemblyDefinition asm)
    {
        MethodDefinition render=Renderer(asm);
        render.Body.SimplifyMacros();
        var list=render.Body.Instructions.ToList();
        var post=list.Single(i=>Name(i)=="DrawPost");
        var early=list.Single(i=>Name(i)=="DrawSlowViewmodel");
        var normal=list.Single(i=>Name(i)=="DrawViewmodel");
        var guis=list.Where(i=>Name(i)=="DrawGui").ToArray();
        var target=list.Single(i=>Name(i)=="mGUIBuffer" && i.Next.OpCode==OpCodes.Callvirt && Name(i.Next)=="SetRenderTarget" && i.Offset<guis[0].Offset);
        var secondary=list.Last(i=>Name(i)=="mSecondaryBuffer" && i.Offset<post.Offset);
        var filter=list.Last(i=>Name(i)=="PostProcess" && i.Offset<guis[0].Offset);
        Check(guis.Length==2 && secondary.Offset<post.Offset && post.Offset<early.Offset && early.Offset<target.Offset &&
            target.Offset<filter.Offset && filter.Offset<normal.Offset && normal.Offset<guis[0].Offset && guis[0].Offset<guis[1].Offset,"wrong order");
        Check(Name(secondary.Next)=="SetRenderTarget" && Name(filter.Previous)=="mFilterEffect","wrong filter");
        Check(post.Next.Next.Next==early && early.Next.OpCode==OpCodes.Stloc,"early slot");
        Check(((MethodReference)early.Operand).ReturnType.FullName=="System.Boolean","slot type");
        foreach(Instruction call in new[]{early,normal}){
            Check(call.OpCode==OpCodes.Call && call.Previous.OpCode==OpCodes.Ldarg &&
                call.Previous.Operand==render.Parameters[1] && call.Previous.Previous.OpCode==OpCodes.Ldarg &&
                call.Previous.Previous.Operand==render.Parameters[0],"args");
        }
        var branch=normal.Previous.Previous.Previous;
        Check(branch.OpCode==OpCodes.Brtrue && branch.Operand==normal.Next && normal.Next.Next.Next.Next==guis[0],"wrong branch");
        Check(branch.Previous.OpCode==OpCodes.Ldloc && branch.Previous.Operand==early.Next.Operand,"wrong decision variable");
        Check(!list.Any(i=>i.Offset>post.Offset && i.Offset<branch.Offset &&
            (i.OpCode.FlowControl==FlowControl.Branch || i.OpCode.FlowControl==FlowControl.Cond_Branch)),"unexpected branch");
        foreach(bool slow in new[]{true,false}){
            int draws=0,huds=0,filters=0;
            for(var i=post;i!=guis[0].Next;i=i.Next){
                if(i==early && slow)draws++;
                if(i==filter)filters++;
                if(i==branch && slow)i=(Instruction)i.Operand;
                if(i==normal)draws++;
                if(i==guis[0])huds++;
            }
            Check(draws==1 && filters==1 && huds==1,"wrong pass count");
        }
        Console.WriteLine("PASS serialized RenderScene, both routes single draw + filter, both HUD calls intact");
        Console.WriteLine("IL offsets {0:X4} DrawPost, {1:X4} optional draw, {2:X4} mGUIBuffer, {3:X4} filter, {4:X4} fallback, {5:X4}/{6:X4} native HUDs",
            post.Offset,early.Offset,target.Offset,filter.Offset,normal.Offset,guis[0].Offset,guis[1].Offset);
    }
    static void CheckTiming(AssemblyDefinition game) {
        foreach(string variant in new[]{"TimeWarp","TimeWarpStaff"}) {
            var t=game.MainModule.GetType("Magicka.GameLogic.Entities.Abilities.SpecialAbilities."+variant);
            foreach(string method in new[]{"Update","OnRemove"}) {
                var instructions=t.Methods.Single(m=>m.Name==method).Body.Instructions;
                Check(instructions.Any(i=>Name(i)=="set_Saturation") && instructions.Any(i=>Name(i)=="set_TimeMultiplier"),
                    variant+"."+method);
            }
            Console.WriteLine("PASS {0} changes time and saturation on update and restores on removal",variant);
        }
    }
    static int Main(string[] args)
    {
        try {
            using(var game=AssemblyDefinition.ReadAssembly(args[0]))CheckTiming(game);
            using(var engine=AssemblyDefinition.ReadAssembly(args[1]))
            using(var mock=AssemblyDefinition.ReadAssembly(args[2]))
            using(MemoryStream stream=new MemoryStream()){
                TypeDefinition hooks=mock.MainModule.GetType("MagickaFirstPerson.RuntimeHooks");
                PatchIndoorFill(engine,hooks);
                engine.Write(stream);
                stream.Position=0;
                using(var reread=AssemblyDefinition.ReadAssembly(stream))Paths(reread);
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
