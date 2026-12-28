"""Isolate the production scene selector, content check and constructor branches."""
from pathlib import Path
import xml.etree.ElementTree as ET
here=Path(__file__).parent.resolve()
mod=here.parents[1]
src=(here/'CastleDungeon.cs').read_text(encoding="utf-8-sig")
old=(here.parent/'r13_run/R13o-sources/CastleDungeon.cs').read_text(encoding='utf-8-sig')
def region(text,begin,end):
 a=text.index(begin)
 return text[a:text.index(end,a+len(begin))]
constants=region(src,'        private const string Source =','        private static readonly int[] Wall')
matches=region(src,'        internal static bool Matches(GameScene scene)','        internal static CastleDungeon Create(')
prior=region(old,'        internal static bool Matches(GameScene scene)','        internal static CastleDungeon Create(').replace('bool Matches(','bool Previous(')
create=region(src,'        internal static CastleDungeon Create(GameScene scene)','        // Only the hash-checked havindr_s1')
# The harness runs in the research folder. Set only its root to the offline game directory.
create=create.replace('AppDomain.CurrentDomain.BaseDirectory','Environment.CurrentDirectory')
dispatch=region(src,'        private CastleDungeon(GameScene scene, bool classroom','            if (cave)')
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
names={'havindr_s1':'Gate','havindr_s2':'Inn','havindr_s3':'Square','havindr_s4':'Block','havindr_s5':'House','havindr_s7BF':'Palace'}
files=sorted((mod.parent/'Content/Levels/Havindr').glob('*.xml'))+sorted((mod.parent/'Content/Levels/WizardCastle').glob('wc_s[123].xml'))+[mod.parent/'Content/Levels/MountainDale/md_s5S.xml']
for f in files:
 xml=ET.parse(f).getroot()
 name=xml.findtext('model')
 indoor=xml.findtext('Indoor','false').lower()
 enabled=name in names or f.parent.name!='Havindr'
 path=f.relative_to(mod.parent/'Content').with_suffix('').as_posix()
 sample+='            Check("'+name+'",'+indoor+',"'+path+'",'+str(enabled).lower()+',"'+names.get(name,'')+'");\n'
sample+="""
            if(changes!=2)throw new Exception("Unexpected R13o changes");
            Console.WriteLine("OK. Original XML flags, inverted flags, case, null and all six Havindr path, hash and dispatch checks.");
        }
    }
}
"""
(here/'Dispatch.cs').write_text(sample,encoding='utf-8')

