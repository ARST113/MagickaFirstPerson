using System;
using System.Linq;
using System.IO;
using System.Reflection;
using Mono.Cecil;
using PolygonHead.ParticleEffects;
public static class EnumTest {
 static void Check(bool condition,string label) { if(!condition) throw new Exception(label); }
 static float Val(object f) {return f is float?(float)f:((KeyedValue[])f)[0].Value;}
 public static void Main(string[] args) {
    var game=AssemblyDefinition.ReadAssembly(args[0]);
    var mod=AssemblyDefinition.ReadAssembly("Hooks.dll");
    var method=game.MainModule.GetType("Magicka.GameLogic.Spells.SpellEffects.ProjectileSpell").Methods.Single(m=>m.Name=="CastUpdate");
    var old=method.Body.Instructions.Where(i=>i.Operand is MethodReference).Select(i=>i.Operand.ToString()).ToArray();
    typeof(PatchMagicka).GetMethod("InstallMissileAim",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{game,mod});
    var now=method.Body.Instructions.Where(i=>i.Operand is MethodReference).Select(i=>i.Operand.ToString()).ToArray();
    Check(now.Count(n=>n.Contains("::IceVolleyVisual("))==1 && now.Count(n=>n.Contains("::SpawnMissile("))==1,"Count");
    Check(Array.FindIndex(now,n=>n.Contains("::SpawnMissile("))+3==Array.FindIndex(now,n=>n.Contains("::IceVolleyVisual(")),"Placement");
    int at=0;
    foreach(var n in now) if(at<old.Length && old[at]==n) at++;
    Check(at==old.Length,"Original calls");
    Console.WriteLine("Stock IL in-memory only. Preserved all {0} calls in order. One IceVolleyVisual after SpawnMissile.",old.Length);
    var standard=VisualEffect.FromFile(Path.Combine(args[1],"ProjectileTrail_Ice.xml")).Emitters;
    var hit=VisualEffect.FromFile(Path.Combine(args[1],"ProjectileHit_Ice.xml")).Emitters;
    Check(IceTrail.Scale(hit,15)==null,"Hit changed");
    foreach(int count in new int[]{0,1,2,4,16,18}) Check(IceTrail.Scale(standard,count)==null,"Unexpected count");
    foreach(int count in new int[]{3,6,9,12,15}) {
        var local=IceTrail.Scale(standard,count);
        Check(local!=null && local.Count==3 && Object.ReferenceEquals(local,IceTrail.Scale(standard,count)),"Scale cache");
        int scaled=0, identical=0;
        for(int i=0;i<3;i++) {
           object a=standard[i],b=local[i]; Check(!Object.ReferenceEquals(a,b),"Emitter identity");
           foreach(var field in a.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic)){
              object av=field.GetValue(a), bv=field.GetValue(b);
              if(field.Name=="mAlphaMin" || field.Name=="mAlphaMax"){
                 Check(Val(av)==1f && Math.Abs(Val(bv)-1.5f/count)<1e-6f,"alpha "+field.Name+" "+Val(av)+" -> "+Val(bv));
                 scaled++;
              }else { Check(object.Equals(av,bv),field.Name); identical++; }
           }
        }
        Check(scaled==6,"Alpha count");
        Console.WriteLine("Stock PolygonHead v1 n={0} gain={1:F3} copied alpha fields={2}, other fields unchanged={3}",count,1.5f/count,scaled,identical);
    }
    Console.WriteLine("PASS. No rendering, game entry point or writes to game files.");
 }
}
