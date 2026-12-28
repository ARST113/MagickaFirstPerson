// RuntimeHooks excerpts are inserted from the staged sources by Check.ps1.
// Input structs are synthetic, always passed in memory. Never poll a device.
using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework.Input;
using Gdi=System.Drawing;
namespace MagickaFirstPerson {
    // INSERT_BINDINGS
    enum Function { Water, Life, Shield, Cold, Lightning, Arcane, Earth, Fire, Cast, CastSelf, Boost, Move, Block, Shift, Inventory, PrevMagick, NextMagick }
    enum Pointer { Left=1, Right, Middle, X1, X2, ScrollUp, ScrollDown }
    struct Assignment { public bool IsMouse; public byte Button; }
    class Controller {
        public static Assignment[] bindings=new Assignment[17];
        public void SetKey(Function action, Keys key){
            bindings[(int)action]=new Assignment();
            bindings[(int)action].Button=(byte)key;
        }
        public static bool Assign(Pointer button,Function action){
            for(int i=0;i<bindings.Length;i++)
                if(bindings[i].IsMouse && bindings[i].Button==(byte)button)bindings[i]=new Assignment();
            bindings[(int)action].IsMouse=true;
            bindings[(int)action].Button=(byte)button;
            return true;
        }
    }
    class Avatar { public bool IsFocused,Chanting; }
    class Game { public static Game Instance=new Game();public MouseState MouseState; }
    class RuntimeHooks {
        static readonly FpsButtons sButtons=new FpsButtons();
        static readonly SpellDial sDial=new SpellDial();
        static bool sButtonRoute,sGripped,sChantingMagick,sControlHelp,sRearTrigger,sDialTick,sHelpKey,sSwapCastMoveButtons;
        static bool sRemapped=true,sRecipeTurn;
        static object Recipe;
        static int sAimCursor;
        static string sSpellProfile="fps_dial";
        static bool NativeOwnsLocomotion(Avatar a){return false;}
        static Avatar avatar=new Avatar();
        const int Move=11,Self=9,Cast=8,Shift=13;
        const int Down=0,Press=1,Release=2;
        const int Left=1,Right=2,X2=4;
        static int checks;
        // INSERT_POLL
        // INSERT_QUERY
        // INSERT_PROFILE
        static void Check(bool condition,string tag){
            ++checks;
            if(!condition)throw new Exception(tag);
        }
        static void Map(bool swap){
            Controller controller=new Controller();
            Assignment[] buttons=Controller.bindings;
            for(int i=0;i<17;i++){
                for(int j=0;j<17;j++)controller.SetKey((Function)j,(Keys)((int)Keys.F1+j));
                controller.SetKey((Function)i,Keys.Z);
                Array initial=(Array)buttons.Clone();
                Array saved=SpellProfileBindings.Apply(controller,buttons,"fps_dial",swap,
                    typeof(Function),typeof(Controller).GetMethod("SetKey"),typeof(Controller).GetMethod("Assign"),typeof(Pointer));
                for(int j=0;j<17;j++){
                    Check(buttons[j].IsMouse || buttons[j].Button!=(byte)Keys.Z,"Z left assigned to "+j);
                    for(int k=j+1;k<17;k++)
                        Check(!buttons[j].Equals(buttons[k]),"duplicate "+j+"/"+k);
                }
                SpellProfileBindings.Restore(buttons,saved);
                Check(SpellProfileBindings.Equal(buttons,initial),"manual binding restore");
            }
        }
        static ButtonState Btn(int flags,int key){return (flags&key)==0?ButtonState.Released:ButtonState.Pressed;}
        static void Tick(int flags,params Keys[] keys){
            Game.Instance.MouseState=new MouseState(0,0,0,Btn(flags,Left),ButtonState.Released,Btn(flags,Right),ButtonState.Released,Btn(flags,X2));
            int x=0,y=-32;
            PollActions(new KeyboardState(keys),avatar,ref x,ref y);
        }
        static bool B(int a,int e){return RouteButton(false,a,e);}
        static void Area(bool swap){
            sSwapCastMoveButtons=swap;
            int force=swap?Left:Right,hit=swap?Right:Left;
            sRemapped=true;sSpellProfile="fps_dial";ResetButtons();Tick(0);
            Tick(0,Keys.X); Check(sDialTick&&!B(Cast,Down),"X open");
            Tick(0); Check(sDialTick && sDial.Pressed==128&&!B(Cast,Down),"release chooses fire");
            Tick(0,Keys.Z); Check(!sDialTick&&B(Cast,Press)&&B(Shift,Down)&&!B(Move,Down)&&!B(Self,Down),"Z after wheel");
            Tick(0,Keys.Z); Check(!B(Cast,Press)&&B(Cast,Down)&&B(Shift,Down),"hold Z");
            Tick(X2,Keys.Z); Tick(X2);Check(B(Cast,Down)&&!B(Cast,Press)&&B(Shift,Down),"X2 and Z are same action");
            Tick(0);Check(B(Cast,Release)&&B(Shift,Down),"release area");
            Tick(0);Check(!B(Cast,Down)&&!B(Shift,Down),"neutral");
            Tick(force,Keys.LeftShift);Check(B(Cast,Press)&&B(Shift,Down),"Shift+cast");
            Tick(0);Tick(X2);Check(B(Cast,Press)&&B(Shift,Down),"X2 area");
            Tick(0);Tick(force);Check(B(Cast,Press)&&!B(Shift,Down),"force");
            Tick(force,Keys.Z);Check(!B(Shift,Down)&&!B(Cast,Press),"force cannot turn into area");
            Tick(0);Tick(hit);Check(B(Move,Press)&&B(Shift,Down),"weapon");
            Tick(0);Tick(0,Keys.C);Check(B(Self,Press)&&!B(Cast,Down),"self");
            Tick(0);Tick(0,Keys.V);Check(sButtons.UsePressed&&!B(Cast,Down),"use");
            Tick(0);Tick(0,Keys.X);Tick(0,Keys.X,Keys.Z);Tick(0,Keys.Z);Tick(0,Keys.Z);
            Check(!B(Cast,Down)&&!B(Move,Down),"Z during open dial stays cancelled");
            Tick(0);Tick(0,Keys.LeftShift,Keys.Q);Check(sDial.Pressed==1,"upper row");
            Tick(0);Tick(0,Keys.W,Keys.A,Keys.Z);Check(B(Cast,Press)&&B(Shift,Down),"moving");
            ResetButtons();Tick(0,Keys.Z);Check(!B(Cast,Down),"held through reset");
            Tick(0);Tick(0,Keys.Z);Check(B(Cast,Press),"fresh after reset");
            avatar.IsFocused=true;Tick(0,Keys.Z);Check(!B(Cast,Down),"native focus mode");
            avatar.IsFocused=false;Tick(0,Keys.Z);Check(!B(Cast,Down),"held after focus");
            Tick(0);sRemapped=false;Tick(0,Keys.Z);Check(!B(Cast,Down)&&RouteButton(true,Cast,Press),"F8 native");
            sRemapped=true;
            foreach(string profile in new string[]{"default","fps","fps_5button"}){
                ResetButtons();sSpellProfile=profile;Tick(0);Tick(0,Keys.Z);
                Check(!B(Cast,Press),"non-dial profile "+profile);
            }
            sSpellProfile="fps_dial";ResetButtons();
        }
        static void ShowCard(string folder,int width,int height,string caption){
            // INSERT_CARD
        }
        public static void Main(string[] args){
            foreach(bool swapped in new bool[]{false,true}){
                Map(swapped); Area(swapped); ShowCard(args[0],662,630,null);
            }
            Console.WriteLine("PASS {0} checks, Z area, X2, Shift+cast, wheel, focus, profiles, swap and all 17 temporary bindings",checks);
        }
    }
}
