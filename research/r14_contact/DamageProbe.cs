using System;
using System.IO;
using System.Threading;
using Microsoft.Xna.Framework;
using Magicka;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.GameStates;
using Game = Magicka.Game;
#if API
using Camera = PolygonHead.Camera;
#else
using Gdi=System.Drawing;
using Gdi2=System.Drawing.Drawing2D;
using Environment=Magicka.Clock;
using Camera = Magicka.FakeCamera;
namespace Magicka {
    public enum DamageResult { None=0,Damaged=1,Hit=2,Healed=128,Deflected=256,Killed=512 }
    public static class Clock {public static int TickCount;}
    public class FakeCamera {public float Fov,AspectRation;public Vector3 Position,Direction;}
    public class Game {public static Game Instance=new Game();public int PlayerCount=1;}
}
namespace Magicka.Network {public enum NetworkState { Offline,Server,Client } }
namespace Magicka.GameLogic.GameStates {public class PlayState {public bool IsPaused,IsInCutscene,Initialized=true;}}
namespace Magicka.GameLogic.Entities {
    public class Entity {}
    public class Character:Entity {}
    public class Avatar:Character {public PlayState PlayState=new PlayState();public float HitPoints=700;public bool Dead;public Vector3 Position=new Vector3(12,1,16);}
}
#endif
namespace MagickaFirstPerson {
    public static class RuntimeHooks {
        private static bool RenderActive,sDrawActive,sRemapped,sHaveYaw,sCombatHud;
        private static Camera sSavedCamera;
        private static Avatar sAvatar;
        private static float sYaw;
        private static void LogError(Exception e) {throw e;}
        // INSERT_RUNTIME
#if !API
        // INSERT_GLYPH
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static void SetView(float yaw,float pitch){
            sYaw=yaw;
            sSavedCamera.Direction=new Vector3((float)(Math.Sin(yaw)*Math.Cos(pitch)),(float)Math.Sin(pitch),(float)(Math.Cos(yaw)*Math.Cos(pitch)));
        }
        static readonly Character enemy = new Character();
        static void Reset(){
            sDamageCue=null;
            Game.Instance.PlayerCount=1;
            sDamageDirection=sCombatHud=RenderActive=sDrawActive=sRemapped=sHaveYaw=true;
            sAvatar=new Avatar();
            sSavedCamera=new Camera();
            sSavedCamera.Fov=MathHelper.ToRadians(78f);
            sSavedCamera.AspectRation=16f/9f;
            sSavedCamera.Position=sAvatar.Position+Vector3.Up*.76f;
            SetView(0f,0f);
            Clock.TickCount=1000;
        }
        static void Hit(Vector3 delta){
            DamageTaken(sAvatar,enemy,sAvatar.Position+delta,800f,DamageResult.Damaged,Magicka.Network.NetworkState.Offline);
        }
        static void Rejects(){
            for(int i=0;i<30;++i){
                Reset();
                var actor=sAvatar;Entity source=enemy;Vector3 origin=sAvatar.Position-Vector3.UnitZ;
                var mode=Magicka.Network.NetworkState.Offline;var result=DamageResult.Damaged;float prior=800f;
                switch(i){
                    case 0: actor=null;break;
                    case 1: actor=new Avatar();break;
                    case 2: source=null;break;
                    case 3: source=sAvatar;break;
                    case 4: source=new Entity();break;
                    case 5: result=DamageResult.Hit;break;
                    case 6: result=DamageResult.Deflected;break;
                    case 7: result=DamageResult.Healed;break;
                    case 8: prior=700;break;
                    case 9: prior=690;break;
                    case 10: sAvatar.Dead=true;break;
                    case 11: sAvatar.HitPoints=-10;break;
                    case 12: sDamageDirection=false;break;
                    case 13: sCombatHud=false;break;
                    case 14: sRemapped=false;break;
                    case 15: RenderActive=false;break;
                    case 16: sDrawActive=false;break;
                    case 17: sHaveYaw=false;break;
                    case 18: sSavedCamera=null;break;
                    case 19: sAvatar.PlayState.IsInCutscene=true;break;
                    case 20: sAvatar.PlayState.IsPaused=true;break;
                    case 21: Game.Instance.PlayerCount=2;break;
                    case 22: mode=Magicka.Network.NetworkState.Client;break;
                    case 23: mode=Magicka.Network.NetworkState.Server;break;
                    case 24: origin=sAvatar.Position;break;
                    case 25: origin=Vector3.Zero;break;
                    case 26: origin.Y=float.NaN;break;
                    case 27: origin.X=float.PositiveInfinity;break;
                    case 28: origin=sAvatar.Position+Vector3.Up;break;
                    case 29: origin=sAvatar.Position+Vector3.UnitZ;break;
                }
                DamageTaken(actor,source,origin,prior,result,mode);
                Check(sDamageCue==null,"filter "+i);
            }
            Console.WriteLine("PASS 30 health, damage, self, source, FOV, config, UI, camera and multiplayer exclusions");
        }
        static void Directions(){
            int n=0,shown=0;
            foreach(float yaw in new float[]{0f,1.37f,3.10f,-3.11f,-1.62f})
            foreach(float fov in new float[]{55f,78f,90f,108f})
            foreach(float aspect in new float[]{5f/4f,4f/3f,16f/10f,16f/9f,21f/9f})
            for(int i=-180;i<=180;i++){
                Reset();SetView(yaw,0);
                sSavedCamera.AspectRation=aspect;sSavedCamera.Fov=MathHelper.ToRadians(fov);
                float desired=MathHelper.ToRadians(i+.19f);
                float bearing=yaw-desired;
                Vector3 p=new Vector3((float)Math.Sin(bearing),0,(float)Math.Cos(bearing))*2f;
                Hit(p);
                float a;byte b;
                bool visible=DamageArrow(out a,out b);
                Matrix projection=Matrix.CreatePerspectiveFieldOfView(sSavedCamera.Fov,aspect,.15f,500f);
                Matrix view=Matrix.CreateLookAt(sSavedCamera.Position,sSavedCamera.Position+sSavedCamera.Direction,Vector3.Up);
                Vector4 screen=Vector4.Transform(new Vector4(sAvatar.Position+p,1f),view*projection);
                bool expected=screen.W<=0||Math.Abs(screen.X)>screen.W;
                Check(visible==expected,"outside cone at "+i+" yaw "+yaw+" fov "+fov+" aspect "+aspect);
                if(visible){Check(Math.Abs(MathHelper.WrapAngle(a-desired))<.00002f && b==222,"direction "+a);++shown;}
                n++;
            }
            Console.WriteLine("PASS "+n+" directions vs XNA perspective, "+shown+" offscreen cues");
            Reset();SetView(0,-1.28f);Hit(new Vector3(0,0,-.18f));
            Check(sDamageCue==null,"visible feet at steep pitch");
        }
        static void Lifetime(){
            float a;byte o;
            Reset();Hit(Vector3.Forward);
            Check(DamageArrow(out a,out o) && Math.Abs(Math.Abs(a)-MathHelper.Pi)<.001f,"rear");
            Clock.TickCount+=150;Hit(Vector3.Left);
            Check(DamageArrow(out a,out o) && Math.Abs(a-MathHelper.PiOver2)<.001f,"right due to +Z forward");
            SetView(.3f,0f);sAvatar.Position=Vector3.Zero;
            Check(DamageArrow(out a,out o) && Math.Abs(a-MathHelper.PiOver2-.3f)<.001f,"fixed world azimuth");
            SetView(-MathHelper.PiOver2,0f); Check(!DamageArrow(out a,out o),"hide on facing source");
            SetView(0,0f);Check(!DamageArrow(out a,out o),"do not show again");
            Reset();Hit(Vector3.Forward);Hit(Vector3.Backward);
            Check(!DamageArrow(out a,out o),"front replacement");
            Reset();Clock.TickCount=int.MaxValue-73;Hit(Vector3.Forward);
            int previous=255;
            for(int n=0;n<=950;n++){
                bool on=DamageArrow(out a,out o);
                Check(on==(n<950) && o<=previous && (n==950 || o>0),"duration "+n+" alpha "+o);
                previous=o;Clock.TickCount=unchecked(Clock.TickCount+1);
            }
            Check(sDamageCue==null,"expired");
            Console.WriteLine("PASS replacement, yaw, steep pitch, permanent clear, wraparound and all 951 ms samples");
        }
        static int Main(string[] args){try{Rejects();Directions();Lifetime();Preview(args[0]);return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
        static void Preview(string file){
            using(var atlas=new Gdi.Bitmap(512,640))
            using(var g=Gdi.Graphics.FromImage(atlas))
            using(var sheet=new Gdi.Bitmap(720,480))
            using(var d=Gdi.Graphics.FromImage(sheet)){
                g.ScaleTransform(2,2);
                g.SmoothingMode=Gdi2.SmoothingMode.AntiAlias;
                DamageGlyph(g);
                int covered=0;
                for(int y=0;y<atlas.Height;y++)for(int x=0;x<atlas.Width;x++){
                    if(atlas.GetPixel(x,y).A<1)continue;
                    Check(x>342 && x<457 && y>194 && y<241,"atlas clip "+x+","+y);
                    ++covered;
                }
                Check(covered>800,"empty");
                d.InterpolationMode=Gdi2.InterpolationMode.HighQualityBicubic;
                int index=0;
                foreach(float angle in new float[]{-90f,-135f,-180f,180f,135f,90f}){
                    int x=(index%3)*240,y=(index/3)*240;
                    var bg=index<3?Gdi.Brushes.MidnightBlue:Gdi.Brushes.Bisque;
                    d.FillRectangle(bg,x,y,240,240);
                    var center=index<3?Gdi.Pens.Ivory:Gdi.Pens.Maroon;
                    x+=120;y+=120;
                    d.DrawLine(center,x-4,y,x+4,y);d.DrawLine(center,x,y-4,x,y+4);
                    float a=MathHelper.ToRadians(angle);
                    float scale=index<3?.625f:1f;
                    float radius=720f*.135f*scale;
                    var previous=d.Save();
                    d.TranslateTransform(x+radius*(float)Math.Sin(a),y-radius*(float)Math.Cos(a));
                    d.RotateTransform(angle);
                    d.ScaleTransform(scale*.5f,scale*.5f);
                    d.DrawImage(atlas,new Gdi.Rectangle(-58,-24,116,48),342,194,116,48,Gdi.GraphicsUnit.Pixel);
                    d.Restore(previous);
                    ++index;
                }
                sheet.Save(file,Gdi.Imaging.ImageFormat.Png);
                Console.WriteLine("PASS atlas bounds, chevron "+covered+" pixels, dark/light sheet");
            }
        }
#endif
    }
}
