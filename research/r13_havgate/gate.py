from pathlib import Path
import difflib,hashlib
work=Path(__file__).resolve().parent
src=work.parents[1]/'src/CastleDungeon.cs'
xnb=work.parents[2]/'Content/Levels/Havindr/havindr_s1.xnb'
digest=hashlib.sha256(xnb.read_bytes()).hexdigest().upper()
assert digest=='0CC1FE202B7CBB954F09DEEC0F92939C7AA9C1563B834BEBC40600430489C207'
text=original=src.read_text(encoding='utf-8')
def edit(a,b):
 global text
 assert text.count(a)==1,a
 text=text.replace(a,b)
edit('        private const string Inn = ','''        private const string Gate = "Content/Levels/Havindr/havindr_s1.xnb";
        private const string GateDigest = "'''+digest+'''";
        private const string Inn = ''')
edit('            return scene != null && scene.Indoors &&','''            if (scene != null && !scene.Indoors &&
                String.Equals(scene.Name, "havindr_s1", StringComparison.OrdinalIgnoreCase)) return true;
            return scene != null && scene.Indoors &&''')
edit('            string source = inn ? Inn :','''            bool gate = String.Equals(scene.Name, "havindr_s1", StringComparison.OrdinalIgnoreCase);
            string source = gate ? Gate : inn ? Inn :''')
edit('(inn ? InnDigest :','(gate ? GateDigest : inn ? InnDigest :')
edit('            return new CastleDungeon(scene, classroom, hall, cave, inn);','''            if (gate) return new CastleDungeon(scene);
            return new CastleDungeon(scene, classroom, hall, cave, inn);
        }

        // Only the hash-checked havindr_s1 model reaches this constructor. Node 35
        // extends 14.44 m past the palisade. Repeat the last 15 m bay of 71,
        // then turn the same two-sided section across the far end of the lane.
        private CastleDungeon(GameScene scene)
        {
            BiTreeRootNode timber = (BiTreeRootNode)scene.Model.Trees[71];
            int[] bay = {2331,519};
            surfaces = new Surface[] {
                new Surface(timber,bay,Matrix.CreateTranslation(14.772116f,0,2.604723f),
                    new BoundingBox(new Vector3(44,-2,-42),new Vector3(61,14,-35)),true),
                new Surface(timber,bay,Matrix.CreateRotationY(MathHelper.PiOver2) *
                    Matrix.CreateTranslation(85.73842f,0,-10.57230f),
                    new BoundingBox(new Vector3(41,-2,-57),new Vector3(48,14,-40)),true)
            };''')
edit('            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box)\n','''            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box)
                : this(source,spans,transform,box,false) { }

            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box, bool nativeLight)
''')
edit('                material.WorldTransform = transform;','''                material.WorldTransform = transform;
                if (nativeLight) return;''')
def diff(old,new):
 return ''.join(difflib.unified_diff(old.splitlines(True),new.splitlines(True),'a/src/CastleDungeon.cs','b/src/CastleDungeon.cs'))
(work/'Gate.diff').write_bytes(diff(original,text).encode())
(work/'gate.cs').write_bytes(text.encode())

