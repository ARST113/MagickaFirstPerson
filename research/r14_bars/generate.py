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
 base=here/('Base'+f.name)
 if not base.exists():base.write_bytes(f.read_bytes())
 src=base.read_text(encoding="utf-8-sig")
 changes=(here/('Prefix'+f.name)).read_text().rstrip()+'\n\n'
 if rel.startswith('src/'):
  new=before(src,'        private static volatile bool sGripped, sChantingMagick;',changes)
 else:
  new=before(src,'    private static void InstallLocalWorldHud(',changes)
  new=before(new,'                InstallDamageCue(original,mod);','                InstallWorldIndicators(original,mod);\n')
  new=before(new,'                VerifyAim(verified,"Magicka.GameLogic.UI.IconRenderer","Update",2,"HideLocalWorldHud",1);',
     '                VerifyAim(verified,WorldBars,"Draw",1,"VisibleWorldIndicators",1);\n'
     '                VerifyAim(verified,WorldNumbers,"Draw",1,"VisibleWorldIndicators",1);\n')
 path='FirstPersonMod/'+rel
 patch+='diff --git a/'+path+' b/'+path+'\n'
 patch+=''.join(difflib.unified_diff(src.splitlines(1),new.splitlines(1),'a/'+path,'b/'+path,n=2))
 (here/('Candidate'+f.name)).write_bytes(new.encode())
 print('Baseline',f.name,hashlib.sha256(base.read_bytes()).hexdigest().upper())
(here/'Indicators.diff').write_bytes(patch.encode())

