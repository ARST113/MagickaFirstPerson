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
  Type t=mod.GetType("MagickaFirstPerson.CastleDungeon",true);
  foreach(ConstructorInfo ctor in t.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic))Prepare(ctor);
  MethodInfo bank=t.GetMethod("MarketBank",BindingFlags.NonPublic|BindingFlags.Instance);
  Prepare(bank);
  Prepare(t.GetMethod("Dispose"));
  MethodInfo fold=t.GetMethod("FoldMarketBank",BindingFlags.NonPublic|BindingFlags.Static);
  Prepare(fold);
  byte[] bytes=File.ReadAllBytes(Path.Combine(args[1],"coast0.vertices"));
  float[] data=new float[bytes.Length/4];
  Buffer.BlockCopy(bytes,0,data,0,bytes.Length);
  if (!(bool)fold.Invoke(null,new object[]{data}))throw new Exception("Original mesh rejected");
  Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
  File.WriteAllBytes(Path.Combine(args[1],"folded.vertices"),bytes);
  if ((bool)fold.Invoke(null,new object[]{data}))throw new Exception("Modified mesh accepted");
  if ((bool)fold.Invoke(null,new object[]{new float[300]}))throw new Exception("Wrong size accepted");
  Console.WriteLine("OK original mesh accepted, modified or wrong-size data rejected.");
 }
}
