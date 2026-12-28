from pathlib import Path
import difflib, hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
model='Content/Levels/Swamp/sw_s4.xnb'
digest="6419E844D6E58EB963E00953453D1E49CE381DB17465EE728FA4E78596B4B147"
def build(base):
    assert hashlib.sha256((here.parents[2]/model).read_bytes()).hexdigest().upper()==digest
    v=base
    def before(anchor,block):
        nonlocal v
        assert v.count(anchor)==1
        v=v.replace(anchor,block+anchor)
    before("        private const string SwampGallery =",f'''        private const string SwampHuts = "{model}";
        private const string SwampHutsDigest = "{digest}";
''')
    before('            new SceneLayout("sw_s6",','''            new SceneLayout("sw_s4",false,SwampHuts,SwampHutsDigest),
''')
    before("            if (model == SwampGallery)",'''            if (model == SwampHuts)
            {
                // At the locked doors an eye under the eave can see over the
                // lintel. Draw only the inward faces of the same three huts.
                surfaces = new Surface[] {
                    new Surface((BiTreeRootNode)scene.Model.Trees[10],new int[]{0,394},
                        Matrix.Identity,new BoundingBox(new Vector3(1,-1,-20),new Vector3(15,6,-9)),true).BackFaces(),
                    new Surface((BiTreeRootNode)scene.Model.Trees[11],new int[]{0,260},
                        Matrix.Identity,new BoundingBox(new Vector3(53,-1,-4),new Vector3(62,5,5)),true).BackFaces(),
                    new Surface((BiTreeRootNode)scene.Model.Trees[9],new int[]{0,394},
                        Matrix.Identity,new BoundingBox(new Vector3(70,-1,-43),new Vector3(85,6,-32)),true).BackFaces()
                };
                return;
            }
''')
    return v
if __name__=="__main__":
    base=(here.parents[2]/path).read_text(encoding="utf-8-sig")
    v=build(base)
    assert 'SwampHuts' not in base
    diff='diff --git a/'+path+' b/'+path+'\n'+''.join(difflib.unified_diff(base.splitlines(1),v.splitlines(1),'a/'+path,'b/'+path))
    (here/'Huts.diff').write_bytes(diff.encode('utf-8'))
    (here/'Proposed.cs').write_bytes(v.encode('utf-8'))
