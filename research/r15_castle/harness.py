from pathlib import Path
import subprocess,os
here=Path(__file__).parent.resolve()
def take(v,start,end):return v[v.index(start):v.index(end,v.index(start))]
def verify():
    core=(here/'Proposed.cs').read_text(encoding="utf-8-sig")
    marsh=(here/'Marsh.cs').read_text(encoding="utf-8-sig")
    source=(here.parent/'r15_gate/GateTest.cs').read_text()
    s=source[:source.index('        private GameScene alcoveOwner;')]
    s=s.replace('BiTreeRootNode[96]','BiTreeRootNode[115]')
    s=s.replace('Require(!second);opaque=true;', 'opaque=true;layer=second?1:0;')
    s=s.replace('public bool opaque;', 'public bool opaque;public int layer=-1; public Surface WithoutVertexTint(){return this;}')
    s+=take(core,'        private GameScene alcoveOwner;','        private CastleDungeon(GameScene scene, string model)')
    s+=take(core,'        internal void Queue(Scene scene, DataChannel channel)','        private sealed class Surface')
    s+=take(marsh,'        private enum MarshPaint','        private static Surface[] CryptRoom(')
    s+=take(marsh,'        private Surface[] CastlePassage(', '        private static Surface[] CastleStairs(')
    s+="""
 static void Require(bool v){if(!v)throw new Exception("Test failed");}
 static void Main(){
  System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
  GameScene scene=new GameScene();
  foreach(int i in new int[]{42,71,79,114})scene.Model.Trees[i]=new BiTreeRootNode();
  BiTreeRootNode tree=scene.Model.Trees[114];
  tree.VertexStride=60;
  byte[] vertices=File.ReadAllBytes("vertex114.bin"),index=File.ReadAllBytes("index114.bin");
  tree.VertexBuffer=new VertexBuffer(null,vertices.Length,BufferUsage.None);
  tree.VertexBuffer.SetData<byte>(vertices);
  tree.IndexBuffer=new IndexBuffer(null,index.Length,BufferUsage.None,IndexElementSize.SixteenBits);
  tree.IndexBuffer.SetData<byte>(index);
  int count=VertexBuffer.active;
  CastleDungeon fail=new CastleDungeon();
  tree.VertexBuffer.readOK=false;
  Require(fail.CastlePassage(scene).Length==14&&fail.mineTint==null&&VertexBuffer.active==count);
  tree.VertexBuffer.readOK=true; tree.VertexBuffer.BufferUsage=BufferUsage.Other;
  Require(fail.CastlePassage(scene).Length==14&&fail.mineTint==null&&VertexBuffer.active==count);
  tree.VertexBuffer.BufferUsage=BufferUsage.None;tree.VertexStride=80;
  Require(fail.CastlePassage(scene).Length==14&&fail.mineTint==null&&VertexBuffer.active==count);
  tree.VertexStride=60;
  CastleDungeon hall=new CastleDungeon();
  hall.surfaces=hall.CastlePassage(scene);
  Require(hall.surfaces.Length==14&&hall.mineTint.Length==1&&hall.mineTint[0].Tint!=null&&VertexBuffer.active==count+1);
  using(StreamWriter w = new StreamWriter("matrices.txt")){
   foreach(Surface part in hall.surfaces){
    Matrix m=part.matrix;
    BoundingBox b=part.bounds;
    int root=Array.IndexOf(scene.Model.Trees,part.node);
    Require(part.opaque&&root>0);
    for(int j=0;j<part.spans.Length;j+=2){
     foreach(float f in new float[]{root,part.spans[j],part.spans[j+1],m.M11,m.M12,m.M13,m.M21,m.M22,m.M23,m.M31,m.M32,m.M33,m.M41,m.M42,m.M43,b.Min.X,b.Min.Y,b.Min.Z,b.Max.X,b.Max.Y,b.Max.Z,part.layer,part.material.DiffuseColor0.X})w.Write(f.ToString("R")+" ");
     w.WriteLine();
    }
   }
  }
  Scene chunk=new Scene();
  IRenderableObject other=BiTreeModel.Draw(scene.Model.Trees[42]);
  for(int frame=0;frame<60;frame++){
   int c=frame%3;
   DataChannel channel=(DataChannel)c;
   List<IRenderableObject> slot=chunk.Slot(c);
   slot.Clear();slot.Add(other);slot.Add(BiTreeModel.Draw(tree));
   chunk.Lining.Clear();
   hall.Queue(chunk,channel);
   Require(slot.Count==2&&chunk.Lining.Count==14&&slot[0]==other);
   IRenderableObject draw=slot[1];
   RuntimeHooks.RenderActive=true;LevelGeometryOverlay.owner=scene;LevelGeometryOverlay.selected=channel;
   Require(draw.Vertices==hall.mineTint[0].Tint&&draw.VerticesHashCode==draw.Vertices.GetHashCode());
   Require(draw.Indices==tree.IndexBuffer&&draw.VertexStride==60&&draw.ShadowTechnique==5);
   if(frame==0)File.WriteAllBytes("floor114.bin",draw.Vertices.Raw);
   RuntimeHooks.RenderActive=false;
   Require(draw.Vertices==tree.VertexBuffer&&draw.VerticesHashCode==88);
   RuntimeHooks.RenderActive=true;LevelGeometryOverlay.selected=(DataChannel)((c+1)%3);
   Require(draw.Vertices==tree.VertexBuffer&&draw.VerticesHashCode==88);
   LevelGeometryOverlay.owner=null;LevelGeometryOverlay.selected=channel;
   Require(draw.Vertices==tree.VertexBuffer&&draw.VerticesHashCode==88);
  }
  hall.Dispose();hall.Dispose();Require(VertexBuffer.active==count);
  LevelGeometryOverlay.owner=scene;
  for(int c=0;c<3;c++){
   LevelGeometryOverlay.selected=(DataChannel)c;
   IRenderableObject draw=chunk.Slot(c)[1];
   Require(draw.Vertices==tree.VertexBuffer&&draw.Indices==tree.IndexBuffer);
  }
  for(int q=0;q<vertices.Length;q++)Require(vertices[q]==tree.VertexBuffer.Raw[q]);
  for(int q=0;q<index.Length;q++)Require(index[q]==tree.IndexBuffer.Raw[q]);
  Console.WriteLine("PASS 14 sections, 60 frames over 3 channels, fallback, lifetime, unchanged native buffers and indices.");
 }
}
"""
    (here/'HallTest.cs').write_text(s,encoding="utf-8")
    compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v2.0.50727/csc.exe'
    xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
    subprocess.run([compiler,'/nologo','/platform:x86','/nowarn:0649','/reference:'+str(xna),'/out:HallTest.exe','HallTest.cs'],check=True,cwd=here)
    subprocess.run([here/'HallTest.exe'],check=True,cwd=here)
if __name__=="__main__":verify()
