from make import *
def rails(src):
 key='''            // Continue the back wall behind the entrance and the secret alcove.'''
 return once(src,key,'''            // Run the two rails into the existing inclined rock. The last
            // bay's rail section and sleeper spacing differ by 3.8 cm.
            BiTreeRootNode rail = (BiTreeRootNode)scene.Model.Trees[72];
            BoundingBox tail = new BoundingBox(new Vector3(15.8f,-.1f,5.1f),new Vector3(20.3f,.3f,17.1f));
            rock.Pieces.Add(new Surface(rail,new int[]{372,48},
                Matrix.CreateTranslation(1.60707f,0,6.15715f),tail,true).WithoutVertexTint());
            rock.Pieces.Add(new Surface(rail,new int[]{372,60},
                Matrix.CreateTranslation(2.89170f,0,11.07898f),tail,true).WithoutVertexTint());
            for (int i=1; i<=3; ++i)
            {
                int[] ties = i<3 ? new int[]{1362,124,1606,16} : new int[]{1362,62,1606,8};
                rock.Pieces.Add(new Surface(rail,ties,
                    Matrix.CreateTranslation(1.28286f*i,0,4.88407f*i),tail,true).WithoutVertexTint());
            }
'''+key)
if __name__=="__main__":
 old=(here/'Shaft.cs').read_text(encoding="utf-8-sig");v=rails(old)
 (here/'Rails.cs').write_bytes(v.encode('utf-8'))
 (here/'Rails.diff').write_bytes(diff('src/CastleDungeon.cs',old,v).encode('utf-8'))

