from pathlib import Path
import xml.etree.ElementTree as ET
import re, json,sys,os,subprocess,shutil,struct,ctypes
D=Path(__file__).parent
R=D.parent
G=D.parents[2]
os.environ['TEMP']=os.environ['TMP']=str(D)
def h(s):
 a=b=352654597;data=s.encode('utf-16le')+b'\0'*8
 for i in range(0,len(s),4):
  a=ctypes.c_int((a*33+(a>>27))^struct.unpack_from('<I',data,2*i)[0]).value
  if len(s)-i>2:b=ctypes.c_int((b*33+(b>>27))^struct.unpack_from('<I',data,2*i+4)[0]).value
 return ctypes.c_int(a+b*1566083941).value
assert h('#ent_fairy')==-796855018 and h('#tu_text_hint_bombers')==-967865222
def loc(lang):
 t={}
 for file in (G/'Content/Languages'/lang).glob('*.xml'):
  for row in ET.parse(file).findall('.//{*}Row'):
   x=[a.text or '' for a in row.findall('.//{*}Data')]
   if len(x)>1:
    k=x[0].lower()
    if k.startswith('#fairy_') or k=='#ent_fairy' or k.startswith('#tu_text_hint_fairy'):
     assert k not in t
     t[k]=x[1]
    if h(k)==-796855018:assert k=='#ent_fairy'
 return t
en=loc('eng');ru=loc('rus')
assert ru==en
x=ET.parse(G/'Content/Levels/Dialog_Fairy.xml');texts=x.findall('.//text')
assert len(x.getroot())==12 and len(texts)==22 and all(a.get('character')=='#ent_fairy' for a in x.findall('.//message'))
keys={a.text.lower() for a in texts}|{'#ent_fairy'}
assert '#fairy_resurrect' not in keys
assert len(keys)==10
runtime=(D/'FirstPersonMod/src/RuntimeHooks.cs').read_text('utf-8-sig')
method=(D/'Hook.inc').read_text('utf-8-sig')
assert method in runtime
pairs=dict(re.findall('case "([^"]+)": return "([^"]+)";',method))
assert set(pairs)=={ru[k].strip() for k in keys}
assert all(re.fullmatch(r"[А-Яа-яЁё ,!?.\-]+",x) and len(x)<=40 for x in pairs.values())
assert 'fps_dial' in runtime and 'internal static bool DialProfile { get { return sSpellProfile == "fps_dial"; } }' in runtime
assert 'public static bool RenderActive { get { return sEnabled && sRenderActive; } }' in runtime
assert all(v in (D/'Fairy.cs').read_text('utf-8-sig') for v in [a.get('id') for a in x.getroot()])
s=json.loads((R/'r13_run/live-35556/throneP3-state.json').read_text('utf-8-sig'))
assert s['scene']['scene_name'].lower()=='sw_s7bf' and 'fairy_tip0' in str(s).lower()
(D/'lines.tsv').write_text('\n'.join('\t'.join([k,ru[k],pairs[ru[k].strip()]]) for k in sorted(keys)),encoding='utf-8-sig')
print('PASS: all 12 live dialogs, 22 text nodes, 9 distinct lines and owner title. All English in RU, no owner key collision. No mapped key, button or icon placeholders.',flush=True)
stub='''using System;
namespace Magicka.Localization {
 public enum Language { rus, eng, fra, ger }
 public class LanguageManager { public static LanguageManager Instance=new LanguageManager(); public Language CurrentLanguage; }
}
namespace MagickaFirstPerson {
 public static class RuntimeHooks {
  public static bool sEnabled,sRemapped,sRenderActive;
  public static string sSpellProfile;
  public static bool RenderActive { get { return sEnabled && sRenderActive; } }
  internal static bool DialProfile { get { return sSpellProfile == "fps_dial"; } }
'''+method+'''
  public static void Main(){
   int n=0,passed=0;
   foreach(string row in System.IO.File.ReadAllLines("lines.tsv")){
    string[] fields=row.Split('\\t');
    foreach(string profile in new string[]{"default","fps","fps_5button","fps_dial",null})
    foreach(int owner in new int[]{0,-796855018,-796855017})
    foreach(Magicka.Localization.Language lang in Enum.GetValues(typeof(Magicka.Localization.Language)))
    for(int flags=0;flags<8;flags++){
     sEnabled=(flags&1)!=0; sRemapped=(flags&2)!=0; sRenderActive=(flags&4)!=0;
     sSpellProfile=profile;
     Magicka.Localization.LanguageManager.Instance.CurrentLanguage=lang;
     bool ok=owner==-796855018&&lang==Magicka.Localization.Language.rus&&profile=="fps_dial"&&flags==7;
     if(ok)passed++;
     if(FairyCaption(fields[1],owner)!=(ok?fields[2]:fields[1]))throw new Exception(row);
     if(FairyCaption(fields[2],owner)!=fields[2])throw new Exception("custom text");
     foreach(string t in new string[]{null,"","new custom caption","Hey, stranger!","Yo, pay attention!","QERF G V LMB RMB"}){
      if(FairyCaption(t,owner)!=t)throw new Exception("unexpected replacement");
     }
     n++;
    }
   }
   Console.WriteLine("PASS: {0} caption cases, {1} intended replacements. Custom text, other profiles and languages, F8 and unavailable inputs unchanged.",n,passed);
  }
 }
}
'''
(D/'Stub.cs').write_text(stub,encoding='utf-8-sig')
cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework'
def run(*a):subprocess.run(list(a),check=True,cwd=D)
run(cc/'v2.0.50727/csc.exe','/nologo','/platform:x86','/out:Captions.exe','Stub.cs')
run(D/'Captions.exe')
for file in ['Mono.Cecil.dll','Mono.Cecil.Rocks.dll']:
 shutil.copyfile(R/'r13_run/R15p'/file,D/file)
run(cc/'v4.0.30319/csc.exe','/nologo','/platform:x86','/target:library','/reference:Mono.Cecil.dll','/reference:Mono.Cecil.Rocks.dll','/out:Candidate.dll',D/'FirstPersonMod/tools/PatchMagicka.cs')
run(cc/'v4.0.30319/csc.exe','/nologo','/platform:x86','/reference:Mono.Cecil.dll','/out:TestIL.exe','TestIL.cs')
run(D/'TestIL.exe',G/'Magicka.exe.before_firstperson_v11042')

