// Independent XNA 3.1 shader and profile test. Does not link or launch the game.
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Content;
internal static class CheckNight {
    /*PROFILE*/
    class TextureCube { public bool IsDisposed; }
    class Borrow {
        public TextureCube Sky=new TextureCube();
        public bool Fail;
        public T Load<T>(string asset) where T:class {
            if(Fail || asset!=NightAsset)throw new ContentLoadException("expected");
            return Sky as T;
        }
    }
    enum DataChannel { None, A, B }
    static class LevelGeometryOverlay {
        public static GameScene queuedRoom;
        public static DataChannel queuedChannel;
        /*ROOM*/
    }
    class GameScene {
        public bool Indoors;
        public object SkyMap;
        public struct LightSettings {public Vector3 AmbientColor,DiffuseColor;}
        public string Name;
        public LightSettings[] DirectionalLightSettings;
        public Borrow Content=new Borrow();
    }
    static bool Permit=true;
    static bool StockFile(string path,string hash){
        return Permit && path.EndsWith(NightAsset+".xnb") && hash==NightHash;
    }
    static void Check(bool ok,string detail){if(!ok)throw new Exception(detail);}
    static void Profile() {
        GameScene scene=new GameScene();
        GameScene.LightSettings l=new GameScene.LightSettings();
        l.AmbientColor=new Vector3(.135f,.135f,.315f);
        l.DiffuseColor=new Vector3(.14f,.14f,.20f);
        scene.DirectionalLightSettings=new GameScene.LightSettings[]{l};
        foreach(string name in new string[]{"havindr_s3","HAVINDR_S4","havindr_s6"}) {
            scene.Name=name;
            Check(NightSky(scene)==scene.Content.Sky,"allowed "+name);
        }
        foreach(string name in new string[]{null,"","havindr_s1","havindr_s2","havindr_s5","havindr_s5HBF","havindr_s7BF","hl_s5BF","hl_s3","ch_havindr_arena","vs_havindrarena"}) {
            scene.Name=name;Check(NightSky(scene)==null,"rejected "+name);
        }
        scene.Name="havindr_s3";Permit=false;Check(NightSky(scene)==null,"hash");
        Permit=true;scene.Content.Fail=true;Check(NightSky(scene)==null,"content");
        scene.Content.Fail=false;scene.Content.Sky.IsDisposed=true;Check(NightSky(scene)==null,"disposed");
        scene.Content.Sky=null;Check(NightSky(scene)==null,"empty map");scene.Content.Sky=new TextureCube();
        scene.DirectionalLightSettings=null; Check(NightSky(scene)==null,"no lights");
        scene.DirectionalLightSettings=new GameScene.LightSettings[]{l,l};Check(NightSky(scene)==null,"extra light");
        l.AmbientColor=Vector3.One;scene.DirectionalLightSettings=new GameScene.LightSettings[]{l};
        Check(NightSky(scene)==null,"daylight");
        l.AmbientColor=new Vector3(.135f,.135f,.315f); l.DiffuseColor=Vector3.One;
        scene.DirectionalLightSettings=new GameScene.LightSettings[]{l};Check(NightSky(scene)==null,"changed diffuse");
        Check(ShouldDraw(true,false,false)&&!ShouldDraw(false,false,false)&&!ShouldDraw(true,true,false)&&
            !ShouldDraw(true,false,true),"sky ownership");
        Console.WriteLine("PASS scene presets, daylight, missing/hash-mismatched asset, indoor, original SkyMap and FPS gates");
        scene.Indoors=true;
        scene.Name="HAVINDR_S2";
        scene.DirectionalLightSettings=new GameScene.LightSettings[0];
        Check(!CanDrawScene(true, scene, DataChannel.A),"room absent");
        LevelGeometryOverlay.queuedChannel=DataChannel.A;
        LevelGeometryOverlay.queuedRoom=new GameScene();
        Check(!CanDrawScene(true, scene, DataChannel.A),"wrong scene identity");
        LevelGeometryOverlay.queuedRoom=scene;
        Check(CanDrawScene(true, scene, DataChannel.A),"inn breach ready");
        Check(!CanDrawScene(true, scene, DataChannel.B),"wrong render channel");
        Check(!CanDrawScene(false, scene, DataChannel.A),"non-FPS inn");
        Check(NightSky(scene)==scene.Content.Sky,"inn sky source");
        scene.SkyMap=new object();
        Check(!CanDrawScene(true, scene, DataChannel.A),"authored sky in inn");
        scene.SkyMap=null;
        Permit=false; Check(NightSky(scene)==null,"inn cube hash mismatch");
        Permit=true; scene.DirectionalLightSettings=new GameScene.LightSettings[]{l};
        Check(!CanDrawScene(true, scene, DataChannel.A)&&NightSky(scene)==null,"inn lights changed");
        scene.DirectionalLightSettings=new GameScene.LightSettings[0];
        foreach(string name in new string[]{"havindr_s1","havindr_s3","havindr_s4","havindr_s5","havindr_s6","havindr_s7BF","wc_s1","wc_s2","md_s5s"}) {
            scene.Name=name;
            Check(!CanDrawScene(true,scene,DataChannel.A)&&NightSky(scene)==null,"unrelated interior "+name);
        }
        Console.WriteLine("PASS inn shell, mismatched room and channel, non-FPS, changed lights, original SkyMap, indoor exemptions");
        scene.Name="HAVINDR_S7bf";
        l.AmbientColor=new Vector3(.20f,.20f,.20f);
        l.DiffuseColor=new Vector3(.30f,.30f,.30f);
        scene.DirectionalLightSettings=new GameScene.LightSettings[]{l};
        Check(CanDrawScene(true, scene, DataChannel.A)&&NightSky(scene)==scene.Content.Sky,"palace window");
        Check(!CanDrawScene(false, scene, DataChannel.A)&&!CanDrawScene(true, scene, DataChannel.B),"palace FPS/channel");
        LevelGeometryOverlay.queuedRoom=null;
        Check(!CanDrawScene(true, scene, DataChannel.A),"palace shell missing");
        LevelGeometryOverlay.queuedRoom=scene;
        scene.SkyMap=new object();
        Check(!CanDrawScene(true, scene, DataChannel.A),"palace authored sky");
        scene.SkyMap=null;
        scene.DirectionalLightSettings[0].DiffuseColor=Vector3.One;
        Check(!CanDrawScene(true, scene, DataChannel.A)&&NightSky(scene)==null,"palace lights changed");
        scene.DirectionalLightSettings[0]=l;
        scene.Name="havindr_s5";
        Check(!CanDrawScene(true, scene, DataChannel.A)&&NightSky(scene)==null,"palace wrong room");
        Console.WriteLine("PASS palace window, wrong room, disabled shell, wrong channel, authored sky and different light profile");
        PortalTest();

    }
    static bool Portal(Vector3 eye,Vector3 ray) {
        float dx=ray.X*.93969262f-ray.Z*.34202014f;
        float span=21.396f-(eye.X*.93969262f-eye.Z*.34202014f);
        float y=(eye.Y-3.35f)*dx+span*ray.Y;
        float z=(eye.X*.34202014f+eye.Z*.93969262f+53.795f)*dx+span*(ray.X*.34202014f+ray.Z*.93969262f);
        return dx>=.00001f && span>=0 && Math.Abs(y)<=2.82f*dx && Math.Abs(z)<=2.10f*dx;
    }
    static void PortalTest() {
        Matrix fromRoom=Matrix.CreateRotationY(MathHelper.ToRadians(20));
        int accepted=0;
        foreach(Vector3 eye in new Vector3[]{new Vector3(-9.0385f,-.6949f,-50.3305f),new Vector3(-18.8791f,-.8683f,-52.2229f),
            Vector3.Transform(new Vector3(20.55f,1.76f,-53.8f), fromRoom)}){
            for(int j=0;j<=54;j++)for(int k=0;k<=40;k++){
                Vector3 p=Vector3.Transform(new Vector3(21.39636f,.63f+j*5.455f/54,-55.798f+k*4.009f/40),fromRoom);
                Vector3 ray=Vector3.Normalize(p-eye);
                Check(Portal(eye,ray),"full window");
                Check(!Portal(eye,-ray),"reverse");
                accepted++;
            }
            foreach(Vector3 outside in new Vector3[]{new Vector3(21.4f,6.35f,-53.8f),new Vector3(21.4f,.12f,-53.8f),
                new Vector3(21.4f,1,-56.24f),new Vector3(21.4f,1,-51.4f),new Vector3(0,-5.62f,-52)}){
                Vector3 ray=Vector3.Normalize(Vector3.Transform(outside,fromRoom)-eye);
                Check(!Portal(eye,ray),"wall and pit");
            }
        }
        Console.WriteLine("PASS XNA palace window in rotated frame, "+accepted+" rays, reversed direction, walls and pit");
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
        if(variant>=5)code="#define HAVINDR_NIGHT 1\n"+code;
        if(variant==6)code="#define HAVINDR_PALACE 1\n"+code;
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
        for(int variant=0;variant<7;variant++) {
            byte[] updated=Compile(args[1],variant);
            if(variant<6){
                byte[] original=Compile(variant==5?args[2]:args[0],variant);
                Check(original.Length==updated.Length,"existing branch length "+variant);
                ClearNamePadding(original);ClearNamePadding(updated);
                int changed=0,st=-1,en=-1;
                for(int i=0;i<original.Length;i++)if(original[i]!=updated[i]){changed++;if(st<0)st=i;en=i;}
                Check(changed==0,"existing branch bytecode "+variant+", "+changed+" bytes differ from "+st+" to "+en);
            }
            Console.WriteLine("XNA 3.1 ps_3_0, branch {0}, bytes={1} {2}",variant,updated.Length,variant<6?"unchanged outside label padding":"new palace window");
        }
    }
}
