// Read-only semantic comparison. Ignores PE timestamps/MVID; never loads game code.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

class CompareRuntimeIL {
 static string Operand(object value) {
  if(value==null)return "";
  Instruction target=value as Instruction;if(target!=null)return "IL_"+target.Offset;
  Instruction[] targets=value as Instruction[];
  if(targets!=null){StringBuilder b=new StringBuilder();foreach(Instruction i in targets)b.Append(i.Offset+",");return b.ToString();}
  MethodReference method=value as MethodReference;if(method!=null)return method.FullName;
  FieldReference field=value as FieldReference;if(field!=null)return field.FullName;
  TypeReference type=value as TypeReference;if(type!=null)return type.FullName;
  VariableDefinition variable=value as VariableDefinition;if(variable!=null)return variable.Index+":"+variable.VariableType.FullName;
  ParameterDefinition parameter=value as ParameterDefinition;if(parameter!=null)return parameter.Index+":"+parameter.ParameterType.FullName;
  if(value is float)return BitConverter.ToString(BitConverter.GetBytes((float)value));
  if(value is double)return BitConverter.ToString(BitConverter.GetBytes((double)value));
  return Convert.ToString(value,CultureInfo.InvariantCulture);
 }
 static void AddType(TypeDefinition type,SortedDictionary<string,string> data) {
  data["type:"+type.FullName]=type.Attributes+":"+(type.BaseType==null?"":type.BaseType.FullName);
  foreach(FieldDefinition f in type.Fields)data["field:"+f.FullName]=f.Attributes+":"+(f.HasConstant?Operand(f.Constant):"");
  foreach(MethodDefinition method in type.Methods) {
   StringBuilder b=new StringBuilder();b.Append(method.Attributes);
   if(method.HasBody) {
    b.Append(" init="+method.Body.InitLocals);
    foreach(VariableDefinition v in method.Body.Variables)b.Append(" local:"+v.VariableType.FullName);
    foreach(Instruction i in method.Body.Instructions)b.Append("\n"+i.OpCode.Code+" "+Operand(i.Operand));
    foreach(ExceptionHandler h in method.Body.ExceptionHandlers)
     b.Append("\nhandler "+h.HandlerType+" "+Operand(h.CatchType)+" "+Operand(h.TryStart)+" "+Operand(h.TryEnd)+" "+Operand(h.HandlerStart)+" "+Operand(h.HandlerEnd)+" "+Operand(h.FilterStart));
   }
   data["method:"+method.FullName]=b.ToString();
  }
  foreach(TypeDefinition nested in type.NestedTypes)AddType(nested,data);
 }
 static SortedDictionary<string,string> Read(string path) {
  SortedDictionary<string,string> result=new SortedDictionary<string,string>();
  using(ModuleDefinition module=ModuleDefinition.ReadModule(path)) {
   foreach(AssemblyNameReference r in module.AssemblyReferences)result["reference:"+r.Name]=r.FullName;
   foreach(TypeDefinition type in module.Types)AddType(type,result);
  }
  return result;
 }
 static int Main(string[] args) {
  try {
   SortedDictionary<string,string> before=Read(args[0]),after=Read(args[1]);
   SortedDictionary<string,string> keys=new SortedDictionary<string,string>();
   foreach(string key in before.Keys)keys[key]="";foreach(string key in after.Keys)keys[key]="";
   List<string> changes=new List<string>();
   foreach(string key in keys.Keys){string a,b;if(!before.TryGetValue(key,out a)||!after.TryGetValue(key,out b)||a!=b)changes.Add(key);}
   List<string> lines=new List<string>();lines.Add("staged="+Path.GetFullPath(args[0]));lines.Add("current_source="+Path.GetFullPath(args[1]));
   lines.Add("checked_items="+keys.Count);lines.Add("changed_items="+changes.Count);lines.AddRange(changes);File.WriteAllLines(args[2],lines.ToArray());
   foreach(string key in changes) {
    string a,b;before.TryGetValue(key,out a);after.TryGetValue(key,out b);
    lines.Add("\n--- STAGED: "+key+" ---\n"+a+"\n--- CURRENT SOURCE ---\n"+b);
   }
   File.WriteAllLines(args[2]+".details.txt",lines.ToArray());
   Console.WriteLine("RUNTIME_IL_COMPARE checked="+keys.Count+" changed="+changes.Count);
   foreach(string key in changes)Console.WriteLine(key);
   return changes.Count==0?0:2;
  }catch(Exception error){Console.Error.WriteLine(error);return 1;}
 }
}
