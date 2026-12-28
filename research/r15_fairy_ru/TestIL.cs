using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
class TestIL {
 static void Check(bool cond,string msg){if(!cond)throw new Exception(msg);}
 static void Main(string[] args) {
  var patch=Assembly.LoadFrom("Candidate.dll").GetType("PatchMagicka");
  var flags=BindingFlags.NonPublic|BindingFlags.Static;
  using(var game=AssemblyDefinition.ReadAssembly(new MemoryStream(File.ReadAllBytes(args[0]))))
  using(var mod=AssemblyDefinition.ReadAssembly("Captions.exe")) {
   var box=(MethodDefinition)patch.GetMethod("FairyBox",flags).Invoke(null,new object[]{game});
   var original=box.Body.Instructions.ToList();
   Check(original.Any(i=>i.Offset==0x54&&i.OpCode==OpCodes.Stfld),"line");
   Check(original.Any(i=>i.Offset==0xb3&&i.OpCode==OpCodes.Callvirt),"name");
   var apply=patch.GetMethod("InstallFairyCaption",flags);
   apply.Invoke(null,new object[]{game,mod});
   Check(box.Body.Instructions.Count==original.Count+4,"instruction count");
   var hooks=box.Body.Instructions.Where(i=>i.OpCode==OpCodes.Call&&((MethodReference)i.Operand).Name=="FairyCaption").ToList();
   Check(hooks.Count==2,"hook count");
   foreach(var i in hooks){
    var r=(MethodReference)i.Operand;
    Check(r.ReturnType.FullName=="System.String"&&r.Parameters.Count==2&&r.Parameters[0].ParameterType.FullName=="System.String"&&r.Parameters[1].ParameterType.FullName=="System.Int32","signature");
    Check(i.Previous.Operand==box.Parameters[5],"owner argument");
    Check(!box.Body.Instructions.Any(j=>j.Operand==i.Next),"no branch bypass");
   }
   Check(hooks[0].Next.OpCode==OpCodes.Stfld&&((FieldReference)hooks[0].Next.Operand).Name=="mString","caption");
   Check(hooks[1].Next.OpCode==OpCodes.Callvirt&&((MethodReference)hooks[1].Next.Operand).Name=="SetText","title");
   var extra=box.Body.Instructions.Except(original).ToList();
   Check(extra.Count==4&&hooks.All(i=>extra.Contains(i)&&extra.Contains(i.Previous)),"only two argument/hook pairs added");
   Check(box.Body.Instructions.Except(extra).SequenceEqual(original),"stock instruction sequence");
   bool refused=false;
   try{apply.Invoke(null,new object[]{game,mod});}catch(TargetInvocationException ex){refused=ex.InnerException is InvalidOperationException;}
   Check(refused,"repeated patch");
   Console.WriteLine("PASS: Cecil in-memory copy, TextBox.Initialize IL_0054 and IL_00b3, signature, owner ID, no branch bypass, original order retained, duplicate refused. No game assembly written.");
  }
 }
}
