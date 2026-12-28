using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
class Inspect {
    const string Hud="Magicka.GameLogic.UI.KeyboardHUD/RenderData";
    const BindingFlags Flags = BindingFlags.Static|BindingFlags.NonPublic;
    static void Check(bool yes,string message) { if(!yes)throw new Exception(message); }
    static void Send(AssemblyDefinition asm, BinaryWriter pipe) {
        using (var stream = new MemoryStream()) {
            asm.Write(stream);
            pipe.Write((int)stream.Length); pipe.Write(stream.GetBuffer(),0,(int)stream.Length);
        }
    }
    static bool Call(Instruction i,string name){
        var m=i.Operand as MethodReference;
        return m!=null&&m.Name==name;
    }
    static bool Field(Instruction i, string name){
        var field=i.Operand as FieldReference;
        return field!=null && field.Name==name;
    }
    static void CheckIL(AssemblyDefinition asm) {
        var t=asm.MainModule.GetType(Hud);
        var draw=t.Methods.Single(m=>m.Name=="Draw");
        var icon=t.Methods.Single(m=>m.Name=="DrawIcon");
        var mask=t.Fields.Single(m=>m.Name=="mFpsUpperKeys");
        Check(!mask.IsStatic && mask.IsPrivate,"layer must be private per render data");
        draw.Body.SimplifyMacros();
        icon.Body.SimplifyMacros();
        var d=draw.Body.Instructions;
        Check(d[0].OpCode==OpCodes.Ldarg && Call(d[1],"ShowUpperElementKeys") && d[2].Operand==mask,"frame snapshot");
        var calls=d.Where(i=>Call(i,"DrawIcon")).ToArray();
        int[] order={1,4,6,5,7,0,2,3};
        Check(calls.Length==8,"missing icons");
        for(int j=0;j<calls.Length;j++) {
            var c=calls[j];
            Check((int)c.Previous.Previous.Previous.Operand==order[j],"changed icon");
            Check((int)c.Previous.Previous.Previous.Previous.Operand==j/2,"changed column");
            Check((float)c.Previous.Operand==60f*(j%2),"changed row");
        }
        var body=icon.Body.Instructions;
        var patch=body.Single(i=>Call(i,"ElementKeyColor"));
        var labels=body.Single(i=>Field(i,"mKeyTexts"));
        Check(Call(patch.Next,"set_Color"),"tint must be consumed immediately");
        Check(patch.Previous.OpCode==OpCodes.Ldloca && patch.Previous.Previous.Operand==mask,"bad glyph out");
        Check(labels.Next.OpCode==OpCodes.Ldloc && labels.Next.Operand==patch.Previous.Operand &&
            labels.Next.Next.OpCode==OpCodes.Ldelem_Ref,"glyph not read from native text array");
        Check(body.Count(i=>Field(i,"Intensity"))==3&&body.Count(i=>Field(i,"Saturation"))==1,"native feedback changed");
        Check(body.Count(i=>Call(i,"DrawPrimitives"))==3,"missing original icon, keycap or shadow");
        Check(body.All(i=>!Call(i,"SetText")&&!Call(i,"UpdateControls")),"per-frame text allocation");
        var owner=asm.MainModule.GetType("Magicka.GameLogic.UI.KeyboardHUD");
        var updates=owner.Methods.Single(m=>m.Name=="UpdateControls");
        updates.Body.SimplifyMacros();
        var bindings=updates.Body.Instructions.Where(i=>Call(i,"KeyToString")).ToArray();
        int[] key={6,0,3,7,4,5,1,2};
        Check(bindings.Length==8,"key count");
        for(int i=0;i<8;i++)Check((int)bindings[i].Previous.Operand==key[i],"text cache has wrong order");
        updates.Body.OptimizeMacros();draw.Body.OptimizeMacros();icon.Body.OptimizeMacros();
    }
    // Keep the real Draw sequence, RGB fetch and display-index calculation.
    // Replace GPU calls in a second memory copy with recording arrays.
    static void Mock(AssemblyDefinition asm,AssemblyDefinition mod) {
        var t=asm.MainModule.GetType(Hud);
        var draw=t.Methods.Single(m=>m.Name=="Draw");
        var icon=t.Methods.Single(m=>m.Name=="DrawIcon");
        var d=draw.Body.Instructions;
        var start=d.Single(i=>i.OpCode==OpCodes.Ldc_R4 && (float)i.Operand==25f);
        var first=d.First(i=>Call(i,"DrawIcon"));
        var last=d.Last(i=>Call(i,"DrawIcon"));
        while(d[3]!=start)d.RemoveAt(3);
        while(last.Next!=null)draw.Body.GetILProcessor().Remove(last.Next);
        draw.Body.GetILProcessor().Emit(OpCodes.Ret);
        var testInput=mod.MainModule.GetType("MagickaFirstPerson.RuntimeHooks").Fields.SingleOrDefault(f=>f.Name=="SecondSpellLayer");
        var il=draw.Body.GetILProcessor();
        if(testInput!=null) {
            var shift=asm.MainModule.ImportReference(testInput);
            // Test an input edge immediately after the first queued icon.
            il.InsertAfter(first,il.Create(OpCodes.Stsfld,shift));
            il.InsertAfter(first,il.Create(OpCodes.Ldc_I4_0));
            il.InsertAfter(first,il.Create(OpCodes.Ldsfld,shift));
            il.InsertAfter(first.Next.Next,il.Create(OpCodes.Ceq));
        }
        icon.Body.SimplifyMacros();
        var code=icon.Body.Instructions;
        var rgb=code.Single(i=>Call(i,"set_Saturation")).Next.Next.Next;
        var hook=code.Single(i=>Call(i,"ElementKeyColor"));
        var glyph=(VariableDefinition)hook.Previous.Operand;
        var tint=((MethodReference)hook.Operand).ReturnType;
        var color=new VariableDefinition(tint);
        icon.Body.Variables.Add(color);
        while(code[0]!=rgb)code.RemoveAt(0);
        while(hook.Next!=null)code.RemoveAt(code.Count-1);
        il=icon.Body.GetILProcessor();
        il.Emit(OpCodes.Stloc,color);
        foreach (string fieldName in new[]{"ProbeGlyphs","ProbeColors"}) {
            bool isLabel=fieldName=="ProbeGlyphs";
            var element=isLabel?asm.MainModule.TypeSystem.Int32:tint;
            var field=new FieldDefinition(fieldName,Mono.Cecil.FieldAttributes.Public,new ArrayType(element));
            t.Fields.Add(field);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld,field);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Ldloc,isLabel?glyph:color);
            il.Emit(OpCodes.Stelem_Any,element);
        }
        il.Emit(OpCodes.Ret);icon.Body.OptimizeMacros();
    }
    static int Main(string[] args) {
        try {
            var patch=Assembly.LoadFrom("PatchProbe.dll").GetType("PatchMagicka",true);
            using (var staged=AssemblyDefinition.ReadAssembly(args[0]))
            using (var mod=AssemblyDefinition.ReadAssembly("MagickaFirstPerson.dll"))
            using (var pipe=new BinaryWriter(Console.OpenStandardOutput())) {
                patch.GetMethod("InstallElementKeys",Flags).Invoke(null,new object[]{staged,mod});
                patch.GetMethod("VerifyAim",Flags).Invoke(null,new object[]{staged,Hud,"Draw",1,"ShowUpperElementKeys",1});
                patch.GetMethod("VerifyAim",Flags).Invoke(null,new object[]{staged,Hud,"DrawIcon",4,"ElementKeyColor",1});
                CheckIL(staged);
                Send(staged,pipe);
                Mock(staged,mod);
                staged.Name.Name="LayerHudMock";
                Send(staged,pipe);
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

