using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Magicka.Levels;
namespace Microsoft.Xna.Framework.Graphics { public enum PrimitiveType { TriangleList } }
namespace Magicka.Levels {
    class GameScene {
        public string Name;
        public bool Indoors;
        public Content Content=new Content();
        private string mModelName;
        public GameScene(string n,bool indoor,bool wrong) {Name=n; Indoors=indoor; mModelName=@"Levels\Niflheim\"+(wrong?"nh_s3":n);}
    }
    class Content {public string RootDirectory="Content";}
}
namespace MagickaFirstPerson {
    enum GameType { Campaign, Arena }
    enum ClearOptions { Target=1, DepthBuffer=2 }
    enum CullMode { None=1, CullClockwiseFace=2, CullCounterClockwiseFace=3 }
    class Scene { public object Camera=new object(); }
    class PlayState {public bool IsPaused; public Scene Scene; public Level Level; public object Camera; public GameType GameType;}
    class Level {public GameScene CurrentScene;}
    class GameStateManager {public static GameStateManager Instance=new GameStateManager(); public object CurrentState;}
    struct Vector4 {
        public float X,Y,Z,W;
        public Vector4(float x,float y,float z,float w) {X=x;Y=y;Z=z;W=w;}
    }
    struct Color {public Vector4 Value; public Color(Vector4 v){Value=v;}}
    class GraphicsDevice {
        public GraphicsDevice RenderState {get{return this;}}
        public CullMode CullMode=CullMode.CullCounterClockwiseFace,DrawMode;
        public Vector4 Fill;
        public int Clears,Draws;
        public bool Throw;
        public void Clear(ClearOptions options,Color c,float depth,int stencil) {Clears++;Fill=c.Value;}
        public void DrawIndexedPrimitives(Microsoft.Xna.Framework.Graphics.PrimitiveType p,int b,int m,int n,int s,int pc){
            if (n!=42||pc!=80||b!=0||m!=0||s!=0)throw new Exception("draw arguments changed");
            Draws++;DrawMode=CullMode;
            if(Throw) throw new InvalidOperationException();
        }
    }
    static class SkyBackground {
        static WeakReference lastNiflheim;
        static bool lastNiflheimStock;
                internal static bool Niflheim(GameScene scene, GameType mode)
        {
            if (scene == null || mode != GameType.Campaign || scene.Indoors) return false;
            if (lastNiflheim != null && Object.ReferenceEquals(lastNiflheim.Target, scene)) return lastNiflheimStock;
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
            // Both the light pass and the sky need the same check. Never
            // reopen a modified file on every frame or retain the level.
            lastNiflheim = new WeakReference(scene);
            lastNiflheimStock = false;
            try
            {
                string root = Fixture.Root;
                FieldInfo model = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
                lastNiflheimStock = model != null && SceneEnclosureSource.Matches(root, scene.Content.RootDirectory,
                    model.GetValue(scene) as string, asset) && StockFile(Path.Combine(root, asset), digest);
                return lastNiflheimStock;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
        private static bool StockFile(string path, string expected)
        {
            if (!File.Exists(path)) return false;
            using (SHA256 h = SHA256.Create())
            using (Stream stream = File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(stream)).Replace("-", "") == expected;
        }
    }
    static class Fixture {
        public static string Root;
        static bool RenderActive=true, sLocalLightPass;
        static float sIndoorFill=.21f;
                private static PlayState WorldView(Scene scene)
        {
            if (!RenderActive || scene == null) return null;
            PlayState state = GameStateManager.Instance.CurrentState as PlayState;
            return state != null && !state.IsPaused && Object.ReferenceEquals(state.Scene, scene) &&
                state.Level != null && state.Level.CurrentScene != null &&
                Object.ReferenceEquals(state.Camera, scene.Camera) ? state : null;
        }
        public static void ClearLightBuffer(GraphicsDevice device, ClearOptions options,
            Color color, float depth, int stencil, Scene scene)
        {
            sLocalLightPass = false;
            PlayState state = options == ClearOptions.Target ? WorldView(scene) : null;
            if (state != null)
            {
                Magicka.Levels.GameScene level = state.Level.CurrentScene;
                if (level.Indoors)
                {
                    sLocalLightPass = true;
                    if (sIndoorFill > 0)
                        color = new Color(new Vector4(.89f*sIndoorFill, .94f*sIndoorFill, sIndoorFill, 0));
                }
                else if (SkyBackground.Niflheim(level, state.GameType))
                {
                    // Niflheim is outdoors. Use the back of each light volume
                    // here too. Only the first field has no directional light
                    // at all between the four torches. Keep the warm pools of
                    // firelight and give unlit snow a low blue floor.
                    sLocalLightPass = true;
                    if (String.Equals(level.Name, "nh_s1", StringComparison.OrdinalIgnoreCase))
                        color = new Color(new Vector4(.085f, .112f, .175f, 0));
                }
            }
            device.Clear(options, color, depth, stencil);
        }
        public static void DrawLocalLight(GraphicsDevice device, Microsoft.Xna.Framework.Graphics.PrimitiveType primitive,
            int baseVertex, int minVertexIndex, int numVertices, int startIndex,
            int primitiveCount, bool spot)
        {
            if (!RenderActive || !sLocalLightPass)
            {
                device.DrawIndexedPrimitives(primitive, baseVertex, minVertexIndex,
                    numVertices, startIndex, primitiveCount);
                return;
            }
            CullMode saved = device.RenderState.CullMode;
#if LIGHTING_LAB
            CullMode target = LightingLab.Volume(spot, saved);
#else
            CullMode target = CullMode.CullClockwiseFace;
#endif
            try
            {
                if (saved != target) device.RenderState.CullMode = target;
                device.DrawIndexedPrimitives(primitive, baseVertex, minVertexIndex,
                    numVertices, startIndex, primitiveCount);
            }
            finally
            {
                if (saved != target) device.RenderState.CullMode = saved;
            }
        }
        static void Assert(bool value,string name){if(!value)throw new Exception(name);}
        static void Run(string mode,GameScene g,bool expected,Vector4 exp) {
            Scene s=new Scene(); GraphicsDevice d=new GraphicsDevice();
            PlayState p=new PlayState {Scene=s, Level=new Level { CurrentScene=g },Camera=s.Camera};
            GameStateManager.Instance.CurrentState=p;
            RenderActive=mode!="F8"; p.IsPaused=mode=="pause";
            if(mode=="menu") GameStateManager.Instance.CurrentState=new object();
            if(mode=="other-scene") p.Scene=new Scene();
            if(mode=="other-camera") p.Camera=new object();
            if(mode=="arena")p.GameType=GameType.Arena;
            if(mode=="transition")p.Level=null;
            if(mode=="empty")p.Level.CurrentScene=null;
            if(mode=="throw")d.Throw=true;
            var options=mode=="depth"?ClearOptions.DepthBuffer:ClearOptions.Target;
            if(mode=="unculled") d.CullMode=CullMode.None;
            var saved=d.CullMode;
            // Deliberately start each pass in the opposite state to catch stale flags.
            sLocalLightPass=!expected;
            ClearLightBuffer(d,options,new Color(new Vector4(.01f,.02f,.03f,.04f)),1,0,s);
            Assert(d.Clears==1 && sLocalLightPass==expected && d.Fill.Equals(exp),mode+" invalid fill");
            if(mode=="switch-during-draw") RenderActive=false;
            bool failed=false;
            try {DrawLocalLight(d,Microsoft.Xna.Framework.Graphics.PrimitiveType.TriangleList,0,0,42,0,80,false);}
            catch(InvalidOperationException){failed=true;}
            Assert(d.Draws==1 && d.DrawMode==(expected && RenderActive?CullMode.CullClockwiseFace:saved),mode+" draw");
            Assert(d.CullMode==saved && d.Throw==failed,mode+" restore");
            Console.WriteLine("PASS {0} {1} {2} fill ({3:0.000},{4:0.000},{5:0.000})", mode,g.Name,d.DrawMode,d.Fill.X,d.Fill.Y,d.Fill.Z);
        }
        public static void Main(string[] args) {
            Root=Path.GetFullPath(args[0]);
            var n1=new GameScene("nh_s1",false,false);
            var low=new Vector4(.085f,.112f,.175f,0); var orig=new Vector4(.01f,.02f,.03f,.04f);
            var indoor=new Vector4(.89f*sIndoorFill,.94f*sIndoorFill,sIndoorFill,0);
            Run("first",n1,true,low);
            foreach(string item in new[]{"F8","pause","other-scene","other-camera","menu","arena","transition","empty","depth"})
                Run(item,n1,false,orig);
            foreach(string item in new[]{"resume","throw","unculled","switch-during-draw"})Run(item,n1,true,low);
            Run("nh_s2",new GameScene("nh_s2",false,false),true,orig);
            Run("nh_s3BF",new GameScene("nh_s3BF",false,false),true,orig);
            Run("other-map",new GameScene("sw_s1",false,false),false,orig);
            Run("indoor",new GameScene("wc_s3",true,false),true,indoor);
            var wrong=new GameScene("nh_s1",false,true);
            Run("wrong-asset",wrong,false,orig);
            Run("cached-missing",wrong,false,orig);
            Run("reload",n1,true,low);
        }
    }
}

