// RuntimeHooks.NativeMouseDirection, Avatar.UpdateMouseDirection,
// Avatar.UpdatePadDirection and CharacterBody.Movement are supplied by
// VerifyRide.ps1 using the installed mod source and local native-code dump.
using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

class Game
{
    internal static readonly Game Instance = new Game();
    internal KeyboardState KeyboardState;
}
class ControlManager
{
    internal static readonly ControlManager Instance = new ControlManager();
    internal bool IsInputLimited;
    internal bool IsPlayerInputLocked(int id) { return false; }
}
class CastState {}
class ChargeState {}
class Pose { internal Matrix Orientation=Matrix.Identity; }
partial class Body
{
    public Vector3 mMovement, mDesiredDirection, DesiredDirection;
    public bool mMoving;
    public Pose Transform = new Pose();
}
class Player { internal int ID=0; }
class Character
{
    public Body CharacterBody = new Body();
    public bool IsPanicing, IsFeared, IsStumbling, IsCharmed;
    public Vector3 Direction = Vector3.Forward;
}
partial class Avatar : Character
{
    public bool mHypnotized, mMove;
    public float mPanic=.5f;
    public object[] mEvents;
    public int CurrentEvent;
    public object mCurrentState = new object();
    public Vector3 mDesiredInputDirection;
    public bool IsHypnotized { get {return mHypnotized;} }
    public bool IsInAEvent { get { return mEvents!=null && CurrentEvent<mEvents.Length; } }
    public Player Player = new Player();
    private bool InCharmDirection(ref Vector3 input,out Vector3 output) { output=input; return false; }
}
static partial class RideTests
{
    static bool sEnabled=true, sRemapped=true, sInputAllowedAtStart=true;
    static Avatar sAvatar;
    static float sYaw;
    static int checks;
    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        ++checks;
    }
    static void Near(Vector3 a,Vector3 b,string name)
    {
        Check(Vector3.Distance(a,b)<.00001f,name+" "+a+" vs "+b);
    }
    static float F(string s) { return float.Parse(s,CultureInfo.InvariantCulture); }

    static void Main(string[] args)
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        Avatar a = sAvatar = new Avatar();
        a.IsStumbling=true;
        Game.Instance.KeyboardState = new KeyboardState();
        for (int i=0;i+5<args.Length;i+=6)
        {
            sYaw=F(args[i+1]);
            Vector3 native=new Vector3(F(args[i+2]),0,F(args[i+3]));
            Vector3 velocity=new Vector3(F(args[i+4]),0,F(args[i+5]));
            Vector3 heading=new Vector3((float)Math.Sin(sYaw),0f,(float)Math.Cos(sYaw));
            Vector2 ray=new Vector2(heading.X,heading.Z)*3.5f;
            a.CharacterBody.Movement = native;
            Baseline(a,ray,false);
            Near(a.CharacterBody.Movement,heading,"baseline overwrites native move with yaw");
            float error=(velocity-3f*a.CharacterBody.Movement).Length();
            Check(error<.0001f,"recorded velocity agrees with phantom input");
            a.CharacterBody.Movement=native;
            NativeMouseDirection(a,ray,false);
            Near(a.CharacterBody.Movement,native,"neutral keyboard preserves forced stumble");
            Near(a.mDesiredInputDirection,Vector3.Zero,"no fake stick input");
            Console.WriteLine("OK - {0}: old 3*heading velocity error={1:E3}; native direction preserved",args[i],error);
        }
        Check(args.Length==24,"four captures required");
        sYaw=0f;
        Vector3 forced=new Vector3(.8f,0f,.6f);
        Vector2 cursor=new Vector2(2f,-1f);
        Keys[] keys={Keys.W,Keys.D,Keys.S,Keys.A};
        for(int k=0;k<16;k++)
        {
            System.Collections.Generic.List<Keys> pressed = new System.Collections.Generic.List<Keys>();
            for(int j=0;j<4;j++) if ((k & (1<<j))!=0) pressed.Add(keys[j]);
            Game.Instance.KeyboardState=new KeyboardState(pressed.ToArray());
            Vector3 expected=new Vector3(((k&8)!=0?1:0)-((k&2)!=0?1:0),0,((k&1)!=0?1:0)-((k&4)!=0?1:0));
            if(expected.LengthSquared()>.5f)expected.Normalize();
            for(int inv=0;inv<2;inv++)
            {
                a.CharacterBody.Movement=forced;
                a.mMove=inv!=0;
                NativeMouseDirection(a,cursor,inv!=0);
                Near(a.mDesiredInputDirection,inv==0?expected:-expected,"keyboard input mapped to native axes");
                Vector3 output=forced-a.mDesiredInputDirection;
                if(output.LengthSquared()>1)output.Normalize();
                Near(a.CharacterBody.Movement, output,"native controller resistance");
            }
        }
        Game.Instance.KeyboardState=new KeyboardState(Keys.W);
        sYaw=(float)Math.PI*.5f;
        NativeMouseDirection(a,cursor,false);
        Near(a.mDesiredInputDirection,Vector3.Right,"camera-relative W");
        Game.Instance.KeyboardState=new KeyboardState();
        a.mMove=false;
        a.IsStumbling=false;
        sInputAllowedAtStart=false;
        ControlManager.Instance.IsInputLimited=true;
        a.CharacterBody.Movement=forced;
        Baseline(a,Vector2.Zero,false);
        Near(a.CharacterBody.Movement,forced,"baseline drops the locked stop");
        NativeMouseDirection(a,Vector2.Zero,false);
        Near(a.CharacterBody.Movement,Vector3.Zero,"lock stops leftover ride command");
        a.mEvents=new object[1];
        a.CharacterBody.Movement=forced;
        NativeMouseDirection(a,Vector2.Zero,false);
        Near(a.CharacterBody.Movement,forced,"AvatarMove survives locked input");
        a.mEvents=null;
        a.CurrentEvent=0;
        a.IsStumbling=true;
        NativeMouseDirection(a,Vector2.Zero,false);
        Near(a.CharacterBody.Movement,Vector3.Zero,"native input lock while riding");
        ControlManager.Instance.IsInputLimited=false;
        sInputAllowedAtStart=true;
        for(int mode=0;mode<9;mode++)
        {
            a.IsStumbling=mode!=0;
            a.IsPanicing=mode==1;
            a.IsFeared=mode==2;
            a.IsCharmed=mode==3;
            a.mHypnotized=mode==4;
            a.mEvents=mode==5?new object[1]:null;
            sEnabled=mode!=6;
            sRemapped=mode!=7;
            sAvatar=mode==8?new Avatar():a;
            a.mDesiredInputDirection=Vector3.Zero;
            a.CharacterBody.Movement=forced;
            Baseline(a,cursor,false);
            Vector3 old=a.CharacterBody.Movement,desired=a.mDesiredInputDirection;
            a.CharacterBody.Movement=forced;
            a.mDesiredInputDirection=Vector3.Zero;
            NativeMouseDirection(a,cursor,false);
            Near(a.CharacterBody.Movement,old,"unchanged other route "+mode);
            Near(a.mDesiredInputDirection,desired,"unchanged other direction "+mode);
        }
        Console.WriteLine("OK - {0} checks including WASD, inversion, forced movement, locked cutscene and script ownership",checks);
    }
}
