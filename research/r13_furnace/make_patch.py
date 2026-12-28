"""Dry diff only. Compile the inserted surfaces against the same source transforms.""" 
from pathlib import Path
import difflib,re
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'AddLectureAnnex(scene' in src
decl='        private static readonly int[] FurnaceSide = {244,4,550,2};\n'
assert 'int[] FurnaceSide' not in src
needle='        private static readonly int[] StorePost = '
comment="""                // Room 6. Only close the blank side of the furnace corridor.
                // The three furnace mouths on the other side must stay open.
"""
replacement="""                // Room 6. Leave all three furnace mouths open. Root 20
                // has two black reveals at the ends of the grated floor.
                // Mirror the opposite side up to the edge of each opening.
                BackFace(wall,FurnaceSide,-75.26184f,-17.10993f,-72.038f,-35.824f,1.318f),
                BackFace(wall,FurnaceSide,-75.26184f,-17.10993f,-72.038f,-17.11f,1.318f),
                // Extend the lip of the first jamb by 27 mm to meet its side.
                // Keep its own UVs and the full-height stone courses.
                new Surface(wall,new int[]{276,2,280,2,522,2},Local *
                    Matrix.CreateTranslation(72.01343f,0,0) *
                    Matrix.CreateScale(1.022f,1,1) *
                    Matrix.CreateTranslation(-72.041f,0,.022f) * World,
                    new BoundingBox(new Vector3(-26.8f,-.1f,-75.5f),new Vector3(-25.5f,5.1f,-74.2f))),
                // The final reveal also has a black face towards the grate.
                // Reflect the jamb at V=-20.728 onto that return.
                new Surface(wall,new int[]{292,2,300,2,532,2},Local *
                    Matrix.CreateTranslation(72.01343f,0,20.72814f) *
                    Matrix.CreateScale(1.022f,1,-1) *
                    Matrix.CreateTranslation(-72.041f,0,-17.135f) * World,
                    new BoundingBox(new Vector3(-39,-.1f,-63.2f),new Vector3(-37.7f,5.1f,-61.9f))),
"""
assert src.count(needle)==1 and src.count(comment)==1
changed=src.replace(needle,decl+needle).replace(comment,replacement)
diff=''.join(difflib.unified_diff(src.splitlines(True),changed.splitlines(True),'a/'+path,'b/'+path))
(here/'Furnace.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
helpers=src[src.index('        private static Surface BackFace('):src.index('        private static Surface TunnelSide(')]
method="""        private static Surface[] ReadFurnaceSide(BiTreeRootNode wall) {
            return new Surface[]{
"""
(here/'Methods.cs').write_bytes((header+decl+helpers+method+replacement+'            };\n        }\n    }\n}\n').encode('utf-8'))

