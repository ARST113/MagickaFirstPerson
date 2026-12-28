from make import *
def extension(src):
 key='''            // Run the two rails into the existing inclined rock. The last'''
 src=once(src,key,'''            // The western ledge still has its UVs beyond the last walkable
            // strip, but tree 155 has no diffuse map. Continue the materials
            // from the two rocks that share its seams. A 6 mm offset keeps
            // the copy ahead of the black floor and its vertical return.
            BiTreeRootNode ledge = (BiTreeRootNode)scene.Model.Trees[155];
            if (ledge.Visible && ledge.VertexStride == 60)
            {
                Matrix offset = Matrix.CreateTranslation(.006f,.006f,0);
                rock.Pieces.Add(new Surface(ledge,(BiTreeRootNode)scene.Model.Trees[2],new int[]{0,2},
                    offset,new BoundingBox(new Vector3(-91.5f,2.2f,13.6f),new Vector3(-62.8f,2.5f,37))));
                rock.Pieces.Add(new Surface(ledge,(BiTreeRootNode)scene.Model.Trees[5],new int[]{2,24},
                    offset,new BoundingBox(new Vector3(-122.7f,-17.8f,-45.3f),new Vector3(-62.8f,14.7f,37.3f))));
            }
'''+key)
 key='            private bool backOnly;'
 src=once(src,key,'''            private readonly bool originalWinding;
            internal Surface(BiTreeRootNode untextured, BiTreeRootNode adjacent, int[] spans,
                Matrix transform, BoundingBox box) : this(adjacent,spans,transform,box,true)
            {
                root = untextured;
                originalWinding = true;
                material.VertexColorEnabled = false;
                material.DiffuseColor0 *= .565f;
                material.DiffuseColor1 *= .565f;
            }
'''+key)
 key='                    device.RenderState.CullMode = backOnly ? CullMode.CullClockwiseFace : CullMode.None;'
 src=once(src,key,'''                    if (!originalWinding)
                        device.RenderState.CullMode = backOnly ? CullMode.CullClockwiseFace : CullMode.None;''')
 return src
if __name__=="__main__":
 old=(here/'West.cs').read_text(encoding="utf-8-sig");v=extension(old)
 (here/'Ledge.cs').write_bytes(v.encode('utf-8'))
 (here/'Ledge.diff').write_bytes(diff('src/CastleDungeon.cs',old,v).encode('utf-8'))

