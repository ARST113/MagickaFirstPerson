from pathlib import Path
import difflib
here=Path(__file__).parent.resolve()
def edit(v,old,new):
 assert v.count(old)==1,old
 return v.replace(old,new)
def build(base):
 v=edit(base,'        private const string SwampCrypt = ','''        private const string SwampGate = "Content/Levels/Swamp/sw_s2.xnb";
        private const string SwampGateDigest = "728C0EC3A3E9D0C6B60A40C2EB99A18B8E064009F1EEDA8954487C1514BC8836";
        private const string SwampCrypt = ''')
 v=edit(v,'            new SceneLayout("sw_s2S",','''            new SceneLayout("sw_s2",false,SwampGate,SwampGateDigest),
            new SceneLayout("sw_s2S",''')
 v=edit(v,'            if (model == SwampCrypt)','''            if (model == SwampGate)
            {
                surfaces = MonasteryPassage(scene);
                return;
            }
            if (model == SwampCrypt)''')
 v=edit(v,'            internal bool PrepareTint(GameScene scene, int tree, int count)','''            // The twenty arch faces have private vertices. Keep the fully lit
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

            internal bool PrepareTint(GameScene scene, int tree, int count)''')
 v=edit(v,'        private void PrepareMineTint(GameScene scene, bool drift)','''        private const float ArchFade = .68f;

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

        private void PrepareMineTint(GameScene scene, bool drift)''')
 v=edit(v,'            internal void AlcoveMaterial(VertexBuffer copy, RenderDeferredEffect path)','''            internal Surface ArchLight(VertexBuffer copy, float scale)
            {
                tiled = copy;
                material.DiffuseColor0 *= scale;
                return this;
            }

            internal void AlcoveMaterial(VertexBuffer copy, RenderDeferredEffect path)''')
 return v
if __name__=="__main__":
 base=(here/'Kernel.cs').read_text(encoding="utf-8-sig")
 v=build(base)
 path='FirstPersonMod/src/CastleDungeon.cs'
 diff='diff --git a/'+path+' b/'+path+'\n'+''.join(difflib.unified_diff(base.splitlines(1),v.splitlines(1),'a/'+path,'b/'+path))
 (here/'Gate.diff').write_bytes(diff.encode('utf-8'))
 (here/'Proposed.cs').write_bytes(v.encode('utf-8'))

