"""Write a patch and an isolated helper for offline XNA transform checks."""
from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'SquareShell(' in src
changes=src
def sub(old,new):
 global changes
 assert changes.count(old)==1,old
 changes=changes.replace(old,new)
sub('// Four houses on the riverfront share the same missing rear elevation.',
    '// Houses on the riverfront and behind the market share a missing rear elevation.')
sub("""            Matrix local = Matrix.CreateRotationY(MathHelper.ToRadians(-30f));
            Matrix place = Matrix.CreateTranslation(x,y,z) * Matrix.CreateRotationY(MathHelper.ToRadians(yaw));""",
    """            SquareHouse(pieces,house,Matrix.CreateTranslation(x,y,z) *
                Matrix.CreateRotationY(MathHelper.ToRadians(yaw)));
        }

        private static void SquareHouse(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode house, Matrix place)
        {
            Matrix local = Matrix.CreateRotationY(MathHelper.ToRadians(-30f));""")
sub('new Vector3(6.43f,4.65f,3.85f);','new Vector3(6.43f,4.95f,3.85f);')
needle='            BiTreeRootNode house = (BiTreeRootNode)scene.Model.Trees[27];\n'
sub(needle,needle+"""            // From the hidden stair one sees two open rear bays in line.
            // Node 33 is handed the other way and its eaves are shallower.
            Matrix foot = Matrix.CreateTranslation(-111.89381f,1.43732f,68.6804f);
            SquareHouse(pieces,house,foot * Matrix.CreateScale(-1,1,.95f) *
                Matrix.CreateTranslation(164.82129f,-1.29546f,-154.18445f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(9.0164f)));
            // Node 13 is 0.69 m taller. Keep its front door and fire exposed.
            SquareHouse(pieces,house,foot * Matrix.CreateScale(1,1.077f,1) *
                Matrix.CreateTranslation(156.92755f,-1.32189f,-150.75252f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(6.2102f)));
""")
method=changes[changes.index('        // Houses on the riverfront'):changes.index('        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave, bool inn, bool house, bool palace, bool square)')]
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'SquareMarket.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'MarketMethods.cs').write_bytes((header+method+'    }\n}\n').encode('utf-8'))
(here/'CastleDungeonMarket.cs').write_bytes(changes.encode('utf-8'))

