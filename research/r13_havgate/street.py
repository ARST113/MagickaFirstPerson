from pathlib import Path
import difflib
work=Path(__file__).resolve().parent
src=work/'gate.cs'
src0=src.read_text(encoding='utf-8')
old="""            int[] bay = {2331,519};
            surfaces = new Surface[] {"""
new="""            int[] bay = {2331,519};
            // 9.85 m along the authored road; lower the join by 6 cm.
            Matrix street = Matrix.CreateTranslation(7.654888f,-.06f,-6.198806f);
            BoundingBox streetBounds = new BoundingBox(new Vector3(23,-2,-142),new Vector3(80,-1,-95));
            BoundingBox block = new BoundingBox(new Vector3(40,-3,-139),new Vector3(71,13,-90));
            surfaces = new Surface[] {
                new Surface((BiTreeRootNode)scene.Model.Trees[32],new int[]{0,2,56,2,90,2,123,2},street,streetBounds,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[33],new int[]{28,2,56,2,68,2,110,2},street,streetBounds,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[28],new int[]{0,2,13,2,27,2,41,2,82,2},street,streetBounds,true),
                // Stagger the existing timber fronts behind the original formation.
                new Surface((BiTreeRootNode)scene.Model.Trees[20],new int[]{0,1244},
                    Matrix.CreateRotationY(MathHelper.ToRadians(49f)) * Matrix.CreateTranslation(77.171515f,-.25f,-69.47847f),block,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[21],new int[]{0,1177},
                    Matrix.CreateRotationY(MathHelper.ToRadians(59f)) * Matrix.CreateTranslation(109.597123f,-.60f,-59.888393f),block,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[23],new int[]{0,917},
                    Matrix.CreateRotationY(MathHelper.ToRadians(49f)) * Matrix.CreateTranslation(80.510997f,-.35f,-42.393735f),block,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[25],new int[]{0,1244},
                    Matrix.CreateRotationY(MathHelper.ToRadians(-16f)) * Matrix.CreateTranslation(-18.43291f,-.25f,-34.582315f),block,true),"""
assert src0.count(old)==1
text=src0.replace(old,new)
(work/'street.cs').write_bytes(text.encode())
(work/'Street.diff').write_bytes(''.join(difflib.unified_diff(src0.splitlines(True),text.splitlines(True),'a/src/CastleDungeon.cs','b/src/CastleDungeon.cs')).encode())

