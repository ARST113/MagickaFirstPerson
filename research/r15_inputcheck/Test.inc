using System;
using MagickaFirstPerson;

// Controlled inputs for the actual extracted R15a methods, no XNA or game.
enum Keys { D1,D2,D3,D4,Q,E,R,F,V,C,LeftShift,X,Tab,Escape,F1 }
enum ButtonState { Released, Pressed }
struct KeyboardState {
    int bits;
    internal KeyboardState(Keys[] keys) { bits=0; foreach(Keys k in keys)bits|=1<<(int)k; }
    internal bool IsKeyDown(Keys k){return (bits & (1<<(int)k))!=0;}
}
struct MouseState { internal ButtonState LeftButton,RightButton,MiddleButton,XButton1,XButton2; }
class Game {
    internal static Game Instance = new Game();
    internal bool Focused=true;
    internal MouseState MouseState;
}
class PlayState { internal bool IsPaused,IsInCutscene; }
class GameStateManager {
    internal static GameStateManager Instance = new GameStateManager();
    internal object CurrentState = new PlayState();
}
class Avatar { internal bool IsFocused,Chanting,IsGripped,IsEntangled,ChantingMagick; }

class Tests {
    static bool FpsLayout=true,DialProfile=true,sRemapped=true,sInputAllowedAtStart=true;
    static bool sButtonRoute,sDialTick,sControlHelp,sHelpKey,sSwapCastMoveButtons,sRearTrigger;
    static bool sGripped,sChantingMagick;
    static int sAimCursor;
    static readonly FpsButtons sButtons=new FpsButtons();
    static readonly SpellDial sDial=new SpellDial();
    static bool NativeOwnsLocomotion(Avatar a){return false;}
    static Avatar avatar;
    static PlayState ps;
    // EXTRACT
    static bool Shortcut(bool native, int action){return RouteShortcut(native/*ACTION*/);}
    const int L=1,R=2,M=4,X1=8,X2=16;
    static void Tick(int mouse, params Keys[] keys) {
        MouseState m=new MouseState();
        m.LeftButton=(ButtonState)(mouse&1);m.RightButton=(ButtonState)((mouse>>1)&1);
        m.MiddleButton=(ButtonState)((mouse>>2)&1);m.XButton1=(ButtonState)((mouse>>3)&1);
        m.XButton2=(ButtonState)((mouse>>4)&1); Game.Instance.MouseState=m;
        int dx=30,dy=0;
        // SNAPSHOT
        PollActions(new KeyboardState(keys),avatar,ref dx,ref dy);
    }
    static void Start() {
        avatar = new Avatar();
        Game.Instance.Focused=true;
        GameStateManager.Instance.CurrentState=ps=new PlayState();
        DialProfile=sRemapped=sInputAllowedAtStart=true;
        ResetButtons(); Tick(0);
    }
    static int total,errors;
    static void Check(bool success,string label) {
        total++;
        if(!success){errors++; Console.WriteLine("FAIL "+label);}
    }
    static void CastBranch() {
        Start(); Tick(0,Keys.LeftShift,Keys.F);
        Check(RouteElement(false,3)&&!RouteElement(true,7),"shift F is cold");
        Tick(R,Keys.LeftShift);
        Check(RouteButton(false,8,0)&&RouteButton(false,13,0),"held shift gives area");
        Tick(R);Check(RouteButton(false,13,0),"area remains while RMB held");
        Tick(0); Check(RouteButton(false,13,0),"area release");
        Tick(0,Keys.LeftShift,Keys.F); Tick(R);
        Check(RouteButton(false,8,0)&&!RouteButton(true,13,0),"release shift gives force");
        Tick(R,Keys.LeftShift); Check(!RouteButton(true,13,0),"force does not turn into area");
        Tick(0); Tick(X2);Check(RouteButton(false,8,0)&&RouteButton(false,13,0),"mouse 5 casts area");
    }
    static void Capture(int reason,bool side) {
        Start(); int mouse=side?X1:0; Keys[] keys=side?new Keys[0]:new Keys[]{Keys.X};
        Tick(mouse,keys);
        Check(sDial.View!=0 && !Shortcut(true,10),"visible wheel suppresses G");
        if(reason==0) avatar.IsGripped=true;
        if(reason==1) avatar.IsEntangled=true;
        if(reason==2) avatar.ChantingMagick=true;
        Tick(mouse,keys);
        string label="reason="+reason+" side="+side;
        Check(sDial.View==0 && (sGripped||sChantingMagick),"hidden and prompted "+label);
        Check(Shortcut(true,10),"G while X still held "+label);
        Check(!Shortcut(false,10),"no synthesized G");
        Check(!Shortcut(true,15)&&!Shortcut(true,16),"wheel scrolling still consumed");
        Tick(0);
        Check(Shortcut(true,10),"G on X-up "+label);
        Check(!RouteElement(true,5)&&!sButtons.Attacking&&!sButtons.Casting,"no release cast "+label);
        Tick(0);
        Check(Shortcut(true,10)&&Shortcut(true,15),"normal input after cancellation");
    }
    static void Guards() {
        Start();Tick(0,Keys.X);Tick(R,Keys.X); Tick(0);
        Check(!Shortcut(true,10) && sDial.View==0 && sDial.Pressed==0,"manual cancel");
        Start();Tick(0,Keys.X);avatar.IsGripped=true;Tick(0,Keys.X);
        ps.IsPaused=true; Check(!Shortcut(true,10),"pause while captured");
        ps.IsPaused=false;ps.IsInCutscene=true;Check(!Shortcut(true,10),"cutscene while captured");
        Start();Tick(0,Keys.F,Keys.Escape);
        ps.IsPaused=true;
        Check(!RouteElement(true,7),"Esc+F guard");
        Check(!Shortcut(true,10),"Esc+G guard");
        ps.IsPaused=false;ps.IsInCutscene=true;
        Check(!Shortcut(true,10),"cutscene guard");
        ps.IsInCutscene=false; Game.Instance.Focused=false;
        Check(!Shortcut(true,10),"focus guard");
        Game.Instance.Focused=true; sInputAllowedAtStart=false;
        Check(!Shortcut(true,10),"blocked guard");
        DialProfile=false;Check(Shortcut(true,10) && !Shortcut(false,10),"old profile native");
        DialProfile=true;sRemapped=false;Check(Shortcut(true,10),"no remap");
        Start();Tick(0,Keys.X); ResetButtons(); Tick(R,Keys.F,Keys.X);Tick(0,Keys.F);
        Check(sDial.View==0&&!sButtons.Casting&&!sDialTick&&sDial.Pressed==0,"no wheel/held keys replay");
        RelativeMouseInput rel=new RelativeMouseInput();int dx,dy;
        rel.Sample(500,340,500,340,true);rel.Sample(530,339,500,340,true);rel.Sample(0,0,0,0,false);
        rel.Sample(777,123,500,340,true);rel.Consume(out dx,out dy);
        Check(dx==0&&dy==0,"mouse discard on reacquire");
    }
    public static int Main() {
        CastBranch();
        for(int i=0;i<3;i++){Capture(i,false);Capture(i,true);}
        Guards();
        Console.WriteLine("{0} checks, {1} failures",total,errors);
        return errors==0?0:1;
    }
}
