// Standalone API compilation, fixture checks and XNA shader inspection.
// No game code is executed and no graphics device is created.
using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MagickaFirstPerson;
#if API
using Magicka.Levels;
using PolygonHead;
using PolygonHead.Effects;
#endif
internal static class CheckCavern {
    /*PROFILES*/
    /*SHOULD_DRAW*/
#if API
    static bool StockFile(string name, string hash) { return false; }
    static class LevelGeometryOverlay {
        internal static bool HasRoom(GameScene scene, DataChannel channel) {return false;}
    }
#else
    class Texture2D { public bool IsDisposed; }
    class LavaEffect { public bool IsDisposed; public Texture2D RockTexture = new Texture2D(); }
    class Liquid {
        protected object effect;
        public object Parent;
    }
    class Lava : Liquid { public Lava(object mat) { effect=mat; } }
    class Model { public Liquid[] Waters; }
    class AssetSource { public string RootDirectory="Content"; }
    class GameScene {
        public bool Indoors;
        public string Name;
        public object SkyMap;
        public struct LightSettings {public Vector3 AmbientColor,DiffuseColor;}
        public LightSettings[] DirectionalLightSettings;
        public Model LevelModel = new Model();
        public AssetSource Content = new AssetSource();
        private string mModelName;
        public void SetModel(string name){mModelName=name;}
        public string ReadModel(){return mModelName;}
    }
    enum DataChannel { A, B }
    static class LevelGeometryOverlay {
        internal static bool HasRoom(GameScene scene, DataChannel channel) {return channel==DataChannel.B;}
    }
    static bool allow=true;
    static bool StockFile(string name, string hash) {
        return allow&&name.EndsWith("Content/Levels/Ruins/ru_s5.xnb")&&hash=="2A5B6561DDD33CA70F8937FD6E161E2090E8D55C4FED3A8EBF2E8843B0CE9AC0";
    }
    static void Check(bool ok,string detail){if(!ok)throw new Exception(detail);}
    static void Profile() {
        GameScene scene=new GameScene();
        scene.Indoors=true;
        scene.Name="RU_S5";
        scene.SetModel("Levels/Ruins/ru_s5");
        LavaEffect e=new LavaEffect();
        Lava lava=new Lava(e);
        scene.LevelModel.Waters=new Liquid[]{lava};
        Check(CanDrawScene(true,scene,DataChannel.A)&&CavernRock(scene)==e.RockTexture,"borrowed");
        Check(!CanDrawScene(false,scene,DataChannel.A),"overhead");
        scene.SkyMap=new object();
        Check(!CanDrawScene(true,scene,DataChannel.A),"authored sky");
        scene.SkyMap=null;
        foreach(string name in new string[]{null,"","ru_s5bf","ru_s6BF","ru_s4","ru_s1","ru_s5_extra","havindr_s5","wc_s2"}) {
            scene.Name=name;
            Check(!IsCavern(scene)&&!CanDrawScene(true,scene,DataChannel.B),"closed interior "+name);
        }
        scene.Name="havindr_s2";
        scene.DirectionalLightSettings=new GameScene.LightSettings[0];
        GameScene.LightSettings test=new GameScene.LightSettings();test.DiffuseColor=test.AmbientColor=Vector3.Zero;
        Check(!IsCavern(scene)&&CanDrawScene(true,scene,DataChannel.B)&&!CanDrawScene(true,scene,DataChannel.A),"inn unchanged");
        scene.Name="ru_s5";
        scene.Indoors=false;
        Check(!IsCavern(scene),"indoor only");
        scene.Indoors=true;
        scene.SetModel("Levels/Ruins/ru_s6BF");Check(CavernRock(scene)==null,"model");
        scene.SetModel("Levels/Ruins/ru_s5");
        allow=false;Check(CavernRock(scene)==null,"changed XNB");allow=true;
        e.IsDisposed=true;Check(CavernRock(scene)==null,"disposed lava");e.IsDisposed=false;
        e.RockTexture.IsDisposed=true;Check(CavernRock(scene)==null,"disposed texture");
        e.RockTexture=null;Check(CavernRock(scene)==null,"unloaded texture");
        e.RockTexture=new Texture2D();lava.Parent=new object();Check(CavernRock(scene)==null,"animated");
        scene.LevelModel.Waters=new Liquid[]{new Lava(null)};Check(CavernRock(scene)==null,"absent effect");
        scene.LevelModel.Waters=new Liquid[]{new Liquid()};Check(CavernRock(scene)==null,"other liquid");
        scene.LevelModel.Waters=new Liquid[]{lava,lava};Check(CavernRock(scene)==null,"extra liquid");
        scene.LevelModel=null;Check(CavernRock(scene)==null,"empty model");
        Console.WriteLine("PASS cavern scene, original path/stock model, borrowed texture, unavailable assets, other rooms, native sky and overhead");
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
            "WaveTime","WaterNormals","WaveSampler","WorldToWater","ViewForward","CliffProfile"};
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
        for(int variant=0;variant<8;variant++) {
            byte[] updated=Compile(args[1],variant);
            if(variant<7){
                byte[] original=Compile(args[0],variant);
                Check(original.Length==updated.Length,"existing branch length "+variant);
                ClearNamePadding(original);ClearNamePadding(updated);
                int changed=0,st=-1,en=-1;
                for(int i=0;i<original.Length;i++)if(original[i]!=updated[i]){changed++;if(st<0)st=i;en=i;}
                Check(changed==0,"existing branch bytecode "+variant+", "+changed+" bytes differ from "+st+" to "+en);
            }
            else {
                string fx=System.Text.Encoding.ASCII.GetString(updated);
                foreach(string key in new string[]{"RockMap","InverseViewProjection","CameraPosition","HalfPixel"})Check(fx.Contains(key),"Missing "+key);
                Check(!fx.Contains("SkyCube")&&!fx.Contains("WaterNormals"),"Unneeded textures");
            }
            Console.WriteLine("XNA 3.1 ps_3_0, branch {0}, bytes={1} {2}",variant,updated.Length,variant<7?"unchanged outside label padding":"new Magma Caverns");
        }
    }
#endif
}
