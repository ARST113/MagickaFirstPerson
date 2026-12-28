using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
internal class CheckJit {
 const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
 static int Main(){
  try{
   var game=Assembly.LoadFrom("Magicka.exe");
   var mod=Assembly.LoadFrom("MagickaFirstPerson.dll");
   var hook=mod.GetType("MagickaFirstPerson.RuntimeHooks");
   var cp=hook.GetMethod("RuinCheckpoint",Flags);
   var enter=hook.GetNestedType("RuinGate",Flags).GetMethod("Arrive",Flags);
   foreach(var m in game.GetType("Magicka.GameLogic.GameStates.PlayState").GetMethods(Flags)){
    if(m.Name!="ApplyState"||m.GetParameters().Length!=2)continue;
    foreach(var test in new MethodInfo[]{cp,enter,m}){
     RuntimeHelpers.PrepareMethod(test.MethodHandle);
     Console.WriteLine("OK CLR2 JIT "+test.Name);
    }
    return 0;
   }
   throw new Exception("missing ApplyState");
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
