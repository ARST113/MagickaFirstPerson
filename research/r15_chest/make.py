from yard import *
import difflib
def once(src,key,text):
 assert src.count(key)==1,key
 return src.replace(key,text)
def diff(rel,old,new):
 path='FirstPersonMod/'+rel
 s='diff --git a/'+path+' b/'+path+'\n'
 if not old:s+='new file mode 100644\n'
 return s+''.join(difflib.unified_diff(old.splitlines(1),new.splitlines(1),'a/'+path if old else '/dev/null','b/'+path))

def produce():
 base=here/'Base.cs'
 if not base.exists():base.write_bytes((here.parents[1]/'src/CastleDungeon.cs').read_bytes())
 old=base.read_text(encoding="utf-8-sig")
 key='        private const string Hideout ='
 source=once(old,key,'''        private const string Garden = "Content/Levels/WizardCastle/wc_s4.xnb";
        private const string GardenDigest = "'''+yard().hash+'''";
'''+key)
 key='            new SceneLayout("wc_s3",true,Source,Digest),'
 source=once(source,key,key+'''
            new SceneLayout("wc_s4",false,Garden,GardenDigest),
            new SceneLayout("wc2_s1",false,Garden,GardenDigest),''')
 key='        // Havindr inn, authored on axes rotated by 15 degrees. Only the'
 source=once(source,key,'''        // Both visits to the castle use the same chest garden. The grass is
        // level, but the last four wall sections rise 1.63 m above it.
        private static Surface[] GardenWall(GameScene scene)
        {
            BiTreeRootNode stone = (BiTreeRootNode)scene.Model.Trees[64];
            BiTreeRootNode tiles = (BiTreeRootNode)scene.Model.Trees[67];
            BoundingBox foot = new BoundingBox(new Vector3(-40,5,9),new Vector3(-18,12,19));
            BoundingBox gate = new BoundingBox(new Vector3(-27,6,-2),new Vector3(-17,15,10));
            BoundingBox turn = new BoundingBox(new Vector3(-47,6,-1),new Vector3(-38,16,19));
            // One full V repeat per run, inset just behind the original faces.
            int[] last = {173,8};
            Matrix lower = Matrix.CreateTranslation(.018f,-3.4095f,.012f);
            Matrix leftPier = Matrix.CreateTranslation(-.018f,-3,-.012f);
            // Reflect at the last inner corner, with a small overlap. The
            // opposite end meets the existing tower beyond the walkable area.
            Matrix bend = Matrix.CreateTranslation(39.518574f,0,-16.805283f)
                * Matrix.CreateScale(1,1,-1) * Matrix.CreateRotationY(MathHelper.ToRadians(120))
                * Matrix.CreateTranslation(-39.448574f,0,16.835283f);
            return new Surface[] {
                new Surface(stone,new int[]{169,4},Matrix.CreateTranslation(.018f,-3.795f,.012f),foot,true),
                new Surface(stone,last,lower,foot,true),
                // Continue the two separate piers. Keep the door and threshold free.
                new Surface(stone,new int[]{57,2,81,2,97,2},Matrix.CreateTranslation(.018f,-3,.012f),gate,true),
                new Surface(stone,new int[]{55,2,95,2},leftPier,gate,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[65],new int[]{0,2},leftPier,gate,true),
                new Surface(tiles,new int[]{14,6,68,12},Matrix.CreateTranslation(0,-.015f,0),gate,true),
                new Surface(stone,new int[]{127,16,173,8},bend,turn,true),
                new Surface(stone,last,lower * bend,turn,true),
                new Surface(tiles,new int[]{0,14,31,6,45,4,55,12},bend,turn,true),
                // The original turf falls short of the bend by up to 19 cm.
                new Surface((BiTreeRootNode)scene.Model.Trees[0],new int[]{29,2},
                    Matrix.CreateTranslation(0,-.02f,.37f),
                    new BoundingBox(new Vector3(-50,9,12),new Vector3(-30,10,19)),true)
            };
        }

'''+key)
 key='            if (model == Hall)'
 source=once(source,key,'''            if (model == Garden)
            {
                surfaces = GardenWall(scene);
                return;
            }
'''+key)
 (here/'Candidate.cs').write_text(source,encoding='utf-8')
 (here/'Yard.diff').write_bytes(diff('src/CastleDungeon.cs',old,source).encode('utf-8'))
if __name__=='__main__':produce()

