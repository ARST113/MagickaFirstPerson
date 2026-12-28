from make import *
def pine(src):
 key='                surfaces[i].AlcoveMaterial(alcoveVertices,i == 1 ? path : null);'
 src=once(src,key,key+'''
            // The pine across the path is below the cliff. From the book
            // only its trunk faces us. Draw the backs of its original leaf
            // cards with their own cutout, leaving bark and other trees alone.
            BiTreeRootNode pine = (BiTreeRootNode)scene.Model.Trees[19];
            if (pine.Visible && pine.Sway == 0)
                alcovePine = new Surface(pine,new int[]{330,4,360,232},Matrix.Identity,
                    new BoundingBox(new Vector3(-17.2f,-4.7f,15.7f),new Vector3(-12,3,20.9f)),true).BackFaces();''')
 src=once(src,'        private Surface alcoveCollar;', '        private Surface alcoveCollar, alcovePine;')
 key='            if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel,null))'
 src=once(src,key,'            if (alcovePine != null) scene.AddRenderableObject(channel,alcovePine);\n'+key)
 key='            internal Surface WithoutVertexTint()'
 src=once(src,key,'''            private bool backOnly;
            internal Surface BackFaces()
            {
                backOnly = true;
                return this;
            }
'''+key)
 src=once(src,'                    device.RenderState.CullMode = CullMode.None;','                    device.RenderState.CullMode = backOnly ? CullMode.CullClockwiseFace : CullMode.None;')
 return src
if __name__=="__main__":
 old=(here/'Lip.cs').read_text(encoding="utf-8-sig");v=pine(old)
 (here/'Pine.cs').write_bytes(v.encode('utf-8'))
 (here/'Pine.diff').write_bytes(diff('src/CastleDungeon.cs',old,v).encode('utf-8'))

