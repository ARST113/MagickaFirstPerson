from pathlib import Path
import os,subprocess
here=Path(__file__).parent.resolve()
def between(t,k,z):return t[t.index(k):t.index(z,t.index(k))]
def compileMock():
 source=(here/'Stone.cs').read_text(encoding="utf-8-sig")
 fixture="""using System;
using System.IO;
enum BufferUsage { None,Other }
class VertexBuffer {
 public object GraphicsDevice=null;
 public static int active;
 public byte[] Raw;
 public int SizeInBytes {get{return Raw.Length;}}
 public BufferUsage BufferUsage;
 public bool readOK=true;
 public void GetData<T>(T[] data){if(!readOK)throw new NotSupportedException(); Buffer.BlockCopy(Raw,0,data,0,Raw.Length);}
 public void SetData<T>(T[] data){Buffer.BlockCopy(data,0,Raw,0,Raw.Length);}
 public VertexBuffer(object device,int size,BufferUsage usage){Raw=new byte[size]; BufferUsage=usage;active++;}
 public void Dispose(){if(Raw!=null)active--;Raw=null;}
}
class RenderDeferredEffect {
 public string DiffuseTexture0;
 public RenderDeferredEffect(string n){DiffuseTexture0=n;}
}
struct Matrix{public int tag;}
class DeferredMaterial {
 public bool VertexColorEnabled;
 public string DiffuseTexture0="cliff",DiffuseTexture1="moss";
 public Matrix WorldTransform;
 public float EmissiveAmount0,EmissiveAmount1;
 public void FetchFromEffect(RenderDeferredEffect e){WorldTransform=new Matrix();DiffuseTexture0=e.DiffuseTexture0;}
}
class BiTreeRootNode{
 public int VertexStride=80;
 public VertexBuffer VertexBuffer;
 public RenderDeferredEffect Effect;
}
class GameScene{
 public class Native{public BiTreeRootNode[] Trees=new BiTreeRootNode[6];}
 public Native Model=new Native();
}
class CastleDungeon{
 Surface[] surfaces=new Surface[3];
 private class Surface{
 public BiTreeRootNode root;
 public DeferredMaterial material=new DeferredMaterial();
"""
 fixture+=between(source,'            private VertexBuffer tiled;', '            public IndexBuffer Indices')
 fixture+='  }\n'
 fixture+=between(source,'        private VertexBuffer alcoveVertices;', '        private CastleDungeon(GameScene scene, string model)')
 fixture+=between(source,'        public void Dispose()', '        private sealed class Surface')
 fixture+="""
 static void Require(bool v){if(!v)throw new Exception("Test failed");}
 static void Main(){
  byte[] bytes=File.ReadAllBytes("vertex.bin");
  GameScene scene=new GameScene();
  BiTreeRootNode cliff=new BiTreeRootNode();scene.Model.Trees[5]=cliff;
  BiTreeRootNode path=new BiTreeRootNode();scene.Model.Trees[1]=path;
  path.Effect=new RenderDeferredEffect("sand");
  VertexBuffer vb=new VertexBuffer(null,bytes.Length,BufferUsage.None);
  vb.SetData<byte>(bytes); cliff.VertexBuffer=vb;
  for(int mode=0;mode<4;mode++){
   CastleDungeon room=new CastleDungeon();
   vb.readOK=mode!=1;
   vb.BufferUsage=mode==2?BufferUsage.Other:BufferUsage.None;
   cliff.VertexStride=mode==3?60:80;
   for(int i=0;i<3;i++){
    room.surfaces[i]=new Surface();
    room.surfaces[i].root=cliff;
    room.surfaces[i].material.WorldTransform.tag=i+5;
   }
   room.PrepareAlcove(scene);
   for(int i=0;i<3;i++){
    Surface item=room.surfaces[i];
    Require((item.Vertices==vb)==(mode!=0));
    Require(item.material.WorldTransform.tag==i+5);
    Require(item.material.DiffuseTexture0==(i==1?"sand":"cliff"));
    Require((item.material.DiffuseTexture1=="moss")== (mode==0));
    Require(item.material.VertexColorEnabled==(mode==0));
   }
   if(mode==0)File.WriteAllBytes("tiled.bin",room.alcoveVertices.Raw);
   room.Dispose();room.Dispose();
   Require(VertexBuffer.active==1);
   for(int i=0;i<bytes.Length;i++)Require(vb.Raw[i]==bytes[i]);
  }
  Console.WriteLine("C# alcove copy and 3 fallback paths passed. Preserved transforms, original bytes and buffer lifetime.");
 }
}
"""
 (here/'StoneTest.cs').write_text(fixture)
 compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v2.0.50727/csc.exe'
 subprocess.run([compiler,'/nologo','/platform:x86','/out:StoneTest.exe','StoneTest.cs'],check=True,cwd=here)
 subprocess.run([here/'StoneTest.exe'],check=True,cwd=here)
if __name__=="__main__":compileMock()

