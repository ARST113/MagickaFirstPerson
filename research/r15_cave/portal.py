from make import *

def portal(stone):
 key='        private CastleDungeon(GameScene scene, string model)'
 candidate=once(stone,key,'''        // A seven-triangle cap in the stock cliff hides the space behind
        // the book. Leave the native tree, its buffers and collision alone.
        // The per-channel adapter only substitutes indices on this FPS frame.
        private GameScene alcoveOwner;
        private IndexBuffer alcoveOpening;
        private AlcoveDraw[] alcoveDraws;
        private VertexBuffer alcoveRim;
        private Surface alcoveCollar;

        private void PrepareOpening(GameScene scene, BiTreeRootNode cliff, float[] data)
        {
            IndexBuffer opening = AlcoveDraw.Open(cliff.IndexBuffer);
            if (opening == null) return;
            VertexBuffer lining = null;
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
                lining = new VertexBuffer(cliff.VertexBuffer.GraphicsDevice,data.Length*4,BufferUsage.None);
                lining.SetData<float>(data);
                alcoveCollar = new Surface(cliff,new int[]{966,42},Matrix.Identity,
                    new BoundingBox(new Vector3(-26.1f,-1.8f,6.3f),new Vector3(-16.5f,5,11.8f)));
                alcoveCollar.AlcoveMaterial(lining,null);
                alcoveOwner = scene;
                alcoveDraws = new AlcoveDraw[3];
                alcoveRim = lining;
                alcoveOpening = opening;
                lining = null;
                opening = null;
            }
            finally
            {
                if (lining != null) lining.Dispose();
                if (opening != null) opening.Dispose();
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

            private AlcoveDraw(CastleDungeon owner, DataChannel selected, IRenderableObject original)
            {
                room = owner;
                channel = selected;
                native = original;
            }

            internal static IndexBuffer Open(IndexBuffer source)
            {
                if (QueueField == null || NativeDraw == null ||
                    source.IndexElementSize != IndexElementSize.SixteenBits ||
                    source.BufferUsage != BufferUsage.None || source.SizeInBytes != 1179 * 6)
                    return null;
                IndexBuffer copy = null;
                try
                {
                    short[] data = new short[1179 * 3];
                    source.GetData<short>(data);
                    // Collapse only 890..895 and 909, preserving every draw
                    // range and start index in the renderer's spatial tree.
                    for (int i=890; i<=909; ++i)
                        if (i<=895 || i==909)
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

            internal static bool Attach(CastleDungeon room, Scene scene, DataChannel channel)
            {
                int n = (int)channel;
                if (n < 0 || n >= room.alcoveDraws.Length) return false;
                System.Collections.Generic.List<IRenderableObject>[] slots =
                    QueueField.GetValue(scene) as System.Collections.Generic.List<IRenderableObject>[];
                if (slots == null || n >= slots.Length || slots[n] == null) return false;
                BiTreeRootNode cliff = (BiTreeRootNode)room.alcoveOwner.Model.Trees[5];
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
                        AlcoveDraw draw = room.alcoveDraws[n];
                        if (draw == null || !Object.ReferenceEquals(draw.native,item))
                            room.alcoveDraws[n] = draw = new AlcoveDraw(room,channel,item);
                        slots[n][i] = draw;
                        return true;
                    }
                }
                return false;
            }

            public IndexBuffer Indices
            {
                get { return room.alcoveOpening != null && RuntimeHooks.RenderActive &&
                    LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? room.alcoveOpening : native.Indices; }
            }
            public int Effect { get { return native.Effect; } }
            public int Technique { get { return native.Technique; } }
            public int DepthTechnique { get { return native.DepthTechnique; } }
            public int ShadowTechnique { get { return native.ShadowTechnique; } }
            public VertexBuffer Vertices { get { return native.Vertices; } }
            public VertexDeclaration VertexDeclaration { get { return native.VertexDeclaration; } }
            public int VertexStride { get { return native.VertexStride; } }
            public int VerticesHashCode { get { return native.VerticesHashCode; } }
            public bool Cull(BoundingFrustum view) { return native.Cull(view); }
            public void Draw(Effect effect, BoundingFrustum view) { native.Draw(effect,view); }
            public void DrawShadow(Effect effect, BoundingFrustum view) { native.DrawShadow(effect,view); }
        }

'''+key)
 key='                    alcoveVertices = copy;\n                    copy = null;'
 candidate=once(candidate,key,key+'''
                    PrepareOpening(scene,cliff,data);''')
 key='            foreach (Surface surface in surfaces) scene.AddRenderableObject(channel, surface);'
 candidate=once(candidate,key,key+'''
            if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel))
                scene.AddRenderableObject(channel,alcoveCollar);''')
 key='            if (alcoveVertices != null) { alcoveVertices.Dispose(); alcoveVertices = null; }'
 candidate=once(candidate,key,'''            if (alcoveRim != null) { alcoveRim.Dispose(); alcoveRim = null; }
            if (alcoveOpening != null) { alcoveOpening.Dispose(); alcoveOpening = null; }
'''+key)
 key='                return frustum.Contains(bounds) == ContainmentType.Disjoint;'
 candidate=once(candidate,key,'''                if (tiled != null && (tiled.IsDisposed || !RuntimeHooks.RenderActive)) return true;
'''+key)
 return candidate
if __name__=='__main__':
 stone=(here/'Stone.cs').read_text(encoding="utf-8-sig")
 v=portal(stone)
 (here/'Open.cs').write_bytes(v.encode('utf-8'))
 (here/'CaveOpen.diff').write_bytes(diff('src/CastleDungeon.cs',stone,v).encode('utf-8'))

