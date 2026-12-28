using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class VerifyNative {
    static bool HasCall(MethodDefinition method,string name) {
        return method.Body.Instructions.Any(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name==name);
    }
    static void Check(bool value,string label){
        if(!value)throw new InvalidDataException(label);
        Console.WriteLine(label);
    }
    public static void Main(string[] args){
        using(var ass=AssemblyDefinition.ReadAssembly(args[0])){
            var scene=ass.MainModule.GetType("PolygonHead.Scene");
            var list=scene.Fields.Single(f=>f.Name=="mRenderableObjects");
            Check(!list.IsPublic && !list.IsStatic && list.FieldType.FullName=="System.Collections.Generic.List`1<PolygonHead.IRenderableObject>[]","Native Scene.mRenderableObjects list per channel.");
            var model=ass.MainModule.GetType("PolygonHead.Models.BiTreeModel");
            var draw=model.NestedTypes.Single(t=>t.Name=="RenderData");
            Check(!draw.IsNestedPublic&&draw.Interfaces.Any(i=>i.InterfaceType.FullName=="PolygonHead.IRenderableObject"),"Native BiTreeModel.RenderData identity.");
            foreach(string name in new[]{"Draw","DrawDepth","DrawShadows"}){
                var method=scene.Methods.Single(m=>m.Name==name);
                Check(HasCall(method,"get_Indices")&&HasCall(method,"set_Indices")&&HasCall(method,name=="Draw"?"Draw":"DrawShadow"),name+" uses supplied indices.");
            }
            foreach(string name in new[]{"PolygonHead.IRenderableObject.Draw","DrawShadow"}){
                var method=draw.Methods.Single(m=>m.Name==name);
                Check(HasCall(method,"Draw")&&!HasCall(method,"set_Indices"),name+" delegates with current binding.");
            }
            var clear=scene.Methods.Single(m=>m.Name=="ClearObjects");
            Check(HasCall(clear,"Clear")&&clear.Body.Instructions.Any(i=>i.Operand is FieldReference&&((FieldReference)i.Operand).Name=="mRenderableObjects"),"Scene clears per-frame list.");
        }
    }
}
