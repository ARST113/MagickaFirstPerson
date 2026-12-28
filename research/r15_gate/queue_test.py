from pathlib import Path
import subprocess,os
here=Path(__file__).parent.resolve()
def between(t,k,z):return t[t.index(k):t.index(z,t.index(k))]
def verify():
 src=(here/'Proposed.cs').read_text(encoding="utf-8-sig")
 s=(here.parent/'r15_cave/StoneTest.cs').read_text(encoding="utf-8-sig").split('class CastleDungeon{')[0]
 s=s.replace('using System.IO;','using System.IO;using System.Reflection;using System.Collections.Generic;using Microsoft.Xna.Framework;').replace("struct Matrix{public int tag;}","")
 s=s.replace('public bool readOK','public bool IsDisposed {get{return Raw==null;}} public bool readOK')
 s=s.replace('BiTreeRootNode[6]','BiTreeRootNode[96]')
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
  public int Effect{get{return 42;}} public int VertexStride{get{return mTree.VertexStride;}}public int VerticesHashCode{get{return 88;}}
  public bool Cull(BoundingFrustum view){return view==null;}
  public void Draw(Effect effect,BoundingFrustum view){color++;}
  public void DrawShadow(Effect effect,BoundingFrustum view){depth++;}
 }
 public static IRenderableObject Draw(BiTreeRootNode r){return new RenderData(r);}
}
class FakeCamera{ public Vector3 Position; }
class Scene{
 public FakeCamera Camera=new FakeCamera();
 public List<object> Lining=new List<object>();
 public void AddRenderableObject(DataChannel c,object o){Lining.Add(o);}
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
 private Surface[] surfaces=new Surface[0];
 class Surface{
  public class Mat{ public Vector3 DiffuseColor0=Vector3.One; }
  public Mat material=new Mat();
  public VertexBuffer tiled;
  public BiTreeRootNode node;
  public Matrix matrix;
  public bool opaque;
  public int[] spans;public BoundingBox bounds; public VertexBuffer vb;
  public Surface OpaqueLayer(bool second){Require(!second);opaque=true;return this;}
""" +between(src,'            internal Surface ArchLight(','            internal void AlcoveMaterial(')+"""
  public Surface(BiTreeRootNode c,int[] ranges,Matrix p,BoundingBox bb){spans=ranges;bounds=bb;matrix=p;node=c;}
  public Surface(BiTreeRootNode c,int[] ranges,Matrix p,BoundingBox bb,bool native):this(c,ranges,p,bb){}
  public void AlcoveMaterial(VertexBuffer v,RenderDeferredEffect e){}
  public void TunnelBuffer(VertexBuffer v,CastleDungeon room){vb=v;}
 }
 private VertexBuffer alcoveVertices;
"""
 s+=between(src,'        private GameScene alcoveOwner;', '        private CastleDungeon(GameScene scene, string model)')
 s+=between(src,'        internal void Queue(Scene scene, DataChannel channel)', '        private sealed class Surface')
 s+="""
 static void Require(bool v){if(!v)throw new Exception("Test failed");}
 void SelectArmy(GameScene scene){
 """ +between(src,'                // The old black floor','                return;')+"""
 }
 static void Army(){
  byte[] vertices=File.ReadAllBytes("../r15_late/maskVertices.bin"), indices=File.ReadAllBytes("../r15_late/maskIndex.bin");
  GameScene scene=new GameScene();
  BiTreeRootNode source=scene.Model.Trees[6]=new BiTreeRootNode();
  source.VertexStride=88;
  source.VertexBuffer=new VertexBuffer(null,vertices.Length,BufferUsage.None);
  source.VertexBuffer.SetData<byte>(vertices);
  IndexBuffer ib=source.IndexBuffer=new IndexBuffer(null,indices.Length,BufferUsage.None,IndexElementSize.SixteenBits);
  ib.SetData<byte>(indices);
  int alive=VertexBuffer.active;
  CastleDungeon test=new CastleDungeon();
  Scene queue=new Scene();
  queue.Slot(0).Add(BiTreeModel.Draw(source));
  ib.readOK=false;test.SelectArmy(scene);test.Queue(queue,DataChannel.First);
  Require(test.alcoveOpening==null&&queue.Slot(0)[0].Indices==ib&&VertexBuffer.active==alive);
  ib.readOK=true;test.Dispose();
  CastleDungeon room=new CastleDungeon();
  room.SelectArmy(scene);
  Require(room.alcoveOpening!=null&&VertexBuffer.active==alive+1);
  File.WriteAllBytes("replacement.bin",room.alcoveOpening.Raw);
  for(int i=0;i<60;i++){
    int n=i%3;
    DataChannel channel=(DataChannel)n;
    List<IRenderableObject> list=queue.Slot(n);
    list.Clear();
    IRenderableObject native=BiTreeModel.Draw(source);
    list.Add(native);
    room.Queue(queue,channel);
    IRenderableObject current=list[0];
    room.Queue(queue,channel);
    Require(list.Count==1&&current==list[0]&&current!=native&&queue.Lining.Count==0);
    RuntimeHooks.RenderActive=true;
    LevelGeometryOverlay.owner=scene;LevelGeometryOverlay.selected=channel;
    Require(current.Indices==room.alcoveOpening&&current.Vertices==source.VertexBuffer&&native.Indices==ib);
    Require(current.VertexStride==88&&current.VerticesHashCode==native.VerticesHashCode);
    RuntimeHooks.RenderActive=false;
    Require(current.Indices==ib);
    RuntimeHooks.RenderActive=true;
    LevelGeometryOverlay.selected=(DataChannel)((n+1)%3);Require(current.Indices==ib);
    LevelGeometryOverlay.selected=channel;LevelGeometryOverlay.owner=null;Require(current.Indices==ib);
  }
  room.Dispose();room.Dispose();Require(VertexBuffer.active==alive);
  for(int i=0;i<3;i++){
    LevelGeometryOverlay.owner=scene;LevelGeometryOverlay.selected=(DataChannel)i;
    Require(queue.Slot(i)[0].Indices==ib);
  }
  for(int i=0;i<indices.Length;i++)Require(ib.Raw[i]==indices[i]);
  for(int i=0;i<vertices.Length;i++)Require(source.VertexBuffer.Raw[i]==vertices[i]);
  ib.Dispose();source.VertexBuffer.Dispose();
  Console.WriteLine("March mask: 60 swaps, three channels and fallbacks including bad readback, inactive FPS, wrong owner, secondary channel and disposal passed.");
 }
 static void Gate(){
  GameScene scene=new GameScene();
  int[] ids={6,9,12};
  foreach(int i in ids){
   BiTreeRootNode node=scene.Model.Trees[i]=new BiTreeRootNode();
   byte[] ib=File.ReadAllBytes("index"+i+".bin");
   byte[] vb=File.ReadAllBytes("vertex"+i+".bin");
   node.VertexStride=80;
   node.IndexBuffer=new IndexBuffer(null,ib.Length,BufferUsage.None,IndexElementSize.SixteenBits);
   node.IndexBuffer.SetData<byte>(ib);
   node.VertexBuffer=new VertexBuffer(null,vb.Length,BufferUsage.None);
   node.VertexBuffer.SetData<byte>(vb);
  }
  int alive=VertexBuffer.active;
  BiTreeRootNode arch=scene.Model.Trees[6],wall=scene.Model.Trees[9];
  VertexBuffer[] failures={arch.VertexBuffer,wall.IndexBuffer};
  foreach(VertexBuffer bad in failures){
   bad.readOK=false;
   CastleDungeon missing=new CastleDungeon();
   Require(missing.MonasteryPassage(scene).Length==0&&missing.alcoveOpening==null&&missing.mineTint==null);
   missing.Dispose();Require(VertexBuffer.active==alive);
   bad.readOK=true;
  }
  CastleDungeon room=new CastleDungeon();
  room.surfaces=room.MonasteryPassage(scene);
  Require(room.surfaces.Length==4&&room.alcoveOpening!=null&&room.mineTint.Length==1&&VertexBuffer.active==alive+2);
  File.WriteAllBytes("wall.bin",room.alcoveOpening.Raw);
  File.WriteAllBytes("arch.bin",room.mineTint[0].Tint.Raw);
  using(StreamWriter w=new StreamWriter("gateMatrices.txt")){
   foreach(Surface tile in room.surfaces){
    Matrix a=tile.matrix;
    BoundingBox bounds=tile.bounds;
    int k=tile.node==arch?6:9;
    Require(k==6 ? tile.tiled==room.mineTint[0].Tint : tile.tiled==null&&tile.opaque);
    for(int i=0;i<tile.spans.Length;i+=2){
     w.Write("{0} {1} {2}",k,tile.spans[i],tile.spans[i+1]);
     foreach (float f in new float[] {a.M11,a.M12,a.M13,a.M21,a.M22,a.M23,a.M31,a.M32,a.M33,a.M41,a.M42,a.M43,bounds.Min.X,bounds.Min.Y,bounds.Min.Z,bounds.Max.X,bounds.Max.Y,bounds.Max.Z,tile.material.DiffuseColor0.X})
         w.Write(" {0:R}",f);
     w.WriteLine();
    }
   }
  }
  Scene draw=new Scene();
  for(int n=0;n<90;n++){
   DataChannel c=(DataChannel)(n%3);
   List<IRenderableObject> list=draw.Slot(n%3);
   list.Clear();draw.Lining.Clear();
   foreach(int i in ids)list.Add(BiTreeModel.Draw(scene.Model.Trees[i]));
   IRenderableObject fence=list[2];
   room.Queue(draw,c);
   Require(list.Count==3&&list[2]==fence&&draw.Lining.Count==4);
   LevelGeometryOverlay.owner=scene;LevelGeometryOverlay.selected=c;
   RuntimeHooks.RenderActive=true;
   Require(list[0].Vertices==room.mineTint[0].Tint&&list[0].Indices==arch.IndexBuffer);
   Require(list[1].Vertices==wall.VertexBuffer&&list[1].Indices==room.alcoveOpening);
   Require(list[2].Vertices==scene.Model.Trees[12].VertexBuffer&&list[2].Indices==scene.Model.Trees[12].IndexBuffer);
   RuntimeHooks.RenderActive=false;
   Require(list[0].Vertices==arch.VertexBuffer&&list[1].Indices==wall.IndexBuffer);
   RuntimeHooks.RenderActive=true;LevelGeometryOverlay.owner=null;
   Require(list[0].Vertices==arch.VertexBuffer&&list[1].Indices==wall.IndexBuffer);
   LevelGeometryOverlay.owner=scene;LevelGeometryOverlay.selected=(DataChannel)((n+1)%3);
   Require(list[0].Vertices==arch.VertexBuffer&&list[1].Indices==wall.IndexBuffer);
  }
  room.Dispose();room.Dispose();Require(VertexBuffer.active==alive);
  foreach(int i in ids){
   BiTreeRootNode node=scene.Model.Trees[i];
   byte[] ib=File.ReadAllBytes("index"+i+".bin");
   byte[] vb=File.ReadAllBytes("vertex"+i+".bin");
   for(int q=0;q<ib.Length;q++)Require(ib[q]==node.IndexBuffer.Raw[q]);
   for(int q=0;q<vb.Length;q++)Require(vb[q]==node.VertexBuffer.Raw[q]);
   node.IndexBuffer.Dispose();node.VertexBuffer.Dispose();
  }
  Console.WriteLine("Monastery: 90 swaps across 3 channels, fallback, inactive FPS, wrong owner, readback failure, release and untouched crypt passed.");
 }
 static void Main(){
  System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
  Gate();
  Army();
  byte[] bytes=File.ReadAllBytes("../r15_cave/index.bin");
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
  byte[] vertices=File.ReadAllBytes("../r15_cave/tiled.bin");
  float[] data=new float[vertices.Length/4];
  Buffer.BlockCopy(vertices,0,data,0,vertices.Length);
  byte[] raw=File.ReadAllBytes("../r15_cave/vertex.bin");
  float[] lip=new float[raw.Length/4];
  Buffer.BlockCopy(raw,0,lip,0,raw.Length);
  cliff.VertexBuffer.SetData<byte>(raw);
  room.PrepareOpening(scene,cliff,data,lip);
  File.WriteAllBytes("lip.bin",room.alcoveLip.Raw);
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
  AlcoveDraw.Attach(room,draw,DataChannel.None,null);
  for(int frame=0;frame<60;frame++){
   int n=frame%3;
   DataChannel c=(DataChannel)n;
   LevelGeometryOverlay.selected=c;
   LevelGeometryOverlay.owner=null;RuntimeHooks.RenderActive=false;
   draw.Slot(n)[1]=original[n];
   Require(AlcoveDraw.Attach(room,draw,c,null));
   IRenderableObject replacement=draw.Slot(n)[1];
   Require(replacement.Indices==ib);
   RuntimeHooks.RenderActive=true; Require(replacement.Indices==ib);
   LevelGeometryOverlay.owner=scene; Require(replacement.Indices==room.alcoveOpening);
   Require(replacement.Vertices==room.alcoveLip&&replacement.VerticesHashCode==room.alcoveLip.GetHashCode()&&replacement.Technique==1&&replacement.Effect==42);
   Require(replacement.ShadowTechnique==5&&replacement.DepthTechnique==4&&replacement.VertexStride==80);
   Require(replacement.Cull(null)&&!replacement.Cull(new BoundingFrustum()));
   for(int i=0;i<3;i++){
    Require(draw.Slot(i).Count==2&&draw.Slot(i)[0]==other&&original[i].Indices==ib);
    if(i!=n)Require(draw.Slot(i)[1].Indices==ib&&draw.Slot(i)[1].Vertices==cliff.VertexBuffer);
   }
   AlcoveDraw.Attach(room,draw,c,null);
   Require(draw.Slot(n)[1]==replacement);
   replacement.Draw(null,null);replacement.DrawShadow(null,null);
   RuntimeHooks.RenderActive=false; Require(replacement.Indices==ib&&replacement.Vertices==cliff.VertexBuffer&&replacement.VerticesHashCode==88);
  }
  Require(BiTreeModel.color==60&&BiTreeModel.depth==60);
  RuntimeHooks.RenderActive=true;room.Dispose();room.Dispose();
  for(int i=0;i<3;i++)Require(draw.Slot(i)[1].Indices==ib&&draw.Slot(i)[1].Vertices==cliff.VertexBuffer);\n  for(int q=0;q<raw.Length;q++)Require(raw[q]==cliff.VertexBuffer.Raw[q]);
  for(int i=0;i<bytes.Length;i++)Require(ib.Raw[i]==bytes[i]);
  Require(VertexBuffer.active==3);
  Console.WriteLine("Thunders Portal regression passed: 60 swaps, 3 channels, fallback and native bindings.");
  int[] roots={8,12,89};
  foreach(int i in roots){
   byte[] vb0=File.ReadAllBytes("../r15_tunnel/vertex"+i+".bin");
   byte[] ib0=File.ReadAllBytes("../r15_tunnel/index"+i+".bin");
   BiTreeRootNode root=new BiTreeRootNode();
   root.VertexStride=i==89?60:80;
   root.VertexBuffer=new VertexBuffer(null,vb0.Length,BufferUsage.None);
   root.VertexBuffer.SetData<byte>(vb0);
   root.IndexBuffer=new IndexBuffer(null,ib0.Length,BufferUsage.None,IndexElementSize.SixteenBits);
   root.IndexBuffer.SetData<byte>(ib0);
   scene.Model.Trees[i]=root;
  }
  int live=VertexBuffer.active;
  foreach(int i in roots){
   CastleDungeon missing=new CastleDungeon();
   scene.Model.Trees[i].VertexBuffer.readOK=false;
   missing.PrepareTunnel(scene);
   Require(missing.tunnel==null&&live==VertexBuffer.active);
   scene.Model.Trees[i].VertexBuffer.readOK=true;
   scene.Model.Trees[i].IndexBuffer.readOK=false;
   missing.PrepareTunnel(scene);
   Require(missing.tunnel==null&&live==VertexBuffer.active);
   scene.Model.Trees[i].IndexBuffer.readOK=true;
  }
  CastleDungeon test=new CastleDungeon();
  test.alcoveOwner=scene;
  test.PrepareTunnel(scene);
  Require(test.tunnel!=null&&VertexBuffer.active==live+6);
  for(int m=0;m<3;m++){
   TunnelPart p=test.tunnel[m];
   File.WriteAllBytes("extended"+roots[m]+".bin",p.Lining.vb.Raw);
   File.WriteAllBytes("masked"+roots[m]+".bin",p.Mask.Raw);
   File.WriteAllText("ranges"+roots[m]+".txt",String.Join(" ",Array.ConvertAll<int,string>(p.Lining.spans,delegate(int i){return i.ToString();})));
  }
  Scene draw2=new Scene();
  float[] px={51.97609f,49.0933f,45.61193f,50.390968f,50.390968f,52.12135f,52.0785f,51.5095f,53f,-22f};
  float[] pz={-237.09988f,-255.30084f,-258.7109f,-257.868f,-257.868f,-279.59558f,-281.3779f,-275.1161f,-278f,8.8286f};
  for(int cycle=0;cycle<30;cycle++){
   int c=cycle%3;
   DataChannel ch=(DataChannel)c;
   LevelGeometryOverlay.owner=scene;LevelGeometryOverlay.selected=ch;
   RuntimeHooks.RenderActive=true;
   for(int pos=0;pos<px.Length;pos++){
    List<IRenderableObject> slot=draw2.Slot(c);slot.Clear();draw2.Lining.Clear();
    draw2.Camera.Position=new Vector3(px[pos],1.8665f,pz[pos]);
    bool inside=(pos==5||pos==6||pos==8);
    bool interrupted=(cycle>=17&&cycle<20);
    slot.Add(other);
    for(int m=0;m<3;m++)slot.Add(interrupted&&m==cycle-17?other:BiTreeModel.Draw(scene.Model.Trees[roots[m]]));
    test.Queue(draw2,ch);
    bool shown=inside&&!interrupted;
    Require(test.tunnelVisible==shown&&draw2.Lining.Count==(shown?3:0));
    Require(slot.Count==4&&slot[0]==other);
    for(int m=0;m<3;m++){
     if(interrupted&&m==cycle-17)continue;
     Require(slot[m+1].Indices==(shown?test.tunnel[m].Mask:scene.Model.Trees[roots[m]].IndexBuffer));
     RuntimeHooks.RenderActive=false;
     Require(slot[m+1].Indices==scene.Model.Trees[roots[m]].IndexBuffer);
     RuntimeHooks.RenderActive=true;
    }
   }
  }
  test.Dispose();test.Dispose();Require(VertexBuffer.active==live);
  foreach(int i in roots){
   byte[] orig=File.ReadAllBytes("../r15_tunnel/vertex"+i+".bin");
   byte[] idx=File.ReadAllBytes("../r15_tunnel/index"+i+".bin");
   for(int z=0;z<orig.Length;z++)Require(orig[z]==scene.Model.Trees[i].VertexBuffer.Raw[z]);
   for(int z=0;z<idx.Length;z++)Require(idx[z]==scene.Model.Trees[i].IndexBuffer.Raw[z]);
  }
  Console.WriteLine("Tunnel channel test: 300 positions, omitted roots, 6 readback failures, non-FPS bindings, lifetime and original bytes passed.");
  foreach(bool drift in new bool[]{false,true}){
   int[] targets=drift?new int[]{18}:new int[]{1,4,72,2,5};
   foreach(int i in targets){
    BiTreeRootNode root=new BiTreeRootNode();
    root.VertexStride=60;
    byte[] orig=File.ReadAllBytes("../r15_west/vertex"+i+".bin");
    byte[] idx=File.ReadAllBytes("../r15_west/index"+i+".bin");
    root.VertexBuffer=new VertexBuffer(null,orig.Length,BufferUsage.None);
    root.VertexBuffer.SetData<byte>(orig);
    root.IndexBuffer=new IndexBuffer(null,idx.Length,BufferUsage.None,IndexElementSize.SixteenBits);
    root.IndexBuffer.SetData<byte>(idx);
    scene.Model.Trees[i]=root;
   }
   int count=VertexBuffer.active;
   foreach(int i in targets){
    BiTreeRootNode tree=scene.Model.Trees[i];
    CastleDungeon fail=new CastleDungeon();
    tree.VertexBuffer.readOK=false;fail.PrepareMineTint(scene,drift);
    Require(fail.mineTint==null&&VertexBuffer.active==count);tree.VertexBuffer.readOK=true;
    tree.VertexBuffer.BufferUsage=BufferUsage.Other;fail.PrepareMineTint(scene,drift);
    Require(fail.mineTint==null&&VertexBuffer.active==count);tree.VertexBuffer.BufferUsage=BufferUsage.None;
    tree.VertexStride=80;fail.PrepareMineTint(scene,drift);
    Require(fail.mineTint==null&&VertexBuffer.active==count);tree.VertexStride=60;
   }
   CastleDungeon chamber=new CastleDungeon();
   chamber.PrepareMineTint(scene,drift);
   Require(chamber.mineTint.Length==targets.Length&&VertexBuffer.active==count+targets.Length);
   Scene chunk=new Scene();
   foreach(TunnelPart item in chamber.mineTint)Require(item.Mask==null&&item.Lining==null&&item.Tint!=null);
   for(int frame=0;frame<60;frame++){
    int c=frame%3;
    List<IRenderableObject> slot=chunk.Slot(c);
    slot.Clear();slot.Add(other);
    foreach(int i in targets)slot.Add(BiTreeModel.Draw(scene.Model.Trees[i]));
    DataChannel channel=(DataChannel)c;
    chamber.Queue(chunk,channel);
    chamber.Queue(chunk,channel);
    Require(slot.Count==targets.Length+1&&chunk.Lining.Count==0&&slot[0]==other);
    for(int m=0;m<targets.Length;m++){
     int i=targets[m];
     IRenderableObject drawItem=slot[m+1];
     BiTreeRootNode tree=scene.Model.Trees[i];
     RuntimeHooks.RenderActive=true;LevelGeometryOverlay.owner=scene;LevelGeometryOverlay.selected=channel;
     Require(drawItem.Vertices==chamber.mineTint[m].Tint&&drawItem.VerticesHashCode==drawItem.Vertices.GetHashCode());
     Require(drawItem.Indices==tree.IndexBuffer&&drawItem.VertexStride==60&&drawItem.ShadowTechnique==5);
     if(frame==0)File.WriteAllBytes("west"+i+".bin",drawItem.Vertices.Raw);
     RuntimeHooks.RenderActive=false;
     Require(drawItem.Vertices==tree.VertexBuffer&&drawItem.VerticesHashCode==88);
     RuntimeHooks.RenderActive=true;LevelGeometryOverlay.selected=(DataChannel)((c+1)%3);
     Require(drawItem.Vertices==tree.VertexBuffer&&drawItem.VerticesHashCode==88);
     LevelGeometryOverlay.owner=null;LevelGeometryOverlay.selected=channel;
     Require(drawItem.Vertices==tree.VertexBuffer&&drawItem.VerticesHashCode==88);
    }
   }
   chamber.Dispose();chamber.Dispose();Require(VertexBuffer.active==count);
   LevelGeometryOverlay.owner=scene;
   for(int c=0;c<3;c++){
    LevelGeometryOverlay.selected=(DataChannel)c;
    for(int j=0;j<targets.Length;j++){
     int i=targets[j];
     IRenderableObject item=chunk.Slot(c)[j+1];
     BiTreeRootNode root=scene.Model.Trees[i];
     Require(item.Vertices==root.VertexBuffer&&item.VerticesHashCode==88&&item.Indices==root.IndexBuffer);
     byte[] orig=File.ReadAllBytes("../r15_west/vertex"+i+".bin");
     byte[] idx=File.ReadAllBytes("../r15_west/index"+i+".bin");
     for(int q=0;q<orig.Length;q++)Require(orig[q]==root.VertexBuffer.Raw[q]);
     for(int q=0;q<idx.Length;q++)Require(idx[q]==root.IndexBuffer.Raw[q]);
    }
   }
   Console.WriteLine("RGB adaptation passed "+(drift?"mi_s2":"mi_s3")+": 60 frames over 3 channels, fallback, lifetime, unchanged native buffers and indices.");
  }
 }
}
"""
 (here/'GateTest.cs').write_text(s,encoding="utf-8")
 compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v2.0.50727/csc.exe'
 xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
 subprocess.run([compiler,'/nologo','/platform:x86','/nowarn:0649','/reference:'+str(xna),'/out:GateTest.exe','GateTest.cs'],check=True,cwd=here)
 subprocess.run([here/'GateTest.exe'],check=True,cwd=here)
if __name__=="__main__":verify()
