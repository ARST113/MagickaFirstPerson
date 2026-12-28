from stone_test import *
def verify():
 src=(here/'Open.cs').read_text(encoding="utf-8-sig")
 s=(here/'StoneTest.cs').read_text(encoding="utf-8-sig").split('class CastleDungeon{')[0]
 s=s.replace('using System.IO;','using System.IO;using System.Reflection;using System.Collections.Generic;using Microsoft.Xna.Framework;').replace("struct Matrix{public int tag;}","")
 s=s.replace('public int VertexStride=80;', 'public IndexBuffer IndexBuffer; public int VertexStride=80;')
 s+="""
enum DataChannel{None=-1,First=0,Second=1,Third=2}
enum IndexElementSize{SixteenBits,ThirtyTwoBits}
class IndexBuffer:VertexBuffer{
 public IndexElementSize IndexElementSize;
 public IndexBuffer(object d,int n,BufferUsage b,IndexElementSize e):base(d,n,b){IndexElementSize=e;}
}
class Effect{} class BoundingFrustum{} class VertexDeclaration{}
interface IRenderableObject{
 IndexBuffer Indices{get;} VertexBuffer Vertices{get;} VertexDeclaration VertexDeclaration{get;}
 int Effect{get;} int Technique{get;} int DepthTechnique{get;} int ShadowTechnique{get;}
 int VertexStride{get;} int VerticesHashCode{get;} bool Cull(BoundingFrustum view);
 void Draw(Effect effect,BoundingFrustum view);void DrawShadow(Effect effect,BoundingFrustum view);
}
class BiTreeModel{
 public static int color,depth;
 protected class RenderData:IRenderableObject {
  readonly BiTreeRootNode mTree;public RenderData(BiTreeRootNode node){mTree=node;}
  public IndexBuffer Indices{get{return mTree.IndexBuffer;}}public VertexBuffer Vertices{get{return mTree.VertexBuffer;}}
  public VertexDeclaration VertexDeclaration{get{return null;}}
  public int Technique{get{return 1;}}public int DepthTechnique{get{return 4;}} public int ShadowTechnique{get{return 5;}}
  public int Effect{get{return 42;}} public int VertexStride{get{return 80;}}public int VerticesHashCode{get{return 88;}}
  public bool Cull(BoundingFrustum view){return view==null;}
  public void Draw(Effect effect,BoundingFrustum view){color++;}
  public void DrawShadow(Effect effect,BoundingFrustum view){depth++;}
 }
 public static IRenderableObject Draw(BiTreeRootNode r){return new RenderData(r);}
}
class Scene{
 protected List<IRenderableObject>[] mRenderableObjects=new List<IRenderableObject>[3];
 public List<IRenderableObject> Slot(int i){return mRenderableObjects[i];}
 public Scene(){for(int i=0;i<3;i++)mRenderableObjects[i]=new List<IRenderableObject>();}
}
class RuntimeHooks{public static bool RenderActive;}
class LevelGeometryOverlay{
 internal static GameScene owner;
 internal static DataChannel selected;
 internal static bool HasRoom(GameScene level,DataChannel channel){return Object.ReferenceEquals(owner,level)&&selected==channel;}
}
class CastleDungeon{
 class Surface{public Surface(BiTreeRootNode c,int[] ranges,Matrix p,BoundingBox bb){} public void AlcoveMaterial(VertexBuffer v,RenderDeferredEffect e){}}
 private VertexBuffer alcoveVertices;
"""
 s+=between(src,'        private GameScene alcoveOwner;', '        private CastleDungeon(GameScene scene, string model)')
 s+=between(src,'        public void Dispose()', '        private sealed class Surface')
 s+="""
 static void Require(bool v){if(!v)throw new Exception("Test failed");}
 static void Main(){
  byte[] bytes=File.ReadAllBytes("index.bin");
  IndexBuffer ib=new IndexBuffer(null,bytes.Length,BufferUsage.None,IndexElementSize.SixteenBits);
  ib.SetData<byte>(bytes);
  ib.readOK=false;Require(AlcoveDraw.Open(ib)==null);ib.readOK=true;
  ib.BufferUsage=BufferUsage.Other;Require(AlcoveDraw.Open(ib)==null);ib.BufferUsage=BufferUsage.None;
  ib.IndexElementSize=IndexElementSize.ThirtyTwoBits;Require(AlcoveDraw.Open(ib)==null);ib.IndexElementSize=IndexElementSize.SixteenBits;
  GameScene scene=new GameScene();
  BiTreeRootNode cliff=new BiTreeRootNode();scene.Model.Trees[5]=cliff;
  cliff.VertexBuffer=new VertexBuffer(null,71600,BufferUsage.None);
  cliff.IndexBuffer=ib;
  BiTreeRootNode another=new BiTreeRootNode();another.VertexBuffer=cliff.VertexBuffer;
  another.IndexBuffer=new IndexBuffer(null,10,BufferUsage.None,IndexElementSize.SixteenBits);
  Require(AlcoveDraw.Open(another.IndexBuffer)==null);
  CastleDungeon room=new CastleDungeon();
  byte[] vertices=File.ReadAllBytes("tiled.bin");
  float[] data=new float[vertices.Length/4];
  Buffer.BlockCopy(vertices,0,data,0,vertices.Length);
  room.PrepareOpening(scene,cliff,data);
  File.WriteAllBytes("cut.bin",room.alcoveOpening.Raw);
  File.WriteAllBytes("ring.bin",room.alcoveRim.Raw);
  Scene draw=new Scene();
  IRenderableObject other=BiTreeModel.Draw(another);
  IRenderableObject[] original=new IRenderableObject[3];
  for(int n=0;n<3;n++){
   draw.Slot(n).Add(other);
   original[n]=BiTreeModel.Draw(cliff);
   draw.Slot(n).Add(original[n]);
  }
  AlcoveDraw.Attach(room,draw,DataChannel.None);
  for(int frame=0;frame<60;frame++){
   int n=frame%3;
   DataChannel c=(DataChannel)n;
   LevelGeometryOverlay.selected=c;
   LevelGeometryOverlay.owner=null;RuntimeHooks.RenderActive=false;
   draw.Slot(n)[1]=original[n];
   Require(AlcoveDraw.Attach(room,draw,c));
   IRenderableObject replacement=draw.Slot(n)[1];
   Require(replacement.Indices==ib);
   RuntimeHooks.RenderActive=true; Require(replacement.Indices==ib);
   LevelGeometryOverlay.owner=scene; Require(replacement.Indices==room.alcoveOpening);
   Require(replacement.Vertices==cliff.VertexBuffer&&replacement.Technique==1&&replacement.Effect==42);
   Require(replacement.ShadowTechnique==5&&replacement.DepthTechnique==4&&replacement.VertexStride==80);
   Require(replacement.Cull(null)&&!replacement.Cull(new BoundingFrustum()));
   for(int i=0;i<3;i++){
    Require(draw.Slot(i).Count==2&&draw.Slot(i)[0]==other&&original[i].Indices==ib);
    if(i!=n)Require(draw.Slot(i)[1].Indices==ib);
   }
   AlcoveDraw.Attach(room,draw,c);
   Require(draw.Slot(n)[1]==replacement);
   replacement.Draw(null,null);replacement.DrawShadow(null,null);
   RuntimeHooks.RenderActive=false; Require(replacement.Indices==ib);
  }
  Require(BiTreeModel.color==60&&BiTreeModel.depth==60);
  RuntimeHooks.RenderActive=true;room.Dispose();room.Dispose();
  for(int i=0;i<3;i++)Require(draw.Slot(i)[1].Indices==ib);
  for(int i=0;i<bytes.Length;i++)Require(ib.Raw[i]==bytes[i]);
  Require(VertexBuffer.active==3);
  Console.WriteLine("C# portal test: 60 swaps, three channels, inactive FPS, mismatched owner, depth and color delegation, missing readback and disposal passed.");
 }
}
"""
 (here/'OpenTest.cs').write_text(s,encoding="utf-8")
 compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v2.0.50727/csc.exe'
 xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
 subprocess.run([compiler,'/nologo','/platform:x86','/nowarn:0649','/reference:'+str(xna),'/out:OpenTest.exe','OpenTest.cs'],check=True,cwd=here)
 subprocess.run([here/'OpenTest.exe'],check=True,cwd=here)
if __name__=="__main__":verify()

