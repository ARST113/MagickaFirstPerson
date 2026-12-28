"""Only generate the proposed wc_s1 patch here. Do not write to the mod source directory."""
from pathlib import Path
import difflib
here=Path(__file__).resolve().parent
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/path).read_text(encoding="utf-8-sig")
annex=(here/'Annex.inc').read_text(encoding='utf-8-sig').rstrip()+'\n\n'
roof=src[src.index('        private static Matrix Roof('):src.index('        private static Surface Riser(')]
marker='            if (classroom)\n'
block=src[src.index(marker):]
first=block.index('                surfaces = new Surface[] {')
stop=block.index('                };\n                return;',first)
old=block[first:stop+18]
new=old.replace('surfaces = new Surface[] {','System.Collections.Generic.List<Surface> lecture = new System.Collections.Generic.List<Surface>();\n                lecture.AddRange(new Surface[] {')
new=new[:-2]+'''}); 
                AddLectureAnnex(scene,marble,floor,lecture);
                surfaces = lecture.ToArray();'''.replace('); ',');')
assert src.count(roof)==1 and src.count(old)==1 and old.endswith('};')
changed=src.replace(roof,roof+annex).replace(old,new)
diff=''.join(difflib.unified_diff(src.splitlines(True),changed.splitlines(True),'a/'+path,'b/'+path))
(here/'LectureAnnex.diff').write_bytes(diff.encode('utf-8'))
header="""using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;

namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
"""
(here/'Methods.cs').write_bytes((header+roof+annex+'    }\n}\n').encode('utf-8'))

