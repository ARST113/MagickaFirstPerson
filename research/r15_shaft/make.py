from pixels import *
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
 key="        private TunnelPart[] tunnel;"
 src=once(src,key,"        private TunnelPart[] mineTint;\n"+key)
 key='            internal static bool Inside(Vector3 eye)'
 src=once(src,key,'''            // The overhead view fades the mine entrances to pure black
            // inside walkable areas. Lift only their baked RGB, leaving each
            // native light, UV, texture blend, index and shadow caster intact.
            internal VertexBuffer Tint { get { return Mask == null ? vertices : null; } }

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

'''+key)
 key='        private sealed class AlcoveDraw : IRenderableObject'
 src=once(src,key,'''        private void PrepareMineTint(GameScene scene, bool drift)
        {
            TunnelPart[] parts = drift ? new TunnelPart[]{ new TunnelPart() } :
                new TunnelPart[]{ new TunnelPart(),new TunnelPart(),new TunnelPart() };
            try
            {
                if (drift ? parts[0].PrepareTint(scene,18,2307) :
                    parts[0].PrepareTint(scene,1,923) && parts[1].PrepareTint(scene,4,4958) &&
                    parts[2].PrepareTint(scene,72,3718))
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

'''+key)
 key='                if (n < 0 || n >= draws.Length) return false;'
 src=once(src,key,'                if (QueueField == null || NativeDraw == null || n < 0 || n >= draws.Length) return false;')
 src=once(src,'            public VertexBuffer Vertices { get { return native.Vertices; } }','''            public VertexBuffer Vertices
            {
                get
                {
                    VertexBuffer copy = part == null ? null : part.Tint;
                    return copy != null && !copy.IsDisposed && RuntimeHooks.RenderActive &&
                        LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? copy : native.Vertices;
                }
            }''')
 src=once(src,'            public int VerticesHashCode { get { return native.VerticesHashCode; } }','''            public int VerticesHashCode
            {
                get
                {
                    VertexBuffer current = Vertices;
                    return Object.ReferenceEquals(current,native.Vertices) ?
                        native.VerticesHashCode : current.GetHashCode();
                }
            }''')
 for name,flag in [('RailDrift','true'),('PlatformShaft','false')]:
  key='                surfaces = '+name+'(scene);'
  src=once(src,key,key+'\n                PrepareMineTint(scene,'+flag+');')
 key='            if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel,null))'
 src=once(src,key,'''            if (mineTint != null)
                foreach (TunnelPart part in mineTint) AlcoveDraw.Attach(this,scene,channel,part);
'''+key)
 key='            if (tunnel != null) { foreach (TunnelPart part in tunnel) part.Release(); tunnel = null; }'
 src=once(src,key,'''            if (mineTint != null) { foreach (TunnelPart part in mineTint) part.Release(); mineTint = null; }
'''+key)
 return src
if __name__=="__main__":
 old=base();v=make(old)
 (here/'Shaft.cs').write_bytes(v.encode('utf-8'))
 (here/'Shaft.diff').write_bytes(diff('src/CastleDungeon.cs',old,v).encode('utf-8'))

