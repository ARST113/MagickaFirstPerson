from pathlib import Path
import subprocess,os
here=Path(__file__).parent.resolve()
def build(candidate=True):
 version='After' if candidate else 'Before'
 code=(here.parent/'r13_run/R15z-sources/CastleDungeon.cs').read_text('utf-8-sig')
 source=here/'src' if candidate else here.parent/'r13_run/R15z-sources'
 mat=(here.parent/'r14_gate/RenderDeferredMaterial.cs').read_text(encoding='utf-8-sig')
 fields=mat[mat.index('	public Matrix WorldTransform;'):mat.index('	public void FetchFromEffect')]
 fixture='''using System;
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
''' +fields.replace('Texture2D ','object ').replace('TextureCube ','object ') +'''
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
'''
 def between(start,stop):return code[code.index(start):code.index(stop,code.index(start))]
 fixture+=between('            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box)','            private readonly bool originalWinding;')
 fixture+=between('            internal Surface OpaqueLayer(', '            public int Effect')
 fixture+='''
   public Surface ArchLight(VertexBuffer copy,float scale){throw new Exception();} public void Dump(){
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
   Dump("ru_s1",RuinsPassage(scene));Dump("ru_s2",RuinsEntrance(scene));Dump("ru_s3",RuinsGallery(scene));
   Dump("ru_s3s",RuneVault(scene));Dump("ru_s4",MarchingHall(scene));Dump("ru_s4s",ForgeRoom(scene));Dump("ru_s6BF",TreasureRoom(scene));
  }
 }
}
'''
 (here/'Harness.cs').write_text(fixture,encoding="utf-8-sig")
 (here/'Band.cs').write_text((source/'CastleMarsh.cs').read_text('utf-8-sig').split('        private static Surface[] CryptRoom')[0]+'    } }')
 cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
 xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
 subprocess.run([cc,'/nologo','/platform:x86','/optimize','/nowarn:0649','/reference:'+str(xna),'/out:Harness.exe','Harness.cs',here/'Band.cs',source/'CastleRuins.cs'],check=True,cwd=here)
 (here/'Harness.exe.config').write_text('<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>',encoding='ascii')
 (here/(version+'.txt')).write_bytes(subprocess.check_output([here/'Harness.exe'],cwd=here))
if __name__=="__main__":
 build(False);build(True)

