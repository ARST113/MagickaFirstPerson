using System;
using System.Linq;
using System.IO;
using System.Reflection;
using Mono.Cecil;
using PolygonHead.ParticleEffects;
public static class BeamTest {
 static void Check(bool condition,string label) { if(!condition) throw new Exception(label); }
 static float Val(object f) {return f is float?(float)f:((KeyedValue[])f)[0].Value;}
 public static void Main(string[] args) {
    var game=AssemblyDefinition.ReadAssembly(args[0]);
    var mod=AssemblyDefinition.ReadAssembly("BeamHooks.dll");
    var inits=game.MainModule.GetType("Magicka.GameLogic.Spells.Railgun").Methods.Where(m=>m.Name=="Initialize").ToArray();
    var primary=inits.Single(m=>m.Parameters[0].ParameterType.Name=="ISpellCaster");
    var other=inits.Single(m=>m!=primary);
    int unchanged=other.Body.Instructions.Count;
    var old=primary.Body.Instructions.Where(i=>i.Operand is MethodReference).Select(i=>i.Operand.ToString()).ToArray();
    typeof(PatchMagicka).GetMethod("InstallNearArcane",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{game,mod});
    var now=primary.Body.Instructions.Where(i=>i.Operand is MethodReference).Select(i=>i.Operand.ToString()).ToArray();
    Check(now.Count(n=>n.Contains("::NearArcaneVisual("))==1 && now.Count(n=>n.Contains("::StartEffect("))==2,"Count");
    Check(Array.FindLastIndex(now,n=>n.Contains("::StartEffect("))+3==Array.FindIndex(now,n=>n.Contains("::NearArcaneVisual(")),"Placement");
    int at=0;
    foreach(var n in now) if(at<old.Length && old[at]==n) at++;
    Check(at==old.Length && other.Body.Instructions.Count==unchanged,"Original calls");
    Console.WriteLine("Stock IL in-memory only. Preserved all {0} calls in order. One NearArcaneVisual after second StartEffect, child beam unchanged.",old.Length);
    var standard=VisualEffect.FromFile(Path.Combine(args[1],"Arcane_Hit.xml")).Emitters;
    Check(standard.Count==3,"Hit size");
    for(int i=0;i<3;i++) Check(BeamScale.Matches((ContinuousEmitter)standard[i],i),"Hit shape "+i);
    foreach(var f in new[]{"Life_Hit.xml","Arcane_Source.xml","Life_Source.xml"}){
        if(!File.Exists(Path.Combine(args[1],f)))continue;
        var test=VisualEffect.FromFile(Path.Combine(args[1],f)).Emitters;
        Check(test.Count!=3 || !Enumerable.Range(0,3).All(i=>test[i] is ContinuousEmitter && BeamScale.Matches((ContinuousEmitter)test[i],i)),"Unexpected match: "+f);
        Console.WriteLine("Skipped "+f);
    }
    float last=0;
    for(int i=0;i<=300;i++){
        float f=i/100f,k=BeamScale.Gain(f);
        Check(k>=last && k<=1f && k>=.14f && (f<2f || k==1f),"Gain "+f);
        if(i%50==0) Console.WriteLine("Distance {0:F2} gain={1:F3}",f,k);
        last=k;
    }
    Console.WriteLine("PASS. No rendering, game entry point or writes to game files.");
 }
}
