from lip import *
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
 if not p.exists():p.write_bytes((here.parent/'r13_run/R15g-sources/CastleDungeon.cs').read_bytes())
 src=p.read_text(encoding="utf-8-sig")
 assert 'private sealed class AlcoveDraw' in src and 'tiled.IsDisposed' in src
 return src
def make(old):
 src=old
 key="                    TileAlcove(data);"
 src=once(src,key,"                    float[] lip = (float[])data.Clone();\n"+key)
 src=once(src,'PrepareOpening(scene,cliff,data);','PrepareOpening(scene,cliff,data,lip);')
 src=once(src,"        // The per-channel adapter only substitutes indices on this FPS frame.","        // The per-channel adapter supplies the open indices and lip tint on this FPS frame.")
 src=once(src,'        private VertexBuffer alcoveRim;','        private VertexBuffer alcoveRim, alcoveLip;')
 src=once(src,'private void PrepareOpening(GameScene scene, BiTreeRootNode cliff, float[] data)','private void PrepareOpening(GameScene scene, BiTreeRootNode cliff, float[] data, float[] lip)')
 src=once(src,'            VertexBuffer lining = null;','            VertexBuffer lining = null, mouth = null;')
 key='                    if (p.Z < .7f) continue;'
 src=once(src,key,'''                    // The original mouth fades to zero against the removed cap.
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
'''+key)
 key='                lining = new VertexBuffer(cliff.VertexBuffer.GraphicsDevice,data.Length*4,BufferUsage.None);'
 src=once(src,key,'''                mouth = new VertexBuffer(cliff.VertexBuffer.GraphicsDevice,lip.Length*4,BufferUsage.None);
                mouth.SetData<float>(lip);
'''+key)
 src=once(src,'                alcoveRim = lining;','                alcoveLip = mouth;\n                mouth = null;\n                alcoveRim = lining;')
 src=once(src,'                if (lining != null) lining.Dispose();','                if (mouth != null) mouth.Dispose();\n                if (lining != null) lining.Dispose();')
 src=once(src,'VertexBuffer copy = part == null ? null : part.Tint;','VertexBuffer copy = part == null ? room.alcoveLip : part.Tint;')
 key='            if (alcoveRim != null) { alcoveRim.Dispose(); alcoveRim = null; }'
 src=once(src,key,"            if (alcoveLip != null) { alcoveLip.Dispose(); alcoveLip = null; }\n"+key)
 return src
if __name__=="__main__":
 old=base();v=make(old)
 (here/'Lip.cs').write_bytes(v.encode('utf-8'))
 (here/'Lip.diff').write_bytes(diff('src/CastleDungeon.cs',old,v).encode('utf-8'))

