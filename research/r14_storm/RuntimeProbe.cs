// API mode checks just the bridge against XNA 3.1 and stock game signatures.
// Test mode uses a tiny depth/stencil fixture, without any renderer or game.
using System;
using Microsoft.Xna.Framework.Graphics;
#if API
using Magicka.GameLogic.GameStates;
#else
namespace Microsoft.Xna.Framework.Graphics {
    public enum PrimitiveType {TriangleStrip}
    public enum CompareFunction { Always,Equal,NotEqual,LessEqual }
    public class RenderState {
        public bool DepthBufferEnable,DepthBufferWriteEnable;
        public CompareFunction DepthBufferFunction;
    }
    public class GraphicsDevice {
        public object DepthStencilBuffer=new object();
        public RenderState RenderState=new RenderState();
        public int Calls,Fail;
        public float[] z={0f,.65f,.999997f,.99999994f,1f};
        public int[] counts=new int[5];
        public float[] observed=new float[5];
        public float active;
        public void DrawPrimitives(PrimitiveType t,int start,int count) {
            if(t!=PrimitiveType.TriangleStrip||start!=0||count!=2)throw new Exception("quad changed");
            if (++Calls==Fail)throw new ApplicationException("injected draw failure");
            for(int i=0;i<z.Length;i++) {
                bool empty=z[i]==1f;
                bool pass=!RenderState.DepthBufferEnable ||
                    RenderState.DepthBufferFunction==CompareFunction.Always ||
                    (RenderState.DepthBufferFunction==CompareFunction.Equal&&empty) ||
                    (RenderState.DepthBufferFunction==CompareFunction.NotEqual&&!empty);
                if(!pass)continue;
                counts[i]++;observed[i]=active;
                if(RenderState.DepthBufferEnable&&RenderState.DepthBufferWriteEnable)z[i]=1;
            }
        }
    }
}
namespace PolygonHead.Effects {
    public class FogEffect {
        public float Alpha;
        public GraphicsDevice Device;
        public int Changes;
        public void CommitChanges() {
            Changes++;Device.active=Alpha;
            // Deliberately reset Z to prove that the guard is applied after CommitChanges.
            Device.RenderState.DepthBufferFunction=CompareFunction.Always;
            Device.RenderState.DepthBufferEnable=false;
            Device.RenderState.DepthBufferWriteEnable=true;
        }
    }
}
class PlayState { public bool Initialized=true,IsPaused,IsInCutscene; }
class GameStateManager {
    public static GameStateManager Instance=new GameStateManager();
    public object CurrentState;
}
#endif
namespace MagickaFirstPerson {
    public static class RuntimeHooks {
        public static bool RenderActive;
// INSERT_RUNTIME
#if !API
        static void Check(bool test,string label) {if(!test)throw new Exception(label);}
        static void Trial(int mode,float alpha,bool enabled,bool write,int fail) {
            PlayState play=new PlayState();
            GameStateManager.Instance.CurrentState=mode==2?null:play;
            play.Initialized=mode!=3;play.IsPaused=mode==4;play.IsInCutscene=mode==5;
            RenderActive=mode!=1;
            GraphicsDevice d=new GraphicsDevice();d.active=alpha;d.Fail=fail;
            if(mode==6)d.DepthStencilBuffer=null;
            d.RenderState.DepthBufferFunction=CompareFunction.Always;
            d.RenderState.DepthBufferEnable=enabled;d.RenderState.DepthBufferWriteEnable=write;
            PolygonHead.Effects.FogEffect fog=new PolygonHead.Effects.FogEffect();fog.Device=d;fog.Alpha=alpha;
            bool failed=false;
            try {DrawBlizzardFog(d,PrimitiveType.TriangleStrip,0,2,mode==7?null:fog);}
            catch(ApplicationException){failed=true;}
            Check(failed==(fail!=0),"failure");
            Check(fog.Alpha==alpha&&d.active==alpha,"restore fog");
            Check(d.RenderState.DepthBufferFunction==CompareFunction.Always&&
                d.RenderState.DepthBufferWriteEnable==write&&d.RenderState.DepthBufferEnable==enabled,"restore depth");
            if(failed)return;
            bool adjusted=mode==0&&alpha>0f;
            Check(d.Calls==(adjusted?2:1),"draw count");
            Check(fog.Changes==(adjusted?2:0),"commit count");
            for(int j=0;j<5;j++) {
                Check(d.counts[j]==1,"coverage");
                Check(Math.Abs(d.observed[j]-(adjusted&&j==4?alpha*.42f:alpha))<1e-6f,"fog mix "+j+" got "+d.observed[j]+" alpha "+alpha+" mode "+mode);
            }
            if(adjusted)Check(d.z[0]==0&&d.z[2]==.999997f&&d.z[4]==1,"Z writes");
        }
        static void Main(){
            int n=0;
            for(int i=0;i<=100;i++)for(int scenario=0;scenario<8;scenario++) {
                Trial(scenario,i*.01f,false,false,0);n++;
            }
            for(int bits=0;bits<4;bits++)for(int fail=0;fail<=2;fail++){
                Trial(0,1f,(bits&1)!=0,(bits&2)!=0,fail);n++;
            }
            Console.WriteLine("PASS {0} fixtures, foreground retained, sky only at depth 1, fades and restoration including failed draw",n);
        }
#endif
    }
}
