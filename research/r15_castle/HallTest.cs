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
 public class Native{public BiTreeRootNode[] Trees=new BiTreeRootNode[115];}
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
  public bool opaque;public int layer=-1; public Surface WithoutVertexTint(){return this;}
  public int[] spans;public BoundingBox bounds; public VertexBuffer vb;
  public Surface OpaqueLayer(bool second){opaque=true;layer=second?1:0;return this;}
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
                    else if (tree == 114)
                    {
                        // sw_s5. The marble path, ramp and landing have their
                        // own mesh. Preserve its bright threshold and let the
                        // floor darken over the full length of the passage.
                        floor = .85f + .036f * (z + 90.796f);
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

        private enum MarshPaint { Native, First, Second, NoTint }

        private sealed class MarshBand
        {
            private readonly GameScene scene;
            private readonly Matrix axis;
            private readonly Matrix world;
            private readonly BoundingBox bayBounds;
            private BiTreeRootNode donor;
            private Matrix source;
            private int[] pair;
            private MarshPaint paint;
            internal readonly List<Surface> Pieces = new List<Surface>();

            internal MarshBand(GameScene scene, float degrees, BoundingBox bounds)
            {
                this.scene = scene;
                axis = Matrix.CreateRotationY(MathHelper.ToRadians(degrees));
                world = Matrix.Transpose(axis);
                bayBounds = bounds;
            }

            internal void Mirror(int tree, int[] spans, bool flipX, float offset, float sink)
            {
                Mirror(tree,spans,flipX,offset,sink,false);
            }
            internal void Mirror(int tree, int[] spans, bool flipX, float offset, float sink, bool keepPaint)
            {
                Matrix place = Matrix.Identity;
                if (flipX)
                {
                    place.M11 = -1;
                    place.M41 = offset;
                }
                else
                {
                    place.M33 = -1;
                    place.M43 = offset;
                }
                place.M42 = -sink;
                BiTreeRootNode root = (BiTreeRootNode)scene.Model.Trees[tree];
                Surface part = new Surface(root,spans,axis * place * world,bayBounds);
                Pieces.Add(keepPaint ? part : part.WithoutVertexTint());
            }

            internal void UpperStairWall()
            {
                // In the stairwell the whole upper ring and the bevel under it fade to black.
                // Keep the curved wall and the window outline. Skip the lower jamb faces.
                BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[1];
                Matrix inset = Matrix.CreateScale(.99932f,1f,.99932f);
                inset.M41 = .1555f * (1f - inset.M11);
                inset.M43 = -22.3f * (1f - inset.M33);
                Pieces.Add(new Surface(wall,new int[]{323,87,413,86,500,6},
                    axis * inset * world,bayBounds).OpaqueLayer(true));
                Matrix reflect = Matrix.Identity;
                reflect.M11 = -1;
                reflect.M41 = .30918f;
                Pieces.Add(new Surface(wall,new int[]{401,2,489,2},
                    axis * reflect * world,bayBounds).OpaqueLayer(true));
            }

            private static Matrix Frame(Vector3 p, Vector3 u, Vector3 v)
            {
                Matrix m = Matrix.Identity;
                m.Right = u;
                m.Up = v;
                m.Backward = Vector3.Normalize(Vector3.Cross(u,v));
                m.Translation = p;
                return m;
            }

            internal void Source(int tree, int start, Vector3 corner, Vector3 u, Vector3 v)
            {
                Source(tree,start,MarshPaint.NoTint,corner,u,v);
            }
            internal void Source(int tree, int start, MarshPaint layer, Vector3 corner, Vector3 u, Vector3 v)
            {
                paint = layer;
                donor = (BiTreeRootNode)scene.Model.Trees[tree];
                pair = new int[] {start,2};
                source = axis * Matrix.Invert(Frame(corner,u,v));
            }

            // Alternate the winding at the seams to match both texture layers.
            internal void Span(Vector3 corner, Vector3 along, Vector3 up, int nx, int ny)
            {
                Vector3 u = along / nx, v = up / ny;
                Vector3 dx = Vector3.TransformNormal(u,world);
                Vector3 dy = Vector3.TransformNormal(v,world);
                Vector3 pad = (Vector3.Max(dx,-dx) + Vector3.Max(dy,-dy)) * .5f + new Vector3(.1f);
                for (int i=0; i<nx; i++)
                {
                    for (int j=0; j<ny; j++)
                    {
                        Vector3 p = corner + (i+i%2) * u + (j+j%2) * v;
                        Matrix fit = Frame(p,i%2 == 0 ? u : -u,j%2 == 0 ? v : -v);
                        Vector3 center = Vector3.Transform(corner + (i+.5f)*u + (j+.5f)*v,world);
                        Surface part = new Surface(donor,pair,source * fit * world,
                            new BoundingBox(center-pad,center+pad));
                        if (paint == MarshPaint.NoTint) part.WithoutVertexTint();
                        else if (paint != MarshPaint.Native) part.OpaqueLayer(paint == MarshPaint.Second);
                        Pieces.Add(part);
                    }
                }
            }

            internal void Wall(float x, float z, float endX, float endZ,
                float low, float high, int nx, int ny)
            {
                Span(new Vector3(x,low,z),new Vector3(endX-x,0,endZ-z),
                    new Vector3(0,high-low,0),nx,ny);
            }

            internal void Deck(float x, float z, float endX, float endZ, float height, int nx, int ny)
            {
                Span(new Vector3(x,height,z),new Vector3(endX-x,0,0),
                    new Vector3(0,0,endZ-z),nx,ny);
            }
        }

        private Surface[] CastlePassage(GameScene scene)
        {
            // The one moving leaf swings past the original arch at Z=-91.438.
            // Start the wider inner vault just inside the rim. Its profile
            // clears the top of the leaf and follows the original marble ramp.
            BoundingBox bounds = new BoundingBox(new Vector3(20,-1,-103),new Vector3(27,10,-91));
            MarshBand hall = new MarshBand(scene,0,bounds);
            BiTreeRootNode posts = (BiTreeRootNode)scene.Model.Trees[71];
            BiTreeRootNode arch = (BiTreeRootNode)scene.Model.Trees[79];
            int[] sides = {16,8,30,2,38,2}, crown = {16,12};
            float light = .92f;
            for (int i=0; i<6; ++i)
            {
                // Reflected pairs keep both ends of the stone UVs continuous.
                bool flip = (i&1)==0;
                Matrix fit = Matrix.CreateScale(1.14f,1.08f,(flip ? -1.8f : 1.8f)/1.35197f);
                fit.M41 = 23.77f * (1f-fit.M11);
                fit.M42 = 2.4f * (1f-fit.M22);
                fit.M43 = -91.42f - 1.8f*i + fit.M33*(flip ? 91.43835f : 90.08638f);
                hall.Pieces.Add(new Surface(posts,sides,fit,bounds).OpaqueLayer(false).ArchLight(null,light));
                hall.Pieces.Add(new Surface(arch,crown,fit,bounds).OpaqueLayer(true).ArchLight(null,light));
                light *= .89f;
            }
            // The tower has a flat masonry panel. Mirror it across the far
            // landing, 8.66 m beyond trigger_hard and ahead of the floor edge.
            hall.Source(42,6,MarshPaint.First,new Vector3(34.49063f,10.57367f,-93.91451f),
                new Vector3(2.75883f,-.25292f,0),new Vector3(.70234f,7.66113f,0));
            int first = hall.Pieces.Count;
            hall.Wall(21.22f,-102.19f,26.06f,-102.19f,2f,9.12f,2,1);
            for (int i=first; i<hall.Pieces.Count; ++i) hall.Pieces[i].ArchLight(null,light);
            Surface[] result = hall.Pieces.ToArray();

            // Use the existing per-channel tint adapter. Unsupported readback
            // keeps the original floor and still draws the passage.
            TunnelPart floor = new TunnelPart();
            try
            {
                if (floor.PrepareTint(scene,114,15))
                {
                    alcoveOwner = scene;
                    mineTint = new TunnelPart[]{floor};
                }
            }
            catch (System.InvalidOperationException) { }
            catch (System.NotSupportedException) { }
            finally { if (mineTint == null) floor.Release(); }
            return result;
        }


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
