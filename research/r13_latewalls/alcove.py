from pocket import *
from candidate import once, vector
import difflib
def propose():
 a=pocket()
 old=(here/'Candidate.cs').read_text(encoding="utf-8-sig")
 rel='FirstPersonMod/src/CastleDungeon.cs'
 digest=load('mi_s1')[5]
 anchor='        private const string MineDrift = '
 src=once(old,anchor,'        private const string MineAlcove = "Content/Levels/Mines/mi_s1.xnb";\n        private const string MineAlcoveDigest = "'+digest+'";\n'+anchor)
 anchor='            new SceneLayout("mi_s2",true,MineDrift,MineDriftDigest),'
 src=once(src,anchor,'            new SceneLayout("mi_s1",false,MineAlcove,MineAlcoveDigest),\n'+anchor)
 anchor='        private CastleDungeon(GameScene scene, string model)\n        {\n'
 method='''        // The Thunders book and ambush spawns sit behind the original
        // short lip. The collision cave is six metres deeper. Continue
        // its arch inside the mountain, keeping the native lip intact.
        private static Surface[] AmbushAlcove(GameScene scene)
        {
            BiTreeRootNode cliff = (BiTreeRootNode)scene.Model.Trees[5];
            Matrix axis = Matrix.CreateRotationY(-.57595865f);
            Matrix into = Matrix.CreateTranslation(22,0,-9) * axis;
            Matrix back = Matrix.Transpose(axis) * Matrix.CreateTranslation(-22,0,9);
            return new Surface[] {
'''
 calls=[]
 for t,ranges,scale,pos,comment in a.pieces:
  spans=','.join(f'{i},{k}'for i,k in ranges)
  mesh=world(t)
  lo=vector(np.floor(mesh.min((0,1))*10)/10)
  hi=vector(np.ceil(mesh.max((0,1))*10)/10)
  calls.append('                // '+comment+'\n                new Surface(cliff,new int[]{'+spans+'},\n                    into * Matrix.CreateScale('+vector(scale)+') *\n                    Matrix.CreateTranslation('+vector(pos)+') * back,\n                    new BoundingBox('+lo+','+hi+')).WithoutVertexTint()')
 method+=',\n'.join(calls)+'\n            };\n        }\n\n'
 src=once(src,anchor,method+anchor+'''            if (model == MineAlcove)
            {
                surfaces = AmbushAlcove(scene);
                return;
            }
''')
 (here/'Alcove.cs').write_bytes(src.encode('utf-8'))
 (here/'Ambush.diff').write_bytes(''.join(difflib.unified_diff(old.splitlines(1),src.splitlines(1),'a/'+rel,'b/'+rel)).encode('utf-8'))
 print('Alcove', hashlib.sha256(src.encode()).hexdigest().upper())
if __name__=='__main__':propose()

