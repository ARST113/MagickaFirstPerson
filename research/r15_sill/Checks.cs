using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MagickaFirstPerson;
class Checks {
    enum GameType { Campaign, Challenge, Versus, Mythos, StoryChallange, Any }
    class TextureCube { public bool IsDisposed; }
    class ContentStub {
        public TextureCube stock=new TextureCube();
        public string RootDirectory="Content";
        public T Load<T>(string name) {
            if (name!=NightAsset) throw new Exception("Wrong cubemap");
            return (T)(object)stock;
        }
    }
    class GameScene {
        public class LightSettings { public Vector3 AmbientColor,DiffuseColor; }
        public string Name; public bool Indoors; public object SkyMap;
        public LightSettings[] DirectionalLightSettings;
        public ContentStub Content=new ContentStub();
        private string mModelName;
        public void Set(string name,string asset,bool indoor){ Name=name; mModelName=asset; Indoors=indoor; }
    }
    enum DataChannel {None,A,B}
    static class LevelGeometryOverlay {
        internal static GameScene Room;
        internal static DataChannel Frame;
        internal static bool HasRoom(GameScene scene,DataChannel channel){return Object.ReferenceEquals(Room,scene)&&channel==Frame;}
    }
    static void Check(bool ok,string detail){if(!ok)throw new Exception(detail);}
        private const string NightAsset = "Levels/Textures/Sky/SkyCubeNight_0";
        private const string NightHash = "8DB49EA2BC7826C54F839381063A2998DFDFE157C9B36EBCCEEDF5C8B71F7369";
        private static bool StockFile(string path, string expected)
        {
            if (path.EndsWith(rejectFile)) return false;
            if (!File.Exists(path)) return false;
            using (SHA256 h = SHA256.Create())
            using (Stream stream = File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(stream)).Replace("-", "") == expected;
        }

        private static bool IsInn(GameScene scene)
        {
            return scene.Indoors && String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase) &&
                scene.DirectionalLightSettings != null && scene.DirectionalLightSettings.Length == 0;
        }

        // HasRoom requires the verified church model queued on this channel.
        private static bool IsAbbey(GameScene scene)
        {
            return scene.Indoors && String.Equals(scene.Name, "sw_s3", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsPalace(GameScene scene)
        {
            if (!scene.Indoors || !String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase))
                return false;
            GameScene.LightSettings[] lights = scene.DirectionalLightSettings;
            return lights != null && lights.Length == 1 &&
                Vector3.DistanceSquared(lights[0].AmbientColor, new Vector3(.20f,.20f,.20f)) <= .00001f &&
                Vector3.DistanceSquared(lights[0].DiffuseColor, new Vector3(.30f,.30f,.30f)) <= .00001f;
        }

        private static bool IsCavern(GameScene scene)
        {
            return scene.Indoors && String.Equals(scene.Name, "ru_s5", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTower(GameScene scene)
        {
            return scene.Indoors && (String.Equals(scene.Name, "sw_s6", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(scene.Name, "sw_s7BF", StringComparison.OrdinalIgnoreCase));
        }

        private static bool CanDrawScene(bool fps, GameScene scene, DataChannel channel, GameType mode)
        {
            if (IsTower(scene))
                return mode == GameType.Campaign && fps && scene.SkyMap == null &&
                    LevelGeometryOverlay.HasRoom(scene, channel);
            bool enclosed = scene.Indoors && !IsCavern(scene) && !((IsInn(scene) || IsPalace(scene) || IsAbbey(scene)) &&
                LevelGeometryOverlay.HasRoom(scene, channel));
            return ShouldDraw(fps, enclosed, scene.SkyMap != null);
        }

        private static bool NightStreet(GameScene scene)
        {
            if (!String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(scene.Name, "havindr_s6", StringComparison.OrdinalIgnoreCase)) return false;
            GameScene.LightSettings[] lights = scene.DirectionalLightSettings;
            return lights != null && lights.Length == 1 &&
                Vector3.DistanceSquared(lights[0].AmbientColor, new Vector3(.135f,.135f,.315f)) <= .00001f &&
                Vector3.DistanceSquared(lights[0].DiffuseColor, new Vector3(.14f,.14f,.20f)) <= .00001f;
        }

        // The three campaign maps use torchlight or very dim directional
        // lighting. Check their model files once, when the sky resource opens.
        private static bool Niflheim(GameScene scene, GameType mode)
        {
            if (mode != GameType.Campaign || scene.Indoors) return false;
            string asset, digest;
            if (String.Equals(scene.Name, "nh_s1", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s1.xnb";
                digest = "9960656D527467ED9CCEFAD2056D03300AD81E6C0EB4594E746D9FF89BD27CC2";
            }
            else if (String.Equals(scene.Name, "nh_s2", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s2.xnb";
                digest = "B97614D4C957FC30B1B0F6257DBFA636A46D1F22E169D8EBA93F79DACE0E87A6";
            }
            else if (String.Equals(scene.Name, "nh_s3BF", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s3BF.xnb";
                digest = "580C51D00D362E12D57AFA5CF84E71DDD7B0F92A14E6FDE701F27612022F4647";
            }
            else return false;
            try
            {
                string root = @"D:\SteamLibrary\steamapps\common\Magicka";
                FieldInfo model = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
                return model != null && SceneEnclosureSource.Matches(root, scene.Content.RootDirectory,
                    model.GetValue(scene) as string, asset) && StockFile(Path.Combine(root, asset), digest);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static TextureCube NightSky(GameScene scene, bool underworld)
        {
            if (!underworld && !(scene.Indoors ? IsInn(scene) || IsPalace(scene) : NightStreet(scene))) return null;
            try
            {
                string root = @"D:\SteamLibrary\steamapps\common\Magicka";
                if (!StockFile(Path.Combine(root, "Content/" + NightAsset + ".xnb"), NightHash)) return null;
                TextureCube map = scene.Content.Load<TextureCube>(NightAsset);
                return map != null && !map.IsDisposed ? map : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (Microsoft.Xna.Framework.Content.ContentLoadException) { return null; }
        }

        internal static bool ShouldDraw(bool fps, bool indoors, bool authoredSky)
        {
            return fps && !indoors && !authoredSky;
        }

        internal static Vector3 ScreenRay(float u, float v, Matrix view, Matrix projection)
        {
            Matrix inverse = Matrix.Invert(view * projection);
            Vector4 far = Vector4.Transform(new Vector4(u*2-1,1-v*2,1,1), inverse);
            Matrix world = Matrix.Invert(view);
            return Vector3.Normalize(new Vector3(far.X/far.W,far.Y/far.W,far.Z/far.W)-world.Translation);
        }


    static string rejectFile="not-a-file";
    class Owned : IDisposable {
        public static int made,disposed;
        public string label;public Owned(string label){made++;this.label=label;}
        public void Dispose(){disposed++;}
    }
    static void Profile(){
        GameScene scene=new GameScene();int positive=0, total=0;
        foreach(string row in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profiles.tsv"))) {
            string[] items=row.Split('\t');
            scene.Set(items[0],items[1],items[2]=="1");bool match=items[3]=="1";
            foreach(GameType mode in Enum.GetValues(typeof(GameType))) {
                bool answer=Niflheim(scene,mode);
                Check(answer==(mode==GameType.Campaign&&match),"scope: "+items[0]+" "+mode);
                if(answer)positive++;++total;
            }
        }
        int openings=0, tests=0;
        foreach(string row in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profiles.tsv"))) {
            string[] parts=row.Split('\t');
            scene.Set(parts[0],parts[1],parts[2]=="1");
            bool tower=parts[0]=="sw_s6" || parts[0]=="sw_s7BF";
            Check(IsTower(scene)==tower,"XML selection "+parts[0]);
            if(!tower)continue;
            LevelGeometryOverlay.Room=scene;LevelGeometryOverlay.Frame=DataChannel.A;
            foreach(GameType mode in Enum.GetValues(typeof(GameType))) {
                foreach(bool fps in new bool[]{false,true}) foreach(bool sky in new bool[]{false,true})
                foreach(DataChannel ch in Enum.GetValues(typeof(DataChannel))) {
                    scene.SkyMap=sky ? new object() : null;
                    bool actual=CanDrawScene(fps,scene,ch,mode);
                    Check(actual==(mode==GameType.Campaign && fps && ch==DataChannel.A && !sky),parts[0]+" "+mode+" channel or F8");
                    if(actual)openings++;tests++;
                }
            }
            scene.SkyMap=null;
            scene.Set(parts[0].ToUpperInvariant(),"",true);
            LevelGeometryOverlay.Room=null;
            Check(IsTower(scene)&&!CanDrawScene(true,scene,DataChannel.A,GameType.Campaign),"unverified");
            scene.Indoors=false;Check(!IsTower(scene),"outdoors");
        }
        Check(openings==2,"tower count");
        Console.WriteLine("Tower profiles {0} combinations, {1} selected",tests,openings);
        scene.Set("SW_S3","Levels/Swamp/sw_s3",true);
        Check(IsAbbey(scene)&&!CanDrawScene(true,scene,DataChannel.A,GameType.Campaign),"room required");
        LevelGeometryOverlay.Room=scene;LevelGeometryOverlay.Frame=DataChannel.A;
        Check(CanDrawScene(true,scene,DataChannel.A,GameType.Campaign),"verified church");
        Check(!CanDrawScene(true,scene,DataChannel.B,GameType.Campaign)&&!CanDrawScene(false,scene,DataChannel.A,GameType.Campaign),"channel or disabled");
        Check(NightSky(scene,false)==null&&!IsCavern(scene),"day sky");
        scene.SkyMap=new object();
        Check(!CanDrawScene(true,scene,DataChannel.A,GameType.Campaign),"original sky");
        scene.SkyMap=null;
        foreach(string other in new string[]{"sw_s2S","sw_s6X","sw_s7BFx","sw_s3_extra","havindr_s5","mi_s4"}) {
            scene.Set(other,"",true);
            Check(!IsAbbey(scene)&&!CanDrawScene(true,scene,DataChannel.A,GameType.Campaign),"other indoor "+other);
        }
        scene.Set("sw_s3","",false);Check(!IsAbbey(scene),"wrong indoor flag");
        Console.WriteLine("PASS abbey room, channel, daylight, F8, authored sky and indoor scope");
        Check(positive==3,"expected only nh_s1,nh_s2,nh_s3BF");
        foreach(string name in new string[]{"nh_s1","nh_s2","nh_s3BF"}) {
            string asset="Levels/Niflheim/"+name;
            scene.Set(name.ToUpperInvariant(),asset,false);
            Check(Niflheim(scene,GameType.Campaign),"case "+name);
            Check(NightSky(scene,true)==scene.Content.stock,"stock "+name);
            scene.Content.stock.IsDisposed=true;Check(NightSky(scene,true)==null,"disposed cube");scene.Content.stock.IsDisposed=false;
            rejectFile="SkyCubeNight_0.xnb";Check(NightSky(scene,true)==null,"missing cube");
            rejectFile=name+".xnb";Check(!Niflheim(scene,GameType.Campaign),"unknown model hash");rejectFile="not-a-file";
            scene.Indoors=true;Check(!Niflheim(scene,GameType.Campaign),"indoor");
            scene.Set(name,"Levels/Versus/vs_niflheim",false);Check(!Niflheim(scene,GameType.Campaign),"modified path");
            scene.Set(name+"_extra",asset,false);Check(!Niflheim(scene,GameType.Campaign),"subname");
        }
        scene.Set("havindr_s4","",false);
        varL(scene,new Vector3(.135f,.135f,.315f),new Vector3(.14f,.14f,.2f));
        Check(NightSky(scene,false)!=null,"Havindr night");
        scene.Set("havindr_s7BF","",true);
        varL(scene,new Vector3(.2f),new Vector3(.3f,.3f,.3f));
        Check(NightSky(scene,false)!=null,"Palace");
        scene.Set("havindr_s2","",true);
        scene.DirectionalLightSettings=new GameScene.LightSettings[0];
        Check(NightSky(scene,false)!=null,"Inn");
        scene.Set("havindr_s5","",true); Check(NightSky(scene,false)==null,"House");
        scene.Set("ru_s5","",true); Check(NightSky(scene,false)==null,"Cavern");
        Check(ShouldDraw(true,false,false)&&!ShouldDraw(false,false,false)&&!ShouldDraw(true,true,false)&&!ShouldDraw(true,false,true),"fallback gating");
        object gpu=new object();RenderResourceSlot<Owned> slot=new RenderResourceSlot<Owned>();
        foreach(string id in new string[]{"sw_s7BF","nh_s1","nh_s2","nh_s3BF","ru_s1","vs_niflheim"}) {
            GameScene s=new GameScene(); s.Set(id,"Levels/Niflheim/"+id,id=="sw_s7BF");
            for(int i=0;i<30;++i) {
                Owned item=slot.Get(s,gpu,true,delegate{return new Owned(Niflheim(s,GameType.Campaign)?"night":"old");});
                Check(item.label==(id.StartsWith("nh_")?"night":"old"),"slot "+id);
            }
            slot.Clear();
        }
        Check(Owned.made==6&&Owned.disposed==6,"transition resource ownership");
        Console.WriteLine("Passed {0} scene/mode checks. Scoped matches {1}. Tested fit, hash failure, original sky, 180 transition frames and 6 resource releases.",total,positive);
    }
    static void varL(GameScene s,Vector3 ambient,Vector3 diffuse){
        GameScene.LightSettings t=new GameScene.LightSettings();t.AmbientColor=ambient;t.DiffuseColor=diffuse;
        s.DirectionalLightSettings=new GameScene.LightSettings[]{t};
    }
    static byte[] Compile(string path,int variant) {
        string text=File.ReadAllText(path);
        string start="internal const string Shader = @\"";
        int pos=text.IndexOf(start,StringComparison.Ordinal)+start.Length;
        string code=text.Substring(pos,text.IndexOf("\";",pos,StringComparison.Ordinal)-pos);
        if(variant>0 && variant<5)code="#define HIGHLANDS_COAST 1\n"+code;
        if(variant==2)code="#define HIGHLANDS_AIRSHIP 1\n"+code;
        if(variant==3)code="#define HIGHLANDS_CLIFF 1\n"+code;
        if(variant==4)code="#define HIGHLANDS_BOSS 1\n"+code;
        if(variant==5 || variant==6)code="#define HAVINDR_NIGHT 1\n"+code;
        if(variant==6)code="#define HAVINDR_PALACE 1\n"+code;
        if(variant==7)code="#define RUINS_CAVERN 1\n"+code;
        if(variant==8)code="#define NIFLHEIM_NIGHT 1\n"+code;
        if(variant==9)code="#define SWAMP_ABBEY 1\n"+code;
        if(variant==10)code="#define SWAMP_STAIR 1\n"+code;
        if(variant==11)code="#define SWAMP_THRONE 1\n"+code;
        CompiledEffect fx=Effect.CompileEffectFromSource(code,null,null,CompilerOptions.None,TargetPlatform.Windows);
        Check(fx.Success,fx.ErrorsAndWarnings);
        return fx.GetEffectCode();
    }
    static int Main(string[] args) {
        try { Compare(args);return 0; }
        catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
    }
    // The effect compiler leaves 0..3 alignment bytes uninitialised after
    // length-prefixed ASCII labels. Only those bytes are unstable between
    // two builds of the same shader. Compare the rest of the effect exactly.
    static void ClearNamePadding(byte[] fx) {
        string[] labels={"P","Sky","SkySampler","InverseViewProjection","CameraPosition","HalfPixel","SkyCube",
            "WaveTime","WaterNormals","WaveSampler","WorldToWater","ViewForward","CliffProfile","RockMap","RockSampler"};
        foreach(string label in labels) {
            byte[] name=System.Text.Encoding.ASCII.GetBytes(label);
            for(int i=0;i+4+name.Length<fx.Length;i+=4){
                if(BitConverter.ToInt32(fx,i)!=name.Length+1 || fx[i+4+name.Length]!=0)continue;
                int j=0;while(j<name.Length && fx[i+4+j]==name[j])j++;
                if(j!=name.Length)continue;
                for(int p=i+5+j;(p&3)!=0&&p<fx.Length;p++)fx[p]=0;
            }
        }
    }
    static void Compare(string[] args) {
        Profile();
        for(int variant=0;variant<12;variant++) {
            byte[] updated=Compile(args[1],variant);
            if(variant!=10){
                byte[] original=Compile(args[0],variant);
                Check(original.Length==updated.Length,"existing branch length "+variant);
                ClearNamePadding(original);ClearNamePadding(updated);
                int changed=0,st=-1,en=-1;
                for(int i=0;i<original.Length;i++)if(original[i]!=updated[i]){changed++;if(st<0)st=i;en=i;}
                Check(changed==0,"existing branch bytecode "+variant+", "+changed+" bytes differ from "+st+" to "+en);
            }
            else {
                string fx=System.Text.Encoding.ASCII.GetString(updated);
                foreach(string key in new string[]{"SkyCube","InverseViewProjection","CameraPosition","HalfPixel"})Check(fx.Contains(key),"Missing "+key);
                Check(!fx.Contains("RockMap")&&!fx.Contains("WaterNormals"),"Unneeded textures");
            }
            Console.WriteLine("XNA 3.1 ps_3_0, branch {0}, bytes={1} {2}",variant,updated.Length,variant!=10?"unchanged outside label padding":"new sill depth");
        }
    }
}
