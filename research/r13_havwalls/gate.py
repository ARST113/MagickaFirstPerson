from pathlib import Path
import difflib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parent/'r13_run/R13o-sources/CastleDungeon.cs').read_text(encoding="utf-8-sig")
old="""            if (scene != null && !scene.Indoors &&
                String.Equals(scene.Name, "havindr_s1", StringComparison.OrdinalIgnoreCase)) return true;
            return scene != null && scene.Indoors &&
"""
new="""            if (scene == null) return false;
            if (!scene.Indoors)
                return String.Equals(scene.Name, "havindr_s1", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase);
            return
"""
tail="""                 String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase));"""
assert src.count(old)==1 and src.count(tail)==1
changes=src.replace(old,new).replace(tail,'                 String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase));')
diff=''.join(difflib.unified_diff(src.splitlines(True),changes.splitlines(True),'a/'+path,'b/'+path))
(here/'GateOutdoor.diff').write_bytes(diff.encode('utf-8'))
(here/'CastleDungeonGateOutdoor.cs').write_bytes(changes.encode('utf-8'))

