"""Write a patch and an isolated helper for offline XNA transform checks."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'HouseShell(' in src
changes=src
def sub(old,new):
 global changes
 assert changes.count(old)==1,old
 changes=changes.replace(old,new)
needle='                Wall(10.45f,-27.30f,29.55f,-27.30f,-.5f,8.75f);\n'
sub(needle,needle+"""                // The original black overhead cutouts behind both doors are
                // visible when looking up from their thresholds.
                Roof(-27.76f,-27.32f,-10.18f,-9.965f,8.729f);
                Roof(-10.18f,-27.32f,3.376f,-12.874f,8.729f);
                Roof(3.376f,-27.32f,16.47f,-9.965f,8.729f);
                Roof(16.47f,-27.32f,29.56f,-9.965f,8.729f);
""")
sub('Wall(-10.18f,8.60f,-16.90f,8.60f,0,8.74f);','Wall(-10.18f,8.60f,-16.90f,8.60f,-.05f,8.74f);')
sub('Wall(-21.03f,8.60f,-27.77f,8.60f,0,8.74f);','Wall(-21.03f,8.60f,-27.77f,8.60f,-.05f,8.74f);')
method=changes[changes.index('        // The burning house has a raised central bay'):changes.index('        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave, bool inn, bool house)')]
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'HouseAwning.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'HouseMethods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))
(here/'CastleDungeonAwning.cs').write_bytes(changes.encode('utf-8'))

