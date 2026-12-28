// API is only type-checked. Only the standalone fixture with fake state runs.
using System;
#if API
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework;
using PolygonHead;
using Magicka.GameLogic.GameStates;
#else
internal class Scene { public object Camera = new object(); }
internal enum DataChannel { None, A, B }
internal class RenderManager
{
    internal static readonly RenderManager Instance = new RenderManager();
    internal float Saturation = 1f;
}
namespace Magicka.Levels
{
    internal class GameScene { public float Saturation = 1f; }
}
internal class PlayState
{
    internal bool IsPaused;
    internal float TimeMultiplier = 1f;
    internal Scene Scene = new Scene();
    internal object Camera;
    internal Level Level = new Level();
    internal PlayState() { Camera = Scene.Camera; }
}
internal class Level { internal Magicka.Levels.GameScene CurrentScene = new Magicka.Levels.GameScene(); }
internal class GameStateManager
{
    internal static readonly GameStateManager Instance = new GameStateManager();
    internal object CurrentState;
}
#endif
namespace MagickaFirstPerson
{
    internal static class RuntimeHooks
    {
        private static bool HandsRenderAllowed = true;
        private static void LogError(Exception error) { throw error; }
#if API
        public static void ClearLightBuffer(GraphicsDevice device, ClearOptions options, Color color,
            float depth, int stencil, Scene scene) {}
        public static void DrawViewmodel(Scene scene, DataChannel channel) {}
#else
        static int submissions;
        static DataChannel received;
        static Scene rendered;
        private static void DrawViewmodel(Scene scene, DataChannel channel)
        { ++submissions; received=channel; rendered=scene; }
#endif
        // INSERT_RUNTIME
#if !API
        static void Require(bool ok,string reason)
        { if(!ok)throw new InvalidOperationException(reason); }
        static void Frame(Scene scene,bool before)
        {
            submissions=0;
            float saturation=RenderManager.Instance.Saturation;
            bool drawn=DrawSlowViewmodel(scene,DataChannel.B);
            Require(drawn==before && submissions==(before?1:0),"wrong pass");
            if(!drawn)DrawViewmodel(scene,DataChannel.B);
            Require(submissions==1 && received==DataChannel.B && Object.ReferenceEquals(rendered,scene),"frame");
            Require(saturation.Equals(RenderManager.Instance.Saturation),"changed native state");
        }
        static void Check()
        {
            PlayState state = new PlayState();
            Scene scene = state.Scene;
            GameStateManager.Instance.CurrentState=state;
            Frame(scene,false);
            RenderManager.Instance.Saturation=.1f;
            Frame(scene,false); // other desaturation without Time Warp
            state.TimeMultiplier=.5f;
            Frame(scene,true);
            Frame(null,false);
            Frame(new Scene(),false);
            state.Camera=new object(); Frame(scene,false); state.Camera=scene.Camera;
            state.IsPaused=true; Frame(scene,false); state.IsPaused=false;
            HandsRenderAllowed=false; Frame(scene,false); HandsRenderAllowed=true;
            GameStateManager.Instance.CurrentState=new object(); Frame(scene,false);
            GameStateManager.Instance.CurrentState=state;
            state.Level=null; Frame(scene,false); state.Level=new Level();
            state.Level.CurrentScene=null; Frame(scene,false);
            state.Level.CurrentScene=new Magicka.Levels.GameScene();
            state.Level.CurrentScene.Saturation=.1f; Frame(scene,false);
            state.Level.CurrentScene.Saturation=.05f; Frame(scene,false);
            RenderManager.Instance.Saturation=float.NaN; Frame(scene,false);
            Console.WriteLine("PASS normal, non-slow desaturation, pause, hidden hands, foreign scene/camera, menus, invalid state");
            int tested=0;
            foreach(float authored in new float[]{1f,1.1f})foreach(int fps in new int[]{30,60,144})
            {
                state.Level.CurrentScene.Saturation=authored;
                float scale=1f, sat=authored, step=1f/fps;
                for(int n=0;n<fps*15;n++){
                    float targetTime=n<fps*14?.5f:1f;
                    float targetColor=n<fps*14?.1f:authored;
                    scale+=(targetTime-scale)*step;
                    sat+=(targetColor-sat)*step;
                    state.TimeMultiplier=scale;
                    RenderManager.Instance.Saturation=sat;
                    Frame(scene,true);
                    Require(state.TimeMultiplier==scale,"game speed changed");
                    tested++;
                }
                // The native removal does the final assignment in one frame.
                state.TimeMultiplier=1f;RenderManager.Instance.Saturation=authored;
                Frame(scene,false);
            }
            Console.WriteLine("PASS {0} Time Warp / recovery frames, 30/60/144 Hz, one draw per frame, native saturation and time untouched",tested);
        }
        static int Main()
        {
            try { Check(); return 0; }
            catch(Exception e) { Console.WriteLine(e);return 1; }
        }
#endif
    }
}
