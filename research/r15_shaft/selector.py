"""Exercise the merged selector and surface transforms without starting Magicka."""
import xml.etree.ElementTree as ET
import sys
from pathlib import Path
here=Path(__file__).parent.resolve()
mod=here.parents[1]
src=(here/'Rails.cs' if '--candidate' in sys.argv else here/'Base.cs').read_text(encoding="utf-8-sig")
registry='private sealed class SceneLayout' in src
deck='ScaffoldDigest' in src
def between(text,start,end):
 a=text.index(start)
 return text[a:text.index(end,a+len(start))]
fixture=(here.parent/'r13_havwalls/CombinedTest.cs').read_text(encoding='utf-8-sig')
fixture=fixture[:fixture.index('        public static void Main()')]
fixture='using System.IO; using System.Reflection; using System.Security.Cryptography; using Magicka.Levels;\n'+fixture
fixture=fixture.replace('        public class ModelStub','''        public string Name;
        public bool Indoors;
        private string mModelName;
        public class ContentInfo{public string RootDirectory="Content";}
        public ContentInfo Content = new ContentInfo();
        public void Set(string name,string path,bool indoor){Name=name;mModelName=path;Indoors=indoor;}
        public class ModelStub''')
fixture+=between(src,'        private const string Source =','        private static readonly int[] Wall')
fixture+=between(src,'        // Keep the XML name distinct' if registry else '        internal static bool Matches(GameScene scene)','        // Only the hash-checked havindr_s1').replace('AppDomain.CurrentDomain.BaseDirectory','Environment.CurrentDirectory')
fixture+='        private readonly Surface[] surfaces;\n'
fixture+=between(src,'        private CastleDungeon(GameScene scene)\n','\n        }')+'\n        }\n'
fixture+=between(src,'        private static Surface[] GardenWall(' if 'GardenDigest' in src else '        private static void InnWall(',('            if (model == Hall)' if registry else '            if (hall)')+'\n            {\n                BiTreeRootNode wood')
fixture=fixture[:fixture.index('        // Only the three copies in the hidden Thunders chamber')] + fixture[fixture.index('        private CastleDungeon(GameScene scene, string model)'):]
fixture=fixture.replace('                alcoveOwner = scene;','').replace('                PrepareAlcove(scene);','').replace('                PrepareTunnel(scene);','').replace('                PrepareMineTint(scene,true);','').replace('                PrepareMineTint(scene,false);','')
# WizardCastle and MountainDale are checked for selection and content hash only.
# Their geometry has a different loader and is not included in this capture.
fixture+="""
            surfaces = new Surface[0];
        }
        private static Surface[] MountainVault(GameScene scene) {return new Surface[0];}
        private static void Check(string name,string path,bool indoor,bool enabled,bool emit){
            GameScene s = new GameScene();
            s.Set(name.ToUpperInvariant(),path,indoor);
            if(Matches(s)!=enabled) throw new Exception("Wrong selector for "+name);
            s.Indoors=!indoor;
            if(Matches(s)) throw new Exception("Wrong indoor flag for "+name);
            s.Set(name,path,indoor);
            try {
                if(emit)Console.WriteLine("scene="+name);
                var room=Create(s);
                if(!enabled || (emit && room.surfaces.Length==0))throw new Exception("Unexpected geometry "+name);
            } catch(InvalidDataException) {if(enabled)throw;}
            if(enabled) {
                try {s.Set(name,path+"-bad",indoor);Create(s);throw new Exception("Wrong model accepted");}
                catch(InvalidDataException) {}
            }
        }
        public static void Main(){
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            if(Matches(null))throw new Exception("Null matched");
"""
base=mod.parent/'Content/Levels'
files=[]
for loc in ('Havindr','BattleField','EndOfWorld','Mines','Swamp','Niflheim','Ruins'):files+=sorted((base/loc).glob('*.xml'))
files+=sorted((base/'EndOfWorld').glob('ew2*.xml'))
files+=sorted((base/'WizardCastle').glob('wc_s[1234].xml'))+sorted((base/'WizardCastle').glob('wc2_s?.xml'))+[base/'MountainDale/md_s5S.xml']
positive={'wc_s1','wc_s2','wc_s3','md_s5s','bf_s4bf','havindr_s1','havindr_s2','havindr_s3','havindr_s4','havindr_s5','havindr_s6','havindr_s7bf'}
if deck: positive.add('ew_s4')
if 'GardenDigest' in src:positive.update(('wc_s4','wc2_s1'))
if 'MineDriftDigest' in src:positive.update(('mi_s2','mi_s3','mi_s4','mi_s5bf'))
if 'MineAlcoveDigest' in src:positive.add('mi_s1')
if 'SwampCryptDigest' in src:positive.update(('sw_s2s','sw_s3','sw_s6','sw_s7bf'))
if 'StrongholdDigest' in src:positive.add('bf_s3')
if 'RuinsTiersDigest' in src:positive.update(('ru_s2','ru_s3','ru_s3s','ru_s4','ru_s4s','ru_s6bf'))
if 'RuneGateDigest' in src:positive.add('ru_s1')
seen=set()
for path in files:
 xml=ET.parse(path).getroot()
 n=path.stem
 m=(path.parent/xml.findtext('model')).relative_to(base.parent).as_posix()
 yes=n.lower() in positive
 if yes:seen.add(n.lower())
 emit=yes and n.lower().startswith(('havindr_','bf_','ew_','mi_','sw_','ru_','wc_s4','wc2_s1'))
 fixture+='            Check("'+n+'","'+m+'",'+xml.findtext('Indoor',xml.findtext('indoor','false')).lower()+','+str(yes).lower()+','+str(emit).lower()+');\n'
assert seen==positive
fixture+='        }\n#endif\n    }\n}\n'
(here/'SceneTest.cs').write_text(fixture,encoding='utf-8-sig')
print(len(files),'scene XMLs,',len(positive),'positive selectors, including mixed-case and invalid model checks')

