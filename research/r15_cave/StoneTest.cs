using System;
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
            private VertexBuffer tiled;
            internal void AlcoveMaterial(VertexBuffer copy, RenderDeferredEffect path)
            {
                if (path != null && path.DiffuseTexture0 != null)
                {
                    Matrix world = material.WorldTransform;
                    material.FetchFromEffect(path);
                    material.WorldTransform = world;
                }
                tiled = copy;
                // With no tint the second texture wins. If a driver refuses
                // readback, keep the first diffuse map instead of solid moss.
                material.VertexColorEnabled = copy != null;
                if (copy == null) material.DiffuseTexture1 = null;
                material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0,.14f);
                material.EmissiveAmount1 = Math.Max(material.EmissiveAmount1,.10f);
            }
            public VertexBuffer Vertices { get { return tiled ?? root.VertexBuffer; } }
  }
        private VertexBuffer alcoveVertices;

        private static void TileAlcove(float[] vertices)
        {
            // mi_s1 tree 5: 80-byte stride, UV0 at 24, RGBA at 32, UV1 at 48.
            for (int i=0; i<vertices.Length; i+=20)
            {
                vertices[i+6] *= 22f;
                vertices[i+7] *= 22f;
                vertices[i+12] *= 15f;
                vertices[i+13] *= 15f;
                for (int j=8; j<=10; ++j)
                    vertices[i+j] = .72f + .28f * vertices[i+j];
                vertices[i+11] *= .26f;
            }
        }

        private void PrepareAlcove(GameScene scene)
        {
            BiTreeRootNode cliff = (BiTreeRootNode)scene.Model.Trees[5];
            VertexBuffer source = cliff.VertexBuffer;
            if (cliff.VertexStride == 80 && source.SizeInBytes == 895 * 80 &&
                source.BufferUsage == BufferUsage.None)
            {
                VertexBuffer copy = null;
                try
                {
                    float[] data = new float[source.SizeInBytes / 4];
                    source.GetData<float>(data);
                    TileAlcove(data);
                    copy = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                    copy.SetData<float>(data);
                    alcoveVertices = copy;
                    copy = null;
                }
                catch (InvalidOperationException) { }
                catch (NotSupportedException) { }
                finally { if (copy != null) copy.Dispose(); }
            }
            // Keep the rock arch and back wall. Continue the path material
            // under the book without switching the two wall surfaces to moss.
            RenderDeferredEffect path = ((BiTreeRootNode)scene.Model.Trees[1]).Effect as RenderDeferredEffect;
            for (int i=0; i<surfaces.Length; ++i)
                surfaces[i].AlcoveMaterial(alcoveVertices,i == 1 ? path : null);
        }

        public void Dispose()
        {
            if (alcoveVertices != null) { alcoveVertices.Dispose(); alcoveVertices = null; }
        }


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
