using System;
using System.IO;
using System.Linq;
using System.Globalization;
using Microsoft.Xna.Framework;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Reflection;
internal static class DreamTest {
 static void Check(bool ok,string name){if(!ok) throw new Exception(name);}
 static float F(string s){return float.Parse(s,CultureInfo.InvariantCulture);}
 static void Main(string[] args){
  var game=AssemblyDefinition.ReadAssembly(args[0]);
  var mod=AssemblyDefinition.ReadAssembly("Hooks.dll");
  var t=game.MainModule.GetType("Magicka.GameLogic.Entities.Bosses.Grimnir");
  var m=t.Methods.Single(x=>x.Name=="TeleportPlayers");
  var old=m.Body.Instructions.Where(x=>x.Operand is MethodReference).Select(x=>x.Operand.ToString()).ToArray();
  var move=m.Body.Instructions.Single(x=>x.Operand is MethodReference && ((MethodReference)x.Operand).Name=="MoveTo");
  var end=move.Next;
  var skipped=m.Body.Instructions.Where(x=>x.Operand==end).ToArray();
  typeof(PatchMagicka).GetMethod("InstallDreamArrival",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{game,mod});
  var now=m.Body.Instructions.Where(x=>x.Operand is MethodReference).Select(x=>x.Operand.ToString()).ToArray();
  Check(now.Count(x=>x.Contains("::DreamArrival("))==1 && now.Count(x=>x.Contains("::MoveTo("))==1,"one posthook");
  Check(move.Previous.Previous.Previous.Previous.OpCode==OpCodes.Dup && move.Next.Next.OpCode==OpCodes.Ldsfld &&
    ((MethodReference)end.Previous.Operand).Name=="DreamArrival","post-placement");
  Check(skipped.Length>0 && skipped.All(x=>x.Operand==end),"inactive player branches");
  int at=0; foreach(var n in now) if(at<old.Length && old[at]==n) at++;
  Check(at==old.Length,"original order");
  Console.WriteLine("IL: all {0} calls preserved, {1} skipped-player branches unchanged, one post-MoveTo hook",old.Length,skipped.Length);
  var loc=File.ReadAllLines(args[1]).Skip(1).Select(line=>line.Split('\t')).Where(p=>p[0]=="point").ToDictionary(p=>p[1],p=>new Vector3(F(p[2]),F(p[3]),F(p[4])));
  string order="acfdeb";
  string[] names=t.Methods.Single(x=>x.Name==".cctor").Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldstr && ((string)i.Operand).StartsWith("spawn") && ((string)i.Operand).Length==7).Select(i=>(string)i.Operand).ToArray();
  Check(names.Length==24,"spawn count");
  float dHeading=0;
  for(int i=0;i<6;i++){
   char venue=order[i];
   Vector3 eye=loc["start"+venue+"0"];
   Vector3[] possible=Enumerable.Range(0,4).Select(k=>loc[names[4*i+k]]).ToArray();
   Check(names[4*i]=="spawn"+venue+"0","order");
   float yaw=-2f, goal;
   bool reset=Dream.DreamHeading(eye,possible,yaw,1f,out goal);
   Check(reset=="fde".Contains(venue),"cluster "+venue);
   Console.WriteLine("Arena {0} clustered={1}, yaw after test={2:F2}",venue,reset,MathHelper.ToDegrees(goal));
   if(!reset)continue;
   if(venue=='d') dHeading=goal;
   float keep;
   Check(!Dream.DreamHeading(eye,possible,goal,-.08f,out keep)&&keep==goal,"preserve");
   foreach(Vector3 p in possible) {
      float a=(float)Math.Atan2(p.X-eye.X,p.Z-eye.Z);
      Check(Math.Abs(MathHelper.WrapAngle(a-goal))<MathHelper.ToRadians(25f),"new cone");
      if(venue=='e') {
       float diff=Math.Abs(MathHelper.ToDegrees(MathHelper.WrapAngle(a-dHeading)));
       Check(diff>150f,"D-E blind");
       Console.WriteLine("D->E old offset {0:F1} deg, new {1:F1} deg",diff,Math.Abs(MathHelper.ToDegrees(MathHelper.WrapAngle(a-goal))));
      }
   }
   for(int a=-180;a<180;a++){
     float current=MathHelper.ToRadians(a);
     bool changes=Dream.DreamHeading(eye,possible,current,0f,out keep);
     if(!changes)Check(current==keep,"manual yaw");
     foreach(Vector3 p in possible){
       float delta=Math.Abs(MathHelper.WrapAngle((float)Math.Atan2(p.X-eye.X,p.Z-eye.Z)-keep));
       Check(delta<MathHelper.ToRadians(46f),"4:3 fov");
     }
   }
  }
  Console.WriteLine("PASS. No game entry point or writes to game files.");
 }
}
