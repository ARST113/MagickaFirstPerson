from pathlib import Path
import difflib,subprocess
D=Path(__file__).parent
R=D.parent
path='FirstPersonMod/src/CastleDungeon.cs'
def source(version):return (R/f'r13_run/R15{version}-sources/CastleDungeon.cs').read_text('utf-8-sig')
def method(s):
 a=s.index('            internal static int TintNiches(')
 return s[a:s.index('            internal bool PrepareNiches(',a)]
assert 'TintNiches(' not in source('q')
before=source('x')
assert method(before)==method(source('v'))
s=before.replace('''                    float shade = .24f - .038f * data[i+1];
                    if (!(shade > .11f && shade < .25f) || data[i+11] != 0f) return 0;''','''                    // Even with the lanterns, the rear stone only receives
                    // dim spill light. Avoid multiplying that down to black.
                    float shade = .94f - .080f * data[i+1];
                    if (!(shade > .68f && shade < .96f) || data[i+11] != 0f) return 0;''')
assert before!=s
dest=D/path
dest.parent.mkdir(exist_ok=True,parents=True)
dest.write_bytes((R/'r13_run/R15x-sources/CastleDungeon.cs').read_bytes())
(D/'CityLit.diff').write_text(''.join(difflib.unified_diff(before.splitlines(True),s.splitlines(True),'a/'+path,'b/'+path)),encoding='utf-8',newline='\n')
subprocess.run(['git','apply','--whitespace=error-all','CityLit.diff'],check=True,cwd=D)
assert dest.read_text('utf-8-sig')==s
(D/'NicheHarness.cs').write_text('using System; class NicheHarness {\n'+method(before).replace('TintNiches','Former')+method(s)+(D/'NicheHarness.inc').read_text('utf-8-sig')+'\n}',encoding='utf-8')

