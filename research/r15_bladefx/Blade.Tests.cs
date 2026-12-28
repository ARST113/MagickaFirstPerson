using System;
using System.IO;
using Magicka;
using Magicka.GameLogic.Spells;
using Magicka.GameLogic.Entities.Items;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FirstPersonMod.Research.Hands;
class BladeTests {
 static void Check(bool a,string s){if (!a) throw new Exception(s);}
 static Vector3 Point(string file,string tag){
  byte[] bytes=File.ReadAllBytes(file+"_0.bin");
  int i=Encoding.ASCII.GetString(bytes).IndexOf(tag,StringComparison.OrdinalIgnoreCase);
  Check(i>=0,"anchor "+file+" "+tag);
  int k=i+tag.Length+48;
  return new Vector3(BitConverter.ToSingle(bytes,k),BitConverter.ToSingle(bytes,k+4),BitConverter.ToSingle(bytes,k+8));
 }
 static Vector2 Screen(Vector3 v){return new Vector2(400f,225f)+new Vector2(v.X,-v.Y)*309.686f/-v.Z;}
 static void Main(){
  System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
  BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
  Type t=typeof(NativeStaffTrial).GetNestedType("BladeData", BindingFlags.NonPublic);
  foreach(string n in new string[]{"A","B","Time","Color","Map"})Check(t.GetField(n,flags).GetValue(null)!=null,n);
  Item item=(Item)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Item));
  GC.SuppressFinalize(item);
  StaticEquatableList<Spell> slots=new StaticEquatableList<Spell>(5);
  typeof(Item).GetField("mSpellQueue",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(item,slots);
  Check(!item.SpellCharged,"pickup");
  Spell spell=new Spell();
  spell.Element=Elements.Ice|Elements.Arcane|Elements.Shield|Elements.Lightning;
  spell.IceMagnitude=2f;spell.LightningMagnitude=spell.ShieldMagnitude=spell.ArcaneMagnitude=1f;
  Vector3 tint=spell.GetColor();
  Check((tint-new Vector3(1.3875f,.825f,1f)).Length()<1e-4f,"native color");
  foreach(Elements e in new Elements[]{Elements.Ice,Elements.Ice,Elements.Lightning,Elements.Arcane,Elements.Shield}){
    Spell one=new Spell();one.Element=e;slots.Add(one);Check(item.SpellCharged,"charging");
  }
  slots.Clear();Check(!item.SpellCharged,"consumed");
  Console.WriteLine("PASS 0/1/2/3/4/5/0 real Item.SpellCharged. Stock 2 ice, lightning, arcane, shield Spell.GetColor={0}",tint);
  byte[] map=File.ReadAllBytes("bladeElements.bin");
  Check(BitConverter.ToInt32(map,59)==64&&BitConverter.ToInt32(map,63)==32,"texture");
  VertexPositionTexture[] v=new VertexPositionTexture[8];
  int hits=0,all=0;
  Check(!NativeStaffTrial.ChargeStrip(Vector3.Zero,Vector3.Zero,Matrix.Identity,null,v),"at lens");
  Check(!NativeStaffTrial.ChargeStrip(Vector3.Forward,Vector3.Forward,Matrix.Identity,null,v),"identical");
  Check(!NativeStaffTrial.ChargeStrip(Vector3.Forward,Vector3.Up*float.NaN,Matrix.Identity,null,v),"bad");
  foreach(string file in new string[]{"sword_blunt","sword_sharp","excalibur","sword_cold","sword_flaming","warhammer","gungnr"}){
   Vector3 a=Point(file,"effect0"),b=Point(file,"effect1");
   bool spear=file=="gungnr";
   Vector3 axis=Point(file,"attach0");
   Matrix pre=Matrix.CreateScale(1.02f*(file=="sword_flaming"?1.035f:1.14f))*
     (spear?Matrix.CreateRotationX(MathHelper.Pi):(Matrix)typeof(NativeHandsCandidate).GetMethod("AimAxis",flags).Invoke(null,new object[]{axis,Vector3.Up}));
   int cases=0,ok=0;
   for(int cut=0;cut<4;cut++)for(int k=0;k<=200;k++){
    float s=k*.005f;
    SwordStroke p=spear?SwordStroke.Gungnir(s,.40f):file=="warhammer"?SwordStroke.Hammer(s,.40f):
     file=="excalibur"?SwordStroke.Excalibur(s,.40f,(SwordCut)cut,MathHelper.ToRadians(72)):
     file=="sword_cold"?SwordStroke.Chill(s,.40f,(SwordCut)cut,MathHelper.ToRadians(72)):
     file=="sword_flaming"?SwordStroke.LongBlade(s,.40f,(SwordCut)cut,MathHelper.ToRadians(72),0f,41f):SwordStroke.Sample(s,.40f,(SwordCut)cut);
    Matrix visual=pre*p.Transform(Matrix.Identity,Vector3.Zero);
    ++cases;
    if(!NativeStaffTrial.ChargeStrip(a,b,visual,spear?"weapon_gungnr":file=="sword_blunt"?"weapon_blunt_blade":file,v)){
     Check(k!=0,"idle failed "+file);continue;
    }
    ++ok;
    Vector3 start=Vector3.Transform(spear?Vector3.Lerp(a,b,.81f):a,visual),end=Vector3.Transform(file=="sword_blunt"?new Vector3(b.X,1.017f,b.Z):b,visual);
    Check(((v[2].Position+v[3].Position)*.5f-start).Length()<1e-5f,"start");
    Check(((v[4].Position+v[5].Position)*.5f-end).Length()<1e-5f,"end");
    Check(v[0].TextureCoordinate.X==0f&&v[2].TextureCoordinate.X==.25f&&v[4].TextureCoordinate.X==.75f&&v[6].TextureCoordinate.X==1f,"UV");
    for(int i=0;i<8;i+=2){
     Check((Screen(v[i].Position)-Screen(v[i+1].Position)).Length()<124f,"wide");
    }
    if(cut==0&&k==0){
     Console.WriteLine("{0}: {1} to {2}",file,Screen(start),Screen(end));
     if(file=="sword_blunt"){
      Check((Screen(start)-new Vector2(605,320)).Length()<28f,"guard");
      Check((Screen(end)-new Vector2(537,76)).Length()<35f,"tip");
     }
    }
   }
   hits+=ok; all+=cases;
  }
  Console.WriteLine("PASS {0}/{1} charged pose strips, clipping or degenerate={2}",hits,all,all-hits);
 }
}
