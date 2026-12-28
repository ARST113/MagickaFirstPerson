using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead;
using PolygonHead.Models;
using Magicka.Levels;
namespace PolygonHead {}
namespace PolygonHead.Models { class BiTreeRootNode {
 public int id;public object Effect=new RenderDeferredEffect(); public bool Visible=true;
} }
namespace Magicka.Levels {
    class GameScene {
        public class ModelStub { public BiTreeRootNode[] Trees=new BiTreeRootNode[100]; }
        public ModelStub Model = new ModelStub();
        public GameScene(){for (int i=0;i<100;i++) Model.Trees[i]=new BiTreeRootNode(){id=i};}
    }
}
class RuntimeHooks{public static float EnclosureEmissive=.3f;}
class RenderDeferredEffect{ public object DiffuseTexture0 = new object(); }
struct RenderDeferredMaterial{
	public Matrix WorldTransform;

	public float Alpha;

	public float Sharpness;

	public bool VertexColorEnabled;

	public bool UseMaterialTextureForReflectiveness;

	public object ReflectionMap;

	public bool DiffuseTexture0AlphaDisabled;

	public bool AlphaMask0Enabled;

	public Vector3 DiffuseColor0;

	public float SpecAmount0;

	public float SpecPower0;

	public float EmissiveAmount0;

	public float NormalPower0;

	public float Reflectiveness0;

	public object DiffuseTexture0;

	public object MaterialTexture0;

	public object NormalTexture0;

	public bool DiffuseTexture1AlphaDisabled;

	public bool AlphaMask1Enabled;

	public Vector3 DiffuseColor1;

	public float SpecAmount1;

	public float SpecPower1;

	public float EmissiveAmount1;

	public float NormalPower1;

	public float Reflectiveness1;

	public object DiffuseTexture1;

	public object MaterialTexture1;

	public object NormalTexture1;


 public void FetchFromEffect(RenderDeferredEffect e){
  DiffuseTexture0=e.DiffuseTexture0; NormalTexture0="n0"; MaterialTexture0="m0";
  DiffuseTexture1="d1"; NormalTexture1="n1"; MaterialTexture1="m1";
  DiffuseColor0=new Vector3(1);DiffuseColor1=new Vector3(.9f);
  SpecAmount0=.01f;SpecAmount1=.02f; SpecPower1=42;NormalPower1=.87f;Reflectiveness1=.02f;
  VertexColorEnabled=true; EmissiveAmount0=0; EmissiveAmount1=.04f;
  DiffuseTexture0AlphaDisabled=false; AlphaMask0Enabled=true; WorldTransform=Matrix.Identity;
 }
}
namespace MagickaFirstPerson {
 internal sealed partial class CastleDungeon {
  private sealed class Surface{
   private readonly BiTreeRootNode root;
   private readonly int[] ranges;
   private RenderDeferredMaterial material;
   private readonly BoundingBox bounds;
            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box)
                : this(source,spans,transform,box,false) { }

            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box, bool nativeLight)
            {
                bounds = box;
                root = source;
                ranges = spans;
                RenderDeferredEffect effect = source.Effect as RenderDeferredEffect;
                if (effect == null || effect.DiffuseTexture0 == null || !source.Visible)
                    throw new InvalidDataException("Missing native surface material");
                material.FetchFromEffect(effect);
                material.WorldTransform = transform;
                if (nativeLight) return;
                material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0,
                    Math.Min(RuntimeHooks.EnclosureEmissive, .075f));
            }
            internal Surface OpaqueLayer(bool second)
            {
                if (second)
                {
                    material.DiffuseTexture0 = material.DiffuseTexture1;
                    material.NormalTexture0 = material.NormalTexture1;
                    material.MaterialTexture0 = material.MaterialTexture1;
                    material.DiffuseColor0 = material.DiffuseColor1;
                    material.SpecAmount0 = material.SpecAmount1;
                    material.SpecPower0 = material.SpecPower1;
                    material.NormalPower0 = material.NormalPower1;
                    material.Reflectiveness0 = material.Reflectiveness1;
                    material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0,material.EmissiveAmount1);
                }
                material.DiffuseTexture1 = null;
                material.DiffuseTexture0AlphaDisabled = true;
                material.AlphaMask0Enabled = false;
                return WithoutVertexTint();
            }
            internal Surface WithoutVertexTint()
            {
                // This material is a local value copy. Keep the game's
                // source effect and the tint on all other faces untouched.
                material.VertexColorEnabled = false;
                return this;
            }

   public void Dump(){
    var m=material;
    if(m.EmissiveAmount0!=.075f)throw new Exception("Lighting floor changed");
    int key=m.VertexColorEnabled ? 0 : m.DiffuseTexture1!=null ? 1 :
        m.DiffuseTexture0==((RenderDeferredEffect)root.Effect).DiffuseTexture0 ? 2 : 3;
    if(key>=2&&(!m.DiffuseTexture0AlphaDisabled||m.AlphaMask0Enabled))throw new Exception("Not opaque");
    if(key==3&&((string)m.DiffuseTexture0!="d1"|| (string)m.MaterialTexture0!="m1"|| (string)m.NormalTexture0!="n1"||m.SpecPower0!=42||m.NormalPower0!=.87f||m.Reflectiveness0!=.02f||m.DiffuseColor0!=new Vector3(.9f)))throw new Exception("Wall maps changed");
    if(key<3&&((string)m.NormalTexture0!="n0"||(string)m.MaterialTexture0!="m0"||m.DiffuseColor0!=Vector3.One))throw new Exception("Base maps changed");
    var a=m.WorldTransform;
    for(int i=0;i<ranges.Length;i+=2){
     Console.Write("{0} {1} {2}",root.id,ranges[i],ranges[i+1]);
     foreach (float f in new float[] {a.M11,a.M12,a.M13,a.M21,a.M22,a.M23,a.M31,a.M32,a.M33,a.M41,a.M42,a.M43,bounds.Min.X,bounds.Min.Y,bounds.Min.Z,bounds.Max.X,bounds.Max.Y,bounds.Max.Z,key})
         Console.Write(" {0:R}",f);
     Console.WriteLine();
    }
   }
  }
  static void Dump(string name,Surface[] list){
    Console.WriteLine("scene="+name);
    foreach(var item in list)item.Dump();
  }
  static void Main(){
   System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
   var scene=new GameScene();
   Dump("sw_s2S",CryptRoom(scene));Dump("sw_s3",MonasteryRoom(scene));Dump("sw_s6",CastleStairs(scene));Dump("sw_s7BF",VladHall(scene));
   var r=new MarshBand(scene,20,new BoundingBox(-Vector3.One,Vector3.One));
   r.Mirror(1,new int[]{20,8},true,.389f,.022f);
   r.Source(4,152,new Vector3(-3.5331f,1.6843f,1.3021f),new Vector3(-0.0003f,0,9.9663f),new Vector3(0,7.3585f,0));
   r.Wall(-4.45f,11.21f,-4.45f,15.54f,-2.1f,10.23f,1,1);
   Dump("other",r.Pieces.ToArray());
  }
 }
}
