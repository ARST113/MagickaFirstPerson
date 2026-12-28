using System;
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
        private const string Source = "Content/Levels/WizardCastle/wc_s3.xnb";
        private const string Digest = "16C51CDAFC242F130899C353A8835CC13585528B5868C5DEA1DDD7122AF97FC8";
        private const string Classroom = "Content/Levels/WizardCastle/wc_s1.xnb";
        private const string ClassroomDigest = "68E8024872ECEC93353E63788BA239CD3F54E565DE5A3151EC34F0EDE76E3D50";
        private const string Hall = "Content/Levels/WizardCastle/wc_s2.xnb";
        private const string HallDigest = "729FC76991481D14234DBFED4984E39C4FB85C35380BB741EF443233BDE41CC8";
        private const string Hideout = "Content/Levels/MountainDale/md_s5S.xnb";
        private const string HideoutDigest = "2B8877C3AEA0A2C1D1583D455F66B28698FE016E3F868C5DDFCCC4F4F2F190CD";
        private const string Gate = "Content/Levels/Havindr/havindr_s1.xnb";
        private const string GateDigest = "0CC1FE202B7CBB954F09DEEC0F92939C7AA9C1563B834BEBC40600430489C207";
        private const string Inn = "Content/Levels/Havindr/havindr_s2.xnb";
        private const string InnDigest = "F3405642FE6F9A0AC9CAFBA3F79750BC164D3C88D7E2C3FF27A68B79FB9F83FB";
        private const string House = "Content/Levels/Havindr/havindr_s5.xnb";
        private const string HouseDigest = "A6748D782E8615F59EC341AE9C7E6472D5DA6A819D9D666A3FD1A823BA9DD9E3";
        private const string Palace = "Content/Levels/Havindr/havindr_s7BF.xnb";
        private const string PalaceDigest = "645DABF16D01431A5DF5A44382029809574F622BAFE732F1B6D04FCA5609F20F";
        private const string Square = "Content/Levels/Havindr/havindr_s3.xnb";
        private const string SquareDigest = "5277FA4FECBC93E746D612EC48D3A59F1C691D224E5F48A5EC168007529C3309";
        private const string Block = "Content/Levels/Havindr/havindr_s4.xnb";
        private const string BlockDigest = "D1FD4833DFCB410E101202A44B5BCCDC99D429AEA038670192D491D675506213";
        private const string Warlord = "Content/Levels/BattleField/bf_s4BF.xnb";
        private const string WarlordDigest = "6AED9CBDC1CA542FF7E133F6B2611582897031FFBB55CF12C0371C4676188143";
        private const string Siege = "Content/Levels/Havindr/havindr_s6.xnb";
        private const string SiegeDigest = "4328FE4D86DB5D3A753C0C70EB0F934E5C9BDE68FB5F56B59F849828601B63DC";
        internal static bool Previous(GameScene scene)
        {
            if (scene == null) return false;
            if (!scene.Indoors)
                return String.Equals(scene.Name, "havindr_s1", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(scene.Name, "havindr_s6", StringComparison.OrdinalIgnoreCase);
            return
                (String.Equals(scene.Name, "wc_s3", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "wc_s2", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "wc_s1", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "md_s5s", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "havindr_s5", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "bf_s4BF", StringComparison.OrdinalIgnoreCase));
        }

        internal static bool Matches(GameScene scene)
        {
            if (scene == null) return false;
            if (!scene.Indoors)
                return String.Equals(scene.Name, "havindr_s1", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(scene.Name, "havindr_s6", StringComparison.OrdinalIgnoreCase);
            return
                (String.Equals(scene.Name, "wc_s3", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "wc_s2", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "wc_s1", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "md_s5s", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "havindr_s5", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scene.Name, "bf_s4BF", StringComparison.OrdinalIgnoreCase));
        }

        internal static CastleDungeon Create(GameScene scene)
        {
            string root = Environment.CurrentDirectory;
            bool classroom = String.Equals(scene.Name, "wc_s1", StringComparison.OrdinalIgnoreCase);
            bool hall = String.Equals(scene.Name, "wc_s2", StringComparison.OrdinalIgnoreCase);
            bool cave = String.Equals(scene.Name, "md_s5s", StringComparison.OrdinalIgnoreCase);
            bool inn = String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase);
            bool gate = String.Equals(scene.Name, "havindr_s1", StringComparison.OrdinalIgnoreCase);
            bool house = String.Equals(scene.Name, "havindr_s5", StringComparison.OrdinalIgnoreCase);
            bool palace = String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase);
            bool square = String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase);
            bool block = String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase);
            bool warlord = String.Equals(scene.Name, "bf_s4BF", StringComparison.OrdinalIgnoreCase);
            bool siege = String.Equals(scene.Name, "havindr_s6", StringComparison.OrdinalIgnoreCase);
            string source = siege ? Siege : warlord ? Warlord : block ? Block : square ? Square : palace ? Palace : house ? House : gate ? Gate : inn ? Inn : cave ? Hideout : classroom ? Classroom : hall ? Hall : Source;
            FieldInfo field = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
            if (!Matches(scene) || field == null || !SceneEnclosureSource.Matches(root,
                scene.Content.RootDirectory, field.GetValue(scene) as string, source))
                throw new InvalidDataException("Unexpected scene model path");
            using (SHA256 hash = SHA256.Create())
            using (Stream stream = File.OpenRead(Path.Combine(root, source)))
                if (BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") !=
                    (siege ? SiegeDigest : warlord ? WarlordDigest : block ? BlockDigest : square ? SquareDigest : palace ? PalaceDigest : house ? HouseDigest : gate ? GateDigest : inn ? InnDigest : cave ? HideoutDigest : classroom ? ClassroomDigest : hall ? HallDigest : Digest))
                    throw new InvalidDataException("Unexpected scene model version");
            if (gate) return new CastleDungeon(scene);
            return new CastleDungeon(scene, classroom, hall, cave, inn, house, palace, square, block, warlord, siege);
        }

        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave, bool inn, bool house, bool palace, bool square, bool block, bool warlord, bool siege)
        {
            if (block)
            {
                surfaces = BlockShell(scene);
                return;
            }
            if (square)
            {
                surfaces = SquareShell(scene);
                return;
            }
            if (palace)
            {
                surfaces = PalaceShell(scene);
                return;
            }
            if (house)
            {
                surfaces = HouseShell(scene);
                return;
            }
            if (inn)
            {
                surfaces = InnShell(scene);
                return;
            }
            if (cave)
            {
                surfaces = MountainVault(scene);
                return;
            }
            if (siege)
            {
                surfaces = SiegeShell(scene);
                return;
            }
            if (warlord)
            {
                surfaces = new WarlordHall(scene).Build();
                return;
            }
            throw new Exception("unexpected scene");
        }
        private string SiegeShell(GameScene ignored){return "Siege";}
        private string InnShell(GameScene ignored){return "Inn";}
        private string HouseShell(GameScene ignored){return "House";}
        private string PalaceShell(GameScene ignored){return "Palace";}
        private string BlockShell(GameScene ignored){return "Block";}
        private string SquareShell(GameScene ignored){return "Square";}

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
            Check("bf_s1",false,"Levels/BattleField/bf_s1",false,"");
            Check("bf_s2",false,"Levels/BattleField/bf_s2",false,"");
            Check("bf_s3",false,"Levels/BattleField/bf_s3",false,"");
            Check("bf_s4BF",true,"Levels/BattleField/bf_s4BF",true,"Warlord");
            Check("havindr_s1",false,"Levels/Havindr/havindr_s1",true,"Gate");
            Check("havindr_s2",true,"Levels/Havindr/havindr_s2",true,"Inn");
            Check("havindr_s3",false,"Levels/Havindr/havindr_s3",true,"Square");
            Check("havindr_s4",false,"Levels/Havindr/havindr_s4",true,"Block");
            Check("havindr_s5",true,"Levels/Havindr/havindr_s5",true,"House");
            Check("havindr_s5HBF",false,"Levels/Havindr/havindr_s5HBF",false,"");
            Check("havindr_s6",false,"Levels/Havindr/havindr_s6",true,"Siege");
            Check("havindr_s7BF",true,"Levels/Havindr/havindr_s7BF",true,"Palace");
            Check("wc_s1",true,"Levels/WizardCastle/wc_s1",true,"");
            Check("wc_s2",true,"Levels/WizardCastle/wc_s2",true,"");
            Check("wc_s3",true,"Levels/WizardCastle/wc_s3",true,"");
            Check("md_s5S",true,"Levels/MountainDale/md_s5S",true,"");

            if(changes!=0)throw new Exception("Unexpected scene dispatch change");
            Console.WriteLine("OK. Original XML flags, inverted flags, case, null and BattleField/Havindr path, hash and dispatch checks.");
        }
    }
}
