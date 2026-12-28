"""Generate a candidate diff under research and exercise the real scene selector."""
from pathlib import Path
import xml.etree.ElementTree as ET
import difflib,hashlib
here=Path(__file__).parent.resolve()
mod=here.parents[1]
src=(mod/'src/CastleDungeon.cs').read_text(encoding="utf-8-sig")
old=src
body=(here/'WarlordHall.cs').read_text(encoding='ascii').rstrip()+'\n\n'
def apply_once(a,b):
 global src
 assert src.count(a)==1,a
 src=src.replace(a,b)
if 'class WarlordHall' not in src:
 anchor='        private static readonly int[] Wall = '
 apply_once(anchor,'        private const string Warlord = "Content/Levels/BattleField/bf_s4BF.xnb";\n        private const string WarlordDigest = "6AED9CBDC1CA542FF7E133F6B2611582897031FFBB55CF12C0371C4676188143";\n'+anchor)
 anchor='                 String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase));'
 apply_once(anchor,anchor[:-2]+' ||\n                 String.Equals(scene.Name, "bf_s4BF", StringComparison.OrdinalIgnoreCase));')
 apply_once('            string source = block ?', '            bool warlord = String.Equals(scene.Name, "bf_s4BF", StringComparison.OrdinalIgnoreCase);\n            string source = warlord ? Warlord : block ?')
 apply_once('(block ? BlockDigest :','(warlord ? WarlordDigest : block ? BlockDigest :')
 apply_once('palace, square, block);','palace, square, block, warlord);')
 anchor='        private CastleDungeon(GameScene scene, bool classroom'
 apply_once(anchor,body+anchor)
 apply_once('bool square, bool block)','bool square, bool block, bool warlord)')
 anchor='            if (hall)\n            {\n                BiTreeRootNode wood'
 apply_once(anchor,'            if (warlord)\n            {\n                surfaces = new WarlordHall(scene).Build();\n                return;\n            }\n'+anchor)
 target='FirstPersonMod/src/CastleDungeon.cs'
 patch=''.join(difflib.unified_diff(old.splitlines(1),src.splitlines(1),'a/'+target,'b/'+target))
 (here/'Warlord.diff').write_bytes(patch.encode('utf-8'))
 print('Candidate against CastleDungeon.cs SHA-256',hashlib.sha256((mod/'src/CastleDungeon.cs').read_bytes()).hexdigest().upper())
else:
 assert body in src,'Candidate hall differs from integrated source.'
 print('Checking the already merged room')
def region(text,begin,end):
 a=text.index(begin)
 return text[a:text.index(end,a+len(begin))]
constants=region(src,'        private const string Source =','        private static readonly int[] Wall')
matches=region(src,'        internal static bool Matches(GameScene scene)','        internal static CastleDungeon Create(')
prior=region(old,'        internal static bool Matches(GameScene scene)','        internal static CastleDungeon Create(').replace('bool Matches(','bool Previous(')
create=region(src,'        internal static CastleDungeon Create(GameScene scene)','        // Only the hash-checked havindr_s1')
# The harness runs in the research folder. Set only its root to the offline game directory.
create=create.replace('AppDomain.CurrentDomain.BaseDirectory','Environment.CurrentDirectory')
dispatch=region(src,'        private CastleDungeon(GameScene scene, bool classroom','            if (hall)')
shells=['Inn','House','Palace','Block','Square']
sample="""using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
namespace MagickaFirstPerson {
    internal class GameScene {
        internal string Name;
        internal bool Indoors;
        private string mModelName;
        internal class ContentRoot {internal string RootDirectory="Content";}
        internal ContentRoot Content = new ContentRoot();
        public GameScene(string name,bool indoor,string path){Name=name;Indoors=indoor;mModelName=path;}
    }
    internal class CastleDungeon {
        string surfaces;
        private string MountainVault(GameScene scene){return "Cave";}
        class WarlordHall {public WarlordHall(GameScene scene){} public string Build(){return "Warlord";}}
        private CastleDungeon(GameScene scene){surfaces="Gate";}
"""
sample+=constants+prior+matches+create+dispatch+'            throw new Exception("unexpected scene");\n        }\n'
for key in shells:
 sample+='        private string '+key+'Shell(GameScene ignored){return "'+key+'";}\n'
sample+="""
        static int changes;
        static void Check(string name,bool indoor,string path,bool expected,string kind){
            GameScene s=new GameScene(name,indoor,path);
            bool was=Previous(s),now=Matches(s);
            if(now!=expected)throw new Exception("wrong switch for "+name);
            if(was!=now){changes++;Console.WriteLine("Fixed {0} indoor={1} {2}->{3}",name,indoor,was,now);}
            s.Indoors=!indoor;
            if(Matches(s))throw new Exception("wrong Indoor accepted for "+name);
            s.Indoors=indoor;
            s.Name=name.ToUpperInvariant();
            if(Matches(s)!=expected)throw new Exception("case mismatch for "+name);
            if(kind!=""){
                CastleDungeon b=Create(s);
                if (b.surfaces!=kind)throw new Exception(name+" wrong constructor");
                try{Create(new GameScene(name,indoor,path+"-bad"));throw new Exception("bad asset accepted");}
                catch(InvalidDataException){}
                Console.WriteLine("OK {0} {1}",name,b.surfaces);
            }
        }
        public static void Main(){
            if(Matches(null))throw new Exception("null scene");
"""
names={'bf_s4BF':'Warlord','havindr_s1':'Gate','havindr_s2':'Inn','havindr_s3':'Square','havindr_s4':'Block','havindr_s5':'House','havindr_s7BF':'Palace'}
files=sorted((mod.parent/'Content/Levels/BattleField').glob('*.xml'))+sorted((mod.parent/'Content/Levels/Havindr').glob('*.xml'))+sorted((mod.parent/'Content/Levels/WizardCastle').glob('wc_s[123].xml'))+[mod.parent/'Content/Levels/MountainDale/md_s5S.xml']
for f in files:
 xml=ET.parse(f).getroot()
 name=xml.findtext('model')
 indoor=xml.findtext('Indoor','false').lower()
 enabled=name in names or f.parent.name not in ('Havindr','BattleField')
 path=f.relative_to(mod.parent/'Content').with_suffix('').as_posix()
 sample+='            Check("'+name+'",'+indoor+',"'+path+'",'+str(enabled).lower()+',"'+names.get(name,'')+'");\n'
sample+="""
            if(changes!=EXPECTED)throw new Exception("Unexpected scene dispatch change");
            Console.WriteLine("OK. Original XML flags, inverted flags, case, null and BattleField/Havindr path, hash and dispatch checks.");
        }
    }
}
"""
(here/'Dispatch.cs').write_text(sample.replace("EXPECTED",str(int(old!=src))),encoding='utf-8')



