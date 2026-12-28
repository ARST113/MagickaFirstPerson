from placement import *
import difflib
def once(src,key,text):
 assert src.count(key)==1,key
 return src.replace(key,text)
def diff(rel,old,new):
 path='FirstPersonMod/'+rel
 s='diff --git a/'+path+' b/'+path+'\n'
 if not old:s+='new file mode 100644\n'
 return s+''.join(difflib.unified_diff(old.splitlines(1),new.splitlines(1),'a/'+path if old else '/dev/null','b/'+path))


def base():
 p=here/'Base.cs'
 if not p.exists():p.write_bytes((here.parents[1]/'src/CastleDungeon.cs').read_bytes())
 src=p.read_text(encoding="utf-8-sig")
 assert 'private sealed class AlcoveDraw' in src and 'tiled.IsDisposed' in src
 return src
def make(old):
 src=old
 key='        private sealed class AlcoveDraw : IRenderableObject'
 src=once(src,key,'''        // The script walks the party through the rear wall for one second
        // during the transition to mi_s2. Keep the entrance untouched and
        // continue its own three strips to the end of the collision tunnel.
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

'''+key)
 key='            private readonly IRenderableObject native;'
 src=once(src,key,key+'''
            private readonly TunnelPart part;''')
 src=once(src,'private AlcoveDraw(CastleDungeon owner, DataChannel selected, IRenderableObject original)','private AlcoveDraw(CastleDungeon owner, DataChannel selected, IRenderableObject original, TunnelPart bay)')
 key='                native = original;'
 src=once(src,key,key+'''
                part = bay;''')
 key='            internal static IndexBuffer Open(IndexBuffer source)\n            {'
 src=once(src,key,key+'''
                return Open(source,1179,new int[]{890,6,909,1});
            }

            internal static IndexBuffer Open(IndexBuffer source, int triangles, int[] spans)
            {''')
 src=once(src,'source.SizeInBytes != 1179 * 6','source.SizeInBytes != triangles * 6')
 src=once(src,'short[] data = new short[1179 * 3];','short[] data = new short[triangles * 3];')
 src=once(src,'''                    // Collapse only 890..895 and 909, preserving every draw
                    // range and start index in the renderer's spatial tree.
                    for (int i=890; i<=909; ++i)
                        if (i<=895 || i==909)''','''                    // Preserve all offsets in the original spatial tree.
                    for (int k=0; k<spans.Length; k+=2)
                        for (int i=spans[k]; i<spans[k]+spans[k+1]; ++i)''')
 src=once(src,'''            internal static bool Attach(CastleDungeon room, Scene scene, DataChannel channel)
            {
                int n = (int)channel;
                if (n < 0 || n >= room.alcoveDraws.Length) return false;''','''            internal static bool Attach(CastleDungeon room, Scene scene, DataChannel channel, TunnelPart bay)
            {
                int n = (int)channel;
                AlcoveDraw[] draws = bay == null ? room.alcoveDraws : bay.Draws;
                if (n < 0 || n >= draws.Length) return false;''')
 src=once(src,'BiTreeRootNode cliff = (BiTreeRootNode)room.alcoveOwner.Model.Trees[5];','BiTreeRootNode cliff = bay == null ? (BiTreeRootNode)room.alcoveOwner.Model.Trees[5] : bay.Root;')
 src=once(src,'AlcoveDraw draw = room.alcoveDraws[n];','AlcoveDraw draw = draws[n];')
 src=once(src,'room.alcoveDraws[n] = draw = new AlcoveDraw(room,channel,item);','draws[n] = draw = new AlcoveDraw(room,channel,item,bay);')
 src=once(src,'''                get { return room.alcoveOpening != null && RuntimeHooks.RenderActive &&
                    LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? room.alcoveOpening : native.Indices; }''','''                get
                {
                    IndexBuffer copy = part == null ? room.alcoveOpening : room.tunnelVisible ? part.Mask : null;
                    return copy != null && RuntimeHooks.RenderActive &&
                        LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? copy : native.Indices;
                }''')
 key='                PrepareAlcove(scene);'
 src=once(src,key,'''                alcoveOwner = scene;
'''+key+'''
                PrepareTunnel(scene);''')
 src=once(src,'if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel))','if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel,null))')
 key='                scene.AddRenderableObject(channel,alcoveCollar);'
 src=once(src,key,key+'''
            tunnelVisible = false;
            if (tunnel == null || scene.Camera == null || !TunnelPart.Inside(scene.Camera.Position)) return;
            foreach (TunnelPart part in tunnel)
                if (!AlcoveDraw.Attach(this,scene,channel,part)) return;
            foreach (TunnelPart part in tunnel) scene.AddRenderableObject(channel,part.Lining);
            tunnelVisible = true;''')
 key='            if (alcoveRim != null) { alcoveRim.Dispose(); alcoveRim = null; }'
 src=once(src,key,'''            tunnelVisible = false;
            if (tunnel != null) { foreach (TunnelPart part in tunnel) part.Release(); tunnel = null; }
'''+key)
 key='            private VertexBuffer tiled;'
 src=once(src,key,key+'''
            private CastleDungeon tunnelOwner;
            internal void TunnelBuffer(VertexBuffer buffer, CastleDungeon owner)
            {
                tiled = buffer;
                tunnelOwner = owner;
            }''')
 key='                if (tiled != null && (tiled.IsDisposed || !RuntimeHooks.RenderActive)) return true;'
 src=once(src,key,'''                if (tunnelOwner != null && !tunnelOwner.tunnelVisible) return true;
'''+key)
 src=once(src,'public int ShadowTechnique { get { return -1; } }','public int ShadowTechnique { get { return tunnelOwner != null && root.CastShadows ? 5 : -1; } }')
 return src
if __name__=='__main__':
 old=base();v=make(old)
 (here/'Tunnel.cs').write_bytes(v.encode('utf-8'))
 (here/'Tunnel.diff').write_bytes(diff('src/CastleDungeon.cs',old,v).encode('utf-8'))

