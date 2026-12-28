// Regression for the real wc_s1 report: Space -> grounded LandState, AllowMove=false.
// Models the decompiled native landing fallback when a player has no landing clip.
using System;
using MagickaFirstPerson;
namespace Microsoft.Xna.Framework
{
    public struct Vector3 { public float X,Y,Z; public Vector3(float x,float y,float z){X=x;Y=y;Z=z;} }
}
namespace Magicka.Network
{
    public enum NetworkState { Offline,Server,Client }
    public class NetworkManager
    {
        static readonly NetworkManager instance=new NetworkManager();
        public static NetworkManager Instance {get{return instance;}}
        public NetworkState State {get;set;}
    }
}
namespace Magicka.GameLogic.Entities.CharacterStates
{
    public class BaseState
    {
        public virtual void OnEnter(Magicka.GameLogic.Entities.Character a){}
        public virtual BaseState Update(Magicka.GameLogic.Entities.Character a,float dt){return null;}
        public virtual BaseState UpdateBloatDeath(Magicka.GameLogic.Entities.Character a,float dt){return a.Dead?new DeadState():null;}
        public virtual BaseState UpdateHit(Magicka.GameLogic.Entities.Character a,float dt){return null;}
    }
    public class IdleState:BaseState
    {
        static readonly IdleState instance=new IdleState();public static IdleState Instance{get{return instance;}}
        public override void OnEnter(Magicka.GameLogic.Entities.Character a){a.Body.AllowMove=true;a.Body.AllowRotate=true;}
        public override BaseState Update(Magicka.GameLogic.Entities.Character a,float dt){return a.Body.IsJumping?JumpState.Instance:null;}
    }
    public class MoveState:BaseState
    {
        static readonly MoveState instance=new MoveState();public static MoveState Instance{get{return instance;}}
        public override void OnEnter(Magicka.GameLogic.Entities.Character a){a.Body.AllowMove=true;a.Body.AllowRotate=true;}
        public override BaseState Update(Magicka.GameLogic.Entities.Character a,float dt){return a.Body.IsJumping?JumpState.Instance:null;}
    }
    public class BusyState:BaseState{}
    public class DeadState:BaseState
    {
        public override void OnEnter(Magicka.GameLogic.Entities.Character a){a.Body.AllowMove=false;}
    }
    public class JumpState:BaseState
    {
        static readonly JumpState instance=new JumpState();
        public static JumpState Instance{get{return instance;}}
        public override void OnEnter(Magicka.GameLogic.Entities.Character a){a.Body.AllowMove=false;}
        public override BaseState Update(Magicka.GameLogic.Entities.Character a,float dt){return a.Body.IsJumping?null:new LandState();}
    }
    public class LandState:BaseState
    {
        public override void OnEnter(Magicka.GameLogic.Entities.Character a){a.Body.AllowMove=false;}
    }
}
namespace Magicka.GameLogic.Entities
{
    using Microsoft.Xna.Framework;
    using Magicka.GameLogic.Entities.CharacterStates;
    public class Body
    {
        public bool IsTouchingGround{get;set;} public bool IsJumping{get;set;}
        public bool IsLeavingGround{get;set;} public bool IsFlying{get;set;}
        public bool AllowMove{get;set;} public bool AllowRotate{get;set;} public Vector3 Velocity{get;set;}
        public Vector3 Movement{get;set;}
        public int JumpCount;public Vector3 LastImpulse;
        public Body(){IsTouchingGround=true;AllowMove=true;AllowRotate=true;}
        public void AddJump(Vector3 impulse)
        {
            if(!IsTouchingGround||IsLeavingGround||!AllowMove)return;
            LastImpulse=impulse;JumpCount++;IsJumping=true;IsLeavingGround=true;Velocity=new Vector3();
        }
        public void TouchDown(){IsTouchingGround=true;IsJumping=false;IsLeavingGround=false;}
    }
    public class Character
    {
        public Body Body=new Body();
        internal Body CharacterBody{get{return Body;}}
        public bool Dead{get;set;}public bool IsEntangled{get;set;}public bool IsLevitating{get;set;}
        public BaseState CurrentState{get;set;}
        public Character(){CurrentState=new IdleState();}
        public BaseState ChangeState(BaseState next)
        {
            if(next==null||next==CurrentState)return CurrentState;
            BaseState previous=CurrentState;CurrentState=next;next.OnEnter(this);return previous;
        }
        public void NativeTickWithoutLandingClip()
        {
            ChangeState(CurrentState.Update(this,.016f));
            // Real LandState requests move_jump_end; GoToAnimation falls back
            // to idle if absent, so the next tick requests move_jump_end again.
            // Its animation-finished exit is never reached.
        }
    }
    public class Avatar:Character{}
}
class SpaceJumpLandingTests
{
    static int checks;
    static void Require(bool pass,string message){if(!pass)throw new Exception(message);checks++;}
    static void Main()
    {
        var a=new Magicka.GameLogic.Entities.Avatar();var jump=new SpaceJumpBridge();
        Require(jump.Update(a,true,true,true,.016f),"grounded Space must add a native jump impulse");
        Require(a.Body.JumpCount==1&&a.Body.LastImpulse.Y==6.25f,"physical jump preserved");
        a.Body.IsTouchingGround=false;a.NativeTickWithoutLandingClip();
        a.Body.TouchDown();for(int tick=0;tick<180;tick++)a.NativeTickWithoutLandingClip();
        Require(a.Body.AllowMove,"Space must not trap a grounded player in animation-locked LandState");
        Require(a.CurrentState is Magicka.GameLogic.Entities.CharacterStates.IdleState,"physical touchdown returns native idle");
        Require(!jump.Update(a,true,true,true,.016f),"held Space must not repeat");
        jump.Update(a,false,true,true,.016f);
        Require(!jump.Update(a,true,true,true,.016f),"cooldown enforced after touchdown");
        jump.Update(a,false,true,true,.5f);
        a.Body.Velocity=new Microsoft.Xna.Framework.Vector3(2,0,-1);
        Require(jump.Update(a,true,true,true,.016f),"Space works again after landing and release");
        Require(a.Body.LastImpulse.X==2&&a.Body.LastImpulse.Z==-1,"horizontal momentum retained");
        a.Body.TouchDown();a.NativeTickWithoutLandingClip();jump.Reset();a.ChangeState(new Magicka.GameLogic.Entities.CharacterStates.BusyState());
        Require(!jump.Update(a,true,true,true,.016f),"casting state cannot be overridden");
        a.ChangeState(Magicka.GameLogic.Entities.CharacterStates.MoveState.Instance);jump.Reset();
        a.Body.Movement=new Microsoft.Xna.Framework.Vector3(1,0,0);
        Require(jump.Update(a,true,true,true,.016f),"walking avatar may hop");
        a.Body.IsTouchingGround=false;a.NativeTickWithoutLandingClip();a.Body.TouchDown();a.NativeTickWithoutLandingClip();
        Require(a.CurrentState is Magicka.GameLogic.Entities.CharacterStates.MoveState&&a.Body.AllowMove,"walking state is not locked");
        a.Body.TouchDown();jump.Reset();Magicka.Network.NetworkManager.Instance.State=Magicka.Network.NetworkState.Server;
        Require(!jump.Update(a,true,true,true,.016f),"network games remain excluded");
        Magicka.Network.NetworkManager.Instance.State=Magicka.Network.NetworkState.Offline;
        jump.Reset();Require(!jump.Update(a,true,true,false,.016f),"UI-blocked input remains excluded");
        jump.Reset();a.Body.IsTouchingGround=false;Require(!jump.Update(a,true,true,true,.016f),"airborne repeat excluded");
        a.Body.TouchDown();jump.Reset();a.ChangeState(Magicka.GameLogic.Entities.CharacterStates.IdleState.Instance);
        Require(jump.Update(a,true,true,true,.016f),"new lifecycle hop accepted");
        a.Body.IsTouchingGround=false;
        for(int tick=0;tick<600;tick++)a.NativeTickWithoutLandingClip();
        Require(a.CurrentState is FirstPersonJumpState,"airborne state cannot time out into NPC landing or idle");
        jump.Update(a,false,false,true,.5f);jump.Reset();
        a.Body.TouchDown();a.NativeTickWithoutLandingClip();
        Require((a.CurrentState is Magicka.GameLogic.Entities.CharacterStates.IdleState||a.CurrentState is Magicka.GameLogic.Entities.CharacterStates.MoveState)&&a.Body.AllowMove,"touchdown works even after FPS off and helper reset");
        Require(jump.Update(a,true,true,true,.016f),"death-interruption hop accepted");
        a.Body.IsTouchingGround=false;a.Dead=true;a.NativeTickWithoutLandingClip();
        Require(a.CurrentState is Magicka.GameLogic.Entities.CharacterStates.DeadState&&!a.Body.AllowMove,"native death interrupts the FPS jump");
        a.Body.TouchDown();a.NativeTickWithoutLandingClip();
        Require(a.CurrentState is Magicka.GameLogic.Entities.CharacterStates.DeadState&&!a.Body.AllowMove,"touchdown cannot unlock native death");
        Console.WriteLine("PASS Space landing lifecycle: "+checks+" checks; no animation lock, repeated jumps and native guards");
    }
}
