from extract import *
import difflib,re
def one(s,a,b):
 assert s.count(a)==1,a
 return s.replace(a,b)
def patch():
 c=(here/'Base.cs').read_text(encoding="utf-8-sig")
 b=(here/'Original.cs').read_text(encoding="utf-8-sig")
 anchor='            internal Surface WithoutVertexTint()'
 src=one(c,anchor,'''            // Only used on opaque, single-material spans. For the upper castle
            // stonework UV0 and UV1 are identical. Its tint is zero but the
            // layer weight is one. Preserve the wall maps, not the marble.
            internal Surface OpaqueLayer(bool second)
            {
                if (second)
                {
                    material.DiffuseTexture0 = material.DiffuseTexture1;
                    material.NormalTexture0 = material.NormalTexture1;
                    material.MaterialTexture0 = material.MaterialTexture1;
                    material.DiffuseColor0 = material.DiffuseColor1;
                    material.SpecAmount0 = material.SpecAmount1;
                    material.SpecPower0 = material.SpecPower1;
                    material.NormalPower0 = material.NormalPower1;
                    material.Reflectiveness0 = material.Reflectiveness1;
                    material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0,material.EmissiveAmount1);
                }
                material.DiffuseTexture1 = null;
                material.DiffuseTexture0AlphaDisabled = true;
                material.AlphaMask0Enabled = false;
                return WithoutVertexTint();
            }
'''+anchor)
 z=one(b,'        private sealed class MarshBand','''        private enum MarshPaint { Native, First, Second, NoTint }

        private sealed class MarshBand''')
 z=one(z,'            private int[] pair;','''            private int[] pair;
            private MarshPaint paint;''')
 z=one(z,'            internal void Mirror(int tree, int[] spans, bool flipX, float offset, float sink)','''            internal void Mirror(int tree, int[] spans, bool flipX, float offset, float sink)
            {
                Mirror(tree,spans,flipX,offset,sink,false);
            }
            internal void Mirror(int tree, int[] spans, bool flipX, float offset, float sink, bool keepPaint)''')
 z=one(z,'                Pieces.Add(new Surface(root,spans,axis * place * world,bayBounds).WithoutVertexTint());','''                Surface part = new Surface(root,spans,axis * place * world,bayBounds);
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
                    axis * reflect * world,bayBounds).OpaqueLayer(true));''')
 z=one(z,'            internal void Source(int tree, int start, Vector3 corner, Vector3 u, Vector3 v)\n            {','''            internal void Source(int tree, int start, Vector3 corner, Vector3 u, Vector3 v)
            {
                Source(tree,start,MarshPaint.NoTint,corner,u,v);
            }
            internal void Source(int tree, int start, MarshPaint layer, Vector3 corner, Vector3 u, Vector3 v)
            {
                paint = layer;''')
 z=one(z,'''                        Pieces.Add(new Surface(donor,pair,source * fit * world,
                            new BoundingBox(center-pad,center+pad)).WithoutVertexTint());''','''                        Surface part = new Surface(donor,pair,source * fit * world,
                            new BoundingBox(center-pad,center+pad));
                        if (paint == MarshPaint.NoTint) part.WithoutVertexTint();
                        else if (paint != MarshPaint.Native) part.OpaqueLayer(paint == MarshPaint.Second);
                        Pieces.Add(part);''')
 for key,layer in [('2,6','Native'),('3,91','First'),('1,45','Native'),('1,401','Second'),('0,51','Native'),('4,152','Second'),('4,282','Native')]:
  z=one(z,'band.Source('+key+',new Vector3','band.Source('+key+',MarshPaint.'+layer+',new Vector3')
 mirrors=re.findall(r'band\.Mirror\(.*?\);',z)
 assert len(mirrors)==10
 for s,keep in zip(mirrors,[True,False,True,True,True,False,True,False,True,False]):
  if keep:z=one(z,s,s[:-2]+',true);')
 z=one(z,'            // Continue the floor past the last planks at both portals.','''            // The original black transition plane is still at Y=0.265 at both
            // portals. Place the planks 7 mm above it, below the carpet.''')
 z=one(z,'band.Deck(-5.8f,4.61f,5.56f,13.8f,0.253f,2,2);','band.Deck(-5.8f,4.50f,5.56f,13.8f,0.272f,2,2);')
 z=one(z,'band.Deck(27.77f,-28.78f,35.7f,-20.64f,0.253f,1,2);','band.Deck(27.77f,-28.78f,35.7f,-20.64f,0.272f,1,2);')
 z=one(z,'            // Continue the original curved stair landing along the right side.','''            band.UpperStairWall();
            // Continue the original curved stair landing along the right side.''')
 z=one(z,'band.Mirror(1,new int[]{266,2,401,2,489,2},true,0.311f,0);','band.Mirror(1,new int[]{266,2},true,0.30918f,0,true);')
 z=one(z,'band.Mirror(4,new int[]{152,2},true,0.311f,0,true);','band.Mirror(4,new int[]{152,2},true,0.30918f,0,true);')
 z=one(z,'-0.47f,6.53f,2,1);','-0.47f,6.59f,2,1);')
 z=one(z,'-12.19f,-1.74f,-5.72f,-1.74f','-12.19f,-1.80f,-5.72f,-1.80f')
 z=one(z,'5.47f,-1.74f,11.67f,-1.74f','5.47f,-1.80f,11.67f,-1.80f')
 z=one(z,'-3.776f,0.265f,-1.9958f','-3.776f,0.265f,-1.9956f')
 z=one(z,'-0.011f,0,4.6218f','-0.011f,0,4.6213f')
 z=one(z,'-15.34f,-8.13f,-3.4f,-8.13f','-15.34f,-8.20f,-3.4f,-8.20f')
 z=one(z,'3.88f,-8.13f,15.65f,-8.13f','3.88f,-8.20f,15.65f,-8.20f')
 z=one(z,'-3.5f,-8.125f,4,-8.125f','-3.5f,-8.20f,4,-8.20f')
 return c,b,src,z
if __name__=="__main__":
 c,b,src,z=patch()
 diff=''
 for old,v,file,t in [(c,src,'CastleDungeon.cs','Proposed.cs'),(b,z,'CastleMarsh.cs','Marsh.cs')]:
  path='FirstPersonMod/src/'+file
  diff+='diff --git a/'+path+' b/'+path+'\n'+''.join(difflib.unified_diff(old.splitlines(1),v.splitlines(1),'a/'+path,'b/'+path))
  (here/t).write_bytes(v.encode('utf-8'))
 (here/'Marsh.diff').write_bytes(diff.encode('utf-8'))

