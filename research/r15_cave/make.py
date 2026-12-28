from verify import *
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
 assert 'MineAlcoveDigest' in src and 'GardenDigest' in src
 return src
def textured(old):
 key='        private CastleDungeon(GameScene scene, string model)'
 src=once(old,key,'''        // Only the three copies in the hidden Thunders chamber use this
        // buffer. The original cliff's UV island covers just a few texels
        // and its black vertex tint conceals the closed end from above.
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

'''+key)
 key='                surfaces = AmbushAlcove(scene);'
 src=once(src,key,key+'''
                PrepareAlcove(scene);''')
 src=once(src,'''        // All graphics resources are borrowed from the native level.
        public void Dispose() { }''','''        public void Dispose()
        {
            if (alcoveVertices != null) { alcoveVertices.Dispose(); alcoveVertices = null; }
        }''')
 key='            public VertexBuffer Vertices { get { return root.VertexBuffer; } }'
 src=once(src,key,'''            private VertexBuffer tiled;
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
            public VertexBuffer Vertices { get { return tiled ?? root.VertexBuffer; } }''')
 return src
def material_patch():
 old=base();v=textured(old)
 (here/'Stone.cs').write_bytes(v.encode('utf-8'))
 (here/'CaveStone.diff').write_bytes(diff('src/CastleDungeon.cs',old,v).encode('utf-8'))
 return v
if __name__=='__main__':material_patch()

