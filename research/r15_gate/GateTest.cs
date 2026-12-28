using System;
using System.IO;using System.Reflection;using System.Collections.Generic;using Microsoft.Xna.Framework;
enum BufferUsage { None,Other }
class VertexBuffer {
 public object GraphicsDevice=null;
 public static int active;
 public byte[] Raw;
 public int SizeInBytes {get{return Raw.Length;}}
 public BufferUsage BufferUsage;
 public bool IsDisposed {get{return Raw==null;}} public bool readOK=true;
 public void GetData<T>(T[] data){if(!readOK)throw new NotSupportedException(); Buffer.BlockCopy(Raw,0,data,0,Raw.Length);}
 public void SetData<T>(T[] data){Buffer.BlockCopy(data,0,Raw,0,Raw.Length);}
 public VertexBuffer(object device,int size,BufferUsage usage){Raw=new byte[size]; BufferUsage=usage;active++;}
 public void Dispose(){if(Raw!=null)active--;Raw=null;}
}
class RenderDeferredEffect {
 public string DiffuseTexture0;
 public RenderDeferredEffect(string n){DiffuseTexture0=n;}
}

class DeferredMaterial {
 public bool VertexColorEnabled;
 public string DiffuseTexture0="cliff",DiffuseTexture1="moss";
 public Matrix WorldTransform;
 public float EmissiveAmount0,EmissiveAmount1;
 public void FetchFromEffect(RenderDeferredEffect e){WorldTransform=new Matrix();DiffuseTexture0=e.DiffuseTexture0;}
}
class BiTreeRootNode{
 public IndexBuffer IndexBuffer; public int VertexStride=80;
 public VertexBuffer VertexBuffer;
 public RenderDeferredEffect Effect;
}
class GameScene{
 public class Native{public BiTreeRootNode[] Trees=new BiTreeRootNode[96];}
 public Native Model=new Native();
}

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
            internal Surface ArchLight(VertexBuffer copy, float scale)
            {
                tiled = copy;
                material.DiffuseColor0 *= scale;
                return this;
            }


  public Surface(BiTreeRootNode c,int[] ranges,Matrix p,BoundingBox bb){spans=ranges;bounds=bb;matrix=p;node=c;}
  public Surface(BiTreeRootNode c,int[] ranges,Matrix p,BoundingBox bb,bool native):this(c,ranges,p,bb){}
  public void AlcoveMaterial(VertexBuffer v,RenderDeferredEffect e){}
  public void TunnelBuffer(VertexBuffer v,CastleDungeon room){vb=v;}
 }
 private VertexBuffer alcoveVertices;
        private GameScene alcoveOwner;
        private BiTreeRootNode openingRoot;
        private IndexBuffer alcoveOpening;
        private AlcoveDraw[] alcoveDraws;
        private VertexBuffer alcoveRim, alcoveLip;
        private Surface alcoveCollar, alcovePine;

        private void PrepareOpening(GameScene scene, BiTreeRootNode cliff, float[] data, float[] lip)
        {
            IndexBuffer opening = AlcoveDraw.Open(cliff.IndexBuffer);
            if (opening == null) return;
            VertexBuffer lining = null, mouth = null;
            try
            {
                // Refit the same 42 mouth triangles between their original
                // inner edge and the enlarged chamber. Keep both seams exact.
                Matrix axis = Matrix.CreateRotationY(-.57595865f);
                Matrix into = Matrix.CreateTranslation(22,0,-9) * axis;
                Matrix back = Matrix.Transpose(axis) * Matrix.CreateTranslation(-22,0,9);
                for (int i=0; i<data.Length; i+=20)
                {
                    Vector3 p = Vector3.Transform(new Vector3(data[i],data[i+1],data[i+2]),into);
                    // The original mouth fades to zero against the removed cap.
                    // Keep the outside ring intact. Fade warm soil into stone
                    // and moss along the two inside rings of the same mesh.
                    if (p.X> -1.22f && p.X<2.1f && p.Y> -.8f && p.Y<1.9f && p.Z>0 && p.Z<1.4f)
                    {
                        float light = .69f + .055f*p.Z;
                        float soil = MathHelper.Clamp((-p.Y-.25f)*3,0,1) *
                            MathHelper.Clamp((1.85f-p.Z)*.77f,0,1);
                        lip[i+8] = light + .16f*soil;
                        lip[i+9] = light - .085f*soil;
                        lip[i+10] = light - .30f*soil;
                        lip[i+11] *= .40f + .27f*p.Z;
                        // The collar folds down by the book. Tint that strip
                        // as well, or the raw cliff forms a grey line here.
                        data[i+9] *= 1-.27f*soil;
                        data[i+10] *= 1-.51f*soil;
                    }
                    if (p.Z < .7f) continue;
                    Vector3 q = new Vector3(p.X*3.35f-1.3f,p.Y*2.46f+.14f,p.Z*4.61f-8.97f);
                    if (p.Z <= 1.7f)
                    {
                        q = Vector3.Lerp(p,q,.5f);
                        q.Z = .34f + .5f*(p.Z-1);
                    }
                    q = Vector3.Transform(q,back);
                    data[i] = q.X; data[i+1] = q.Y; data[i+2] = q.Z;
                }
                mouth = new VertexBuffer(cliff.VertexBuffer.GraphicsDevice,lip.Length*4,BufferUsage.None);
                mouth.SetData<float>(lip);
                lining = new VertexBuffer(cliff.VertexBuffer.GraphicsDevice,data.Length*4,BufferUsage.None);
                lining.SetData<float>(data);
                alcoveCollar = new Surface(cliff,new int[]{966,42},Matrix.Identity,
                    new BoundingBox(new Vector3(-26.1f,-1.8f,6.3f),new Vector3(-16.5f,5,11.8f)));
                alcoveCollar.AlcoveMaterial(lining,null);
                alcoveOwner = scene;
                alcoveDraws = new AlcoveDraw[3];
                alcoveLip = mouth;
                mouth = null;
                alcoveRim = lining;
                openingRoot = cliff;
                alcoveOpening = opening;
                lining = null;
                opening = null;
            }
            finally
            {
                if (mouth != null) mouth.Dispose();
                if (lining != null) lining.Dispose();
                if (opening != null) opening.Dispose();
            }
        }

        // The script walks the party through the rear wall for one second
        // during the transition to mi_s2. Keep the entrance untouched and
        // continue its own three strips to the end of the collision tunnel.
        private TunnelPart[] mineTint;
        private TunnelPart[] tunnel;
        private bool tunnelVisible;
        private sealed class TunnelPart
        {
            private static readonly Vector3 Door = new Vector3(51.5095f,0,-275.1161f);
            private static readonly Matrix Axis = Matrix.CreateRotationY(MathHelper.ToRadians(8.36f));
            internal readonly AlcoveDraw[] Draws = new AlcoveDraw[3];
            internal BiTreeRootNode Root;
            internal Surface Lining;
            internal IndexBuffer Mask;
            private VertexBuffer vertices;

            // The overhead view fades the mine entrances to pure black
            // inside walkable areas. Lift only their baked RGB, leaving each
            // native light, UV, texture blend, index and shadow caster intact.
            internal VertexBuffer Tint { get { return Mask == null ? vertices : null; } }

            // The twenty arch faces have private vertices. Keep the fully lit
            // door edge and the layer weights. Only lift the far rim from zero.
            internal bool PrepareArch(GameScene scene)
            {
                Root = (BiTreeRootNode)scene.Model.Trees[6];
                VertexBuffer source = Root.VertexBuffer;
                if (Root.VertexStride != 80 || source.SizeInBytes != 2002*80 ||
                    source.BufferUsage != BufferUsage.None) return false;
                float[] data = new float[2002*20];
                source.GetData<float>(data);
                for (int i=666; i<=1758; ++i)
                {
                    if (i>693 && i<1745) continue;
                    int c = i*20+8;
                    if (data[c]==0) data[c] = data[c+1] = data[c+2] = ArchFade;
                }
                vertices = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                vertices.SetData<float>(data);
                return true;
            }

            internal bool PrepareTint(GameScene scene, int tree, int count)
            {
                Root = (BiTreeRootNode)scene.Model.Trees[tree];
                VertexBuffer source = Root.VertexBuffer;
                if (Root.VertexStride != 60 || source.SizeInBytes != count*60 ||
                    source.BufferUsage != BufferUsage.None) return false;
                float[] data = new float[count*15];
                source.GetData<float>(data);
                for (int i=0; i<data.Length; i+=15)
                {
                    float x=data[i], y=data[i+1], z=data[i+2];
                    float floor;
                    if (tree == 18)
                    {
                        // mi_s2, behind the timber gate. Keep a deep gradient.
                        if (x<46 || x>64 || y<.7f || y>12 || z> -141 || z< -168) continue;
                        floor = .64f + .014f*(z+141);
                    }
                    else if (tree == 2 || tree == 5)
                    {
                        // mi_s3: the west cliff and secret ledge beyond the
                        // falling scaffold fade to zero in the overhead view.
                        // Keep the recessed niche and the drop much darker.
                        if (y< -11) continue;
                        float recess = MathHelper.Clamp((-x-75)*.011f,0,.22f);
                        floor = .565f - recess - .012f*Math.Max(0,y-8);
                        if (x< -75 && z> -6 && z<0 && y<4) floor *= .58f;
                        floor *= MathHelper.Clamp((y+11)/8,0,1);
                    }
                    else if (tree == 4 && x< -92 && z> -69 && z< -65 && y>18)
                    {
                        // High corner of the adjacent wall. Keep its foot black.
                        floor = .58f;
                    }
                    else if (tree == 4 && x> -11 && x<10 && z< -91 && y> -4)
                    {
                        // Recess behind the upper path, before the final bend.
                        floor = .49f;
                    }
                    else if (x>9 && x<20 && y> -2 && y<18 && z>1.8f && z<19)
                    {
                        // mi_s3, the rails and the lip above the open shaft.
                        floor = .78f - .021f*(z-3) + .13f*Math.Min(0,y);
                    }
                    else if (x>12 && x<23.5f && y>3.8f && y<15 && z< -80 && z> -91)
                    {
                        // The opposite passage is visible beneath the lamp.
                        floor = .58f + .027f*(z+80);
                    }
                    else continue;
                    for (int j=i+8; j<=i+10; ++j) data[j] = Math.Max(data[j],floor);
                }
                vertices = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                vertices.SetData<float>(data);
                return true;
            }

            internal static bool Inside(Vector3 eye)
            {
                Vector3 p = Vector3.Transform(eye-Door,Axis);
                return p.Z < -.55f && p.Z > -9 && Math.Abs(p.X)<4.5f && p.Y>-.4f && p.Y<10;
            }

            internal bool Prepare(CastleDungeon owner, GameScene scene, int tree,
                int vertexCount, int faceCount, int[] spans)
            {
                Root = (BiTreeRootNode)scene.Model.Trees[tree];
                VertexBuffer source = Root.VertexBuffer;
                int stride = Root.VertexStride;
                if (stride != (tree==89 ? 60 : 80) || source.BufferUsage != BufferUsage.None ||
                    source.SizeInBytes != vertexCount*stride) return false;
                Mask = AlcoveDraw.Open(Root.IndexBuffer,faceCount,spans);
                if (Mask == null) return false;
                float[] data = new float[source.SizeInBytes/4];
                source.GetData<float>(data);
                Matrix back = Matrix.Transpose(Axis);
                for (int i=0; i<data.Length; i+=stride/4)
                {
                    Vector3 p = Vector3.Transform(new Vector3(data[i],data[i+1],data[i+2])-Door,Axis);
                    if (p.Z >= -.48f || p.Z <= -6 || Math.Abs(p.X)>4.5f || p.Y>=10) continue;
                    // Stretch only the last bay. Move the rail joints and the
                    // sleeper as units. The front seam, UVs and tint stay put.
                    float f = p.Z < -3 ? 1 : p.Z < -1.5f ? .51f : .175f;
                    Vector3 d = Vector3.TransformNormal(new Vector3(tree==89 ? -.08f : .19f*p.X-.14f,-.215f,-4.14f)*f,back);
                    data[i] += d.X; data[i+1] += d.Y; data[i+2] += d.Z;
                }
                vertices = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                vertices.SetData<float>(data);
                // A separate draw has the extended frustum bounds. The native
                // tree would cull this bay once the camera passes the old wall.
                Lining = new Surface(Root,spans,Matrix.Identity,
                    new BoundingBox(new Vector3(47,-1,-284),new Vector3(57.2f,10,-273)),true);
                Lining.TunnelBuffer(vertices,owner);
                return true;
            }

            internal void Release()
            {
                if (vertices != null) { vertices.Dispose(); vertices = null; }
                if (Mask != null) { Mask.Dispose(); Mask = null; }
            }
        }

        private void PrepareTunnel(GameScene scene)
        {
            TunnelPart[] parts = { new TunnelPart(),new TunnelPart(),new TunnelPart() };
            try
            {
                if (parts[0].Prepare(this,scene,8,3145,3929,
                        new int[]{3180,2,3190,2,3200,2,3204,1,3213,2,3227,2,3245,31}) &&
                    parts[1].Prepare(this,scene,12,1752,2106,
                        new int[]{129,11,141,2,146,3,675,4}) &&
                    parts[2].Prepare(this,scene,89,1938,850,
                        new int[]{0,26,32,2,46,4,56,2,70,2,220,62,778,8}))
                    tunnel = parts;
            }
            catch (InvalidOperationException) { }
            catch (NotSupportedException) { }
            finally
            {
                if (tunnel == null) foreach (TunnelPart part in parts) part.Release();
            }
        }

        private const float ArchFade = .68f;

        // sw_s2. The camera crosses the old black wall before the script
        // reaches monastery. Extend the arch to the far collision stop.
        private Surface[] MonasteryPassage(GameScene scene)
        {
            TunnelPart arch = new TunnelPart();
            IndexBuffer mask = null;
            try
            {
                openingRoot = (BiTreeRootNode)scene.Model.Trees[9];
                mask = AlcoveDraw.Open(openingRoot.IndexBuffer,321,
                    new int[]{0,4,34,2,62,2,67,2,195,2,292,20,317,2});
                if (mask == null || !arch.PrepareArch(scene)) return new Surface[0];
                Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(15));
                Matrix world = Matrix.Transpose(axis);
                BoundingBox bounds = new BoundingBox(new Vector3(-17,0,-84),new Vector3(-9,6,-74));
                Surface[] parts = new Surface[4];
                // Native bay runs from -66.739 to -68.982. Continue its
                // exact profile, correcting the 12 cm lateral drift per repeat.
                const float length = 2.413f;
                float light = ArchFade;
                for (int i=0; i<3; ++i)
                {
                    Matrix fit = Matrix.Identity;
                    fit.M31 = (.12107f+.05f)/2.24306f;
                    fit.M33 = length/2.24306f;
                    fit.M41 = .12107f+fit.M31*66.73886f-.05f*i;
                    fit.M43 = -68.98192f+fit.M33*66.73886f-length*i;
                    parts[i] = new Surface(arch.Root,new int[]{403,20},axis*fit*world,bounds)
                        .ArchLight(arch.Tint,light);
                    light *= ArchFade;
                }
                // Place the original masonry 2.35 m behind the script marker,
                // beyond the physical back wall. Retain the brick UVs.
                parts[3] = new Surface(openingRoot,new int[]{0,2,34,2,62,2,67,2},
                    axis * Matrix.CreateTranslation(-.15f,0,-5.66f) * world,bounds)
                    .OpaqueLayer(false).ArchLight(null,light);
                alcoveOwner = scene;
                alcoveDraws = new AlcoveDraw[3];
                mineTint = new TunnelPart[]{arch};
                alcoveOpening = mask;
                mask = null;
                return parts;
            }
            catch (InvalidOperationException) { return new Surface[0]; }
            catch (NotSupportedException) { return new Surface[0]; }
            finally
            {
                if (mask != null) mask.Dispose();
                if (mineTint == null) arch.Release();
            }
        }

        private void PrepareMineTint(GameScene scene, bool drift)
        {
            TunnelPart[] parts = new TunnelPart[drift ? 1 : 5];
            for (int i=0; i<parts.Length; ++i) parts[i] = new TunnelPart();
            try
            {
                if (drift ? parts[0].PrepareTint(scene,18,2307) :
                    parts[0].PrepareTint(scene,1,923) && parts[1].PrepareTint(scene,4,4958) &&
                    parts[2].PrepareTint(scene,72,3718) && parts[3].PrepareTint(scene,2,109) &&
                    parts[4].PrepareTint(scene,5,476))
                {
                    alcoveOwner = scene;
                    mineTint = parts;
                }
            }
            catch (InvalidOperationException) { }
            catch (NotSupportedException) { }
            finally
            {
                if (mineTint == null) foreach (TunnelPart part in parts) part.Release();
            }
        }

        private sealed class AlcoveDraw : IRenderableObject
        {
            private static readonly FieldInfo QueueField = typeof(Scene).GetField(
                "mRenderableObjects",BindingFlags.Instance | BindingFlags.NonPublic);
            private static readonly Type NativeDraw = typeof(BiTreeModel).GetNestedType(
                "RenderData",BindingFlags.NonPublic);
            private readonly CastleDungeon room;
            private readonly DataChannel channel;
            private readonly IRenderableObject native;
            private readonly TunnelPart part;

            private AlcoveDraw(CastleDungeon owner, DataChannel selected, IRenderableObject original, TunnelPart bay)
            {
                room = owner;
                channel = selected;
                native = original;
                part = bay;
            }

            internal static IndexBuffer Open(IndexBuffer source)
            {
                return Open(source,1179,new int[]{890,6,909,1});
            }

            internal static IndexBuffer Open(IndexBuffer source, int triangles, int[] spans)
            {
                if (QueueField == null || NativeDraw == null ||
                    source.IndexElementSize != IndexElementSize.SixteenBits ||
                    source.BufferUsage != BufferUsage.None || source.SizeInBytes != triangles * 6)
                    return null;
                IndexBuffer copy = null;
                try
                {
                    short[] data = new short[triangles * 3];
                    source.GetData<short>(data);
                    // Preserve all offsets in the original spatial tree.
                    for (int k=0; k<spans.Length; k+=2)
                        for (int i=spans[k]; i<spans[k]+spans[k+1]; ++i)
                            data[3*i+1] = data[3*i+2] = data[3*i];
                    copy = new IndexBuffer(source.GraphicsDevice,source.SizeInBytes,
                        BufferUsage.None,source.IndexElementSize);
                    copy.SetData<short>(data);
                    IndexBuffer result = copy;
                    copy = null;
                    return result;
                }
                catch (InvalidOperationException) { return null; }
                catch (NotSupportedException) { return null; }
                finally { if (copy != null) copy.Dispose(); }
            }

            internal static bool Attach(CastleDungeon room, Scene scene, DataChannel channel, TunnelPart bay)
            {
                int n = (int)channel;
                AlcoveDraw[] draws = bay == null ? room.alcoveDraws : bay.Draws;
                if (QueueField == null || NativeDraw == null || n < 0 || n >= draws.Length) return false;
                System.Collections.Generic.List<IRenderableObject>[] slots =
                    QueueField.GetValue(scene) as System.Collections.Generic.List<IRenderableObject>[];
                if (slots == null || n >= slots.Length || slots[n] == null) return false;
                BiTreeRootNode cliff = bay == null ? room.openingRoot : bay.Root;
                // Before RenderScene, under the same channel lock used by
                // AddRenderableObject. ClearObjects discards the frame entry.
                lock (slots[n])
                {
                    for (int i=0; i<slots[n].Count; ++i)
                    {
                        IRenderableObject item = slots[n][i];
                        AlcoveDraw prior = item as AlcoveDraw;
                        if (prior != null) item = prior.native;
                        if (item == null || item.GetType() != NativeDraw ||
                            !Object.ReferenceEquals(item.Vertices,cliff.VertexBuffer) ||
                            !Object.ReferenceEquals(item.Indices,cliff.IndexBuffer)) continue;
                        AlcoveDraw draw = draws[n];
                        if (draw == null || !Object.ReferenceEquals(draw.native,item))
                            draws[n] = draw = new AlcoveDraw(room,channel,item,bay);
                        slots[n][i] = draw;
                        return true;
                    }
                }
                return false;
            }

            public IndexBuffer Indices
            {
                get
                {
                    IndexBuffer copy = part == null ? room.alcoveOpening : room.tunnelVisible ? part.Mask : null;
                    return copy != null && RuntimeHooks.RenderActive &&
                        LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? copy : native.Indices;
                }
            }
            public int Effect { get { return native.Effect; } }
            public int Technique { get { return native.Technique; } }
            public int DepthTechnique { get { return native.DepthTechnique; } }
            public int ShadowTechnique { get { return native.ShadowTechnique; } }
            public VertexBuffer Vertices
            {
                get
                {
                    VertexBuffer copy = part == null ? room.alcoveLip : part.Tint;
                    return copy != null && !copy.IsDisposed && RuntimeHooks.RenderActive &&
                        LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? copy : native.Vertices;
                }
            }
            public VertexDeclaration VertexDeclaration { get { return native.VertexDeclaration; } }
            public int VertexStride { get { return native.VertexStride; } }
            public int VerticesHashCode
            {
                get
                {
                    VertexBuffer current = Vertices;
                    return Object.ReferenceEquals(current,native.Vertices) ?
                        native.VerticesHashCode : current.GetHashCode();
                }
            }
            public bool Cull(BoundingFrustum view) { return native.Cull(view); }
            public void Draw(Effect effect, BoundingFrustum view) { native.Draw(effect,view); }
            public void DrawShadow(Effect effect, BoundingFrustum view) { native.DrawShadow(effect,view); }
        }

        internal void Queue(Scene scene, DataChannel channel)
        {
            foreach (Surface surface in surfaces) scene.AddRenderableObject(channel, surface);
            if (mineTint != null)
                foreach (TunnelPart part in mineTint) AlcoveDraw.Attach(this,scene,channel,part);
            if (alcovePine != null) scene.AddRenderableObject(channel,alcovePine);
            if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel,null))
            {
                if (alcoveCollar != null) scene.AddRenderableObject(channel,alcoveCollar);
            }
            tunnelVisible = false;
            if (tunnel == null || scene.Camera == null || !TunnelPart.Inside(scene.Camera.Position)) return;
            foreach (TunnelPart part in tunnel)
                if (!AlcoveDraw.Attach(this,scene,channel,part)) return;
            foreach (TunnelPart part in tunnel) scene.AddRenderableObject(channel,part.Lining);
            tunnelVisible = true;
        }

        public void Dispose()
        {
            tunnelVisible = false;
            if (mineTint != null) { foreach (TunnelPart part in mineTint) part.Release(); mineTint = null; }
            if (tunnel != null) { foreach (TunnelPart part in tunnel) part.Release(); tunnel = null; }
            if (alcoveLip != null) { alcoveLip.Dispose(); alcoveLip = null; }
            if (alcoveRim != null) { alcoveRim.Dispose(); alcoveRim = null; }
            if (alcoveOpening != null) { alcoveOpening.Dispose(); alcoveOpening = null; }
            if (alcoveVertices != null) { alcoveVertices.Dispose(); alcoveVertices = null; }
        }


 static void Require(bool v){if(!v)throw new Exception("Test failed");}
 void SelectArmy(GameScene scene){
                 // The old black floor and two diagonal cutaways obscure the
                // stone lining behind the party. Only mask them on this FPS draw.
                openingRoot = (BiTreeRootNode)scene.Model.Trees[6];
                alcoveOpening = AlcoveDraw.Open(openingRoot.IndexBuffer,92,
                    new int[]{48,8,84,2,88,4});
                if (alcoveOpening != null)
                {
                    alcoveOwner = scene;
                    alcoveDraws = new AlcoveDraw[3];
                }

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
  for(int i=0;i<3;i++)Require(draw.Slot(i)[1].Indices==ib&&draw.Slot(i)[1].Vertices==cliff.VertexBuffer);
  for(int q=0;q<raw.Length;q++)Require(raw[q]==cliff.VertexBuffer.Raw[q]);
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
