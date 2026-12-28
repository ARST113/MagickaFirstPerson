from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
mod=here.parents[1]
def before(text,token,addition):
 assert text.count(token)==1,token
 return text.replace(token,addition+token)
patch=''
for rel in ['src/RuntimeHooks.cs','tools/PatchMagicka.cs']:
 f=mod/rel
 base=here.parent/'r13_run/R14i-sources'/f.name
 src=base.read_text(encoding="utf-8-sig")
 changes=(here/('Prefix'+f.name)).read_text().rstrip()+'\n\n'
 if rel.startswith('src/'):
  new=before(src,'        // Native bars and floating numbers project their anchors',changes)
  test=before(new,changes,'        public static bool LayeredSpells, SecondSpellLayer; // standalone test inputs\n')
  (here/'TestRuntimeHooks.cs').write_bytes(test.encode())
 else:
  new=before(src,'    private const string WorldBars = ',changes)
  new=before(new,'                InstallWorldIndicators(original,mod);','                InstallElementKeys(original,mod);\n')
  new=before(new,'                VerifyAim(verified,WorldBars,"Draw",1,"VisibleWorldIndicators",1);',
     '                VerifyAim(verified,ElementHud,"Draw",1,"ShowUpperElementKeys",1);\n'
     '                VerifyAim(verified,ElementHud,"DrawIcon",4,"ElementKeyColor",1);\n')
 path='FirstPersonMod/'+rel
 patch+='diff --git a/'+path+' b/'+path+'\n'
 patch+=''.join(difflib.unified_diff(src.splitlines(1),new.splitlines(1),'a/'+path,'b/'+path,n=2))
 (here/('Candidate'+f.name)).write_bytes(new.encode())
 print('Baseline',f.name,hashlib.sha256(base.read_bytes()).hexdigest().upper())
(here/'LayerHud.diff').write_bytes(patch.encode())

