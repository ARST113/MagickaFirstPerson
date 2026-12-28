using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

public static class JitProbe {
 static string root;
 static Assembly Resolve(object sender, ResolveEventArgs args){
  string name=new AssemblyName(args.Name).Name;
  if(name=="Magicka") return Assembly.LoadFrom(Path.Combine(root,"Magicka.exe.before_firstperson_v11042"));
  string file=Path.Combine(root,name+".dll");
  if(name=="PolygonHead"||name=="MagickaFirstPerson")
    file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".dll");
  if(File.Exists(file))return Assembly.LoadFrom(file);
  return null;
 }
 static void Prepare(MethodBase method){
  RuntimeHelpers.PrepareMethod(method.MethodHandle);
  Console.WriteLine("OK "+method.DeclaringType+"::"+method.Name);
 }
 public static void Main(string[] args){
  root=Path.GetFullPath(args[0]);
  AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(Resolve);
  Console.WriteLine("CLR "+Environment.Version+" bits "+(8*IntPtr.Size));
  string folder=AppDomain.CurrentDomain.BaseDirectory;
  Assembly ph=Assembly.LoadFrom(Path.Combine(folder,"PolygonHead.dll"));
  Assembly mod=Assembly.LoadFrom(Path.Combine(folder,"MagickaFirstPerson.dll"));
  Type t=mod.GetType("MagickaFirstPerson.RuntimeHooks",true);
  Prepare(t.GetMethod("NightLight"));
  Prepare(t.GetMethod("ClearLightBuffer"));
  Prepare(t.GetMethod("DrawLocalLight"));
  Prepare(t.GetNestedType("Moonlight",BindingFlags.NonPublic).GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic)[0]);
  Prepare(ph.GetType("PolygonHead.Scene",true).GetMethod("DrawLights"));
  Prepare(ph.GetType("PolygonHead.Scene",true).GetMethod("DrawLightShadows"));
  Console.WriteLine("No game methods invoked.");
 }
}
