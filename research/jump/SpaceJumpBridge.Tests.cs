// Offline structural tests. Mocks model only the signatures and preconditions
// verified from Magicka.exe; they do not simulate JigLibX physics/collisions.
using System;
using FirstPersonMod.Research.Jump;

namespace Microsoft.Xna.Framework
{
    public struct Vector3
    {
        public float X, Y, Z;
        public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }
    }
}

namespace Magicka.Network
{
    public enum NetworkState { Offline, Server, Client }
    public sealed class NetworkManager
    {
        static readonly NetworkManager _instance = new NetworkManager();
        public static NetworkManager Instance { get { return _instance; } }
        public NetworkState State { get; set; }
    }
}

namespace Magicka.GameLogic.Entities.CharacterStates
{
    public abstract class BaseState { public virtual void OnEnter(Magicka.GameLogic.Entities.Character c) { } }
    public sealed class IdleState : BaseState { }
    public sealed class MoveState : BaseState { }
    public sealed class BusyState : BaseState { }
    internal sealed class JumpState : BaseState
    {
        static readonly JumpState _instance = new JumpState();
        public static JumpState Instance { get { return _instance; } }
        public override void OnEnter(Magicka.GameLogic.Entities.Character c) { c.Body.AllowMove = false; }
    }
}

namespace Magicka.GameLogic.Entities
{
    using Microsoft.Xna.Framework;
    using Magicka.GameLogic.Entities.CharacterStates;

    internal class MockBody
    {
        public bool IsTouchingGround { get; set; }
        public bool IsJumping { get; set; }
        public bool IsLeavingGround { get; set; }
        public bool IsFlying { get; set; }
        public bool AllowMove { get; set; }
        public Vector3 Velocity { get; set; }
        public int JumpCount;
        public Vector3 LastJump;
        public MockBody() { IsTouchingGround = true; AllowMove = true; }
        public void AddJump(Vector3 impulse)
        {
            if (!IsTouchingGround || IsLeavingGround || !AllowMove) return;
            LastJump = impulse;
            JumpCount++;
            IsJumping = true;
            IsLeavingGround = true;
        }
    }

    // Nonpublic property on BASE type deliberately checks inherited reflection resolution.
    public class Character
    {
        internal MockBody CharacterBody { get { return Body; } }
        internal MockBody Body = new MockBody();
        public bool Dead { get; set; }
        public bool IsEntangled { get; set; }
        public bool IsLevitating { get; set; }
        public BaseState CurrentState { get; private set; }
        public Character() { CurrentState = new IdleState(); }
        public BaseState ChangeState(BaseState state)
        {
            BaseState old = CurrentState;
            CurrentState = state;
            state.OnEnter(this);
            return old;
        }
        public void Land()
        {
            Body.IsJumping = false;
            Body.IsLeavingGround = false;
            Body.IsTouchingGround = true;
            Body.AllowMove = true;
            CurrentState = new IdleState();
        }
        public void Busy() { CurrentState = new BusyState(); }
    }

    public sealed class Avatar : Character { }
}

public static class SpaceJumpBridgeTests
{
    static int _count;

    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAILED: " + name);
        _count++;
    }

    public static int Main()
    {
        Magicka.Network.NetworkManager.Instance.State = Magicka.Network.NetworkState.Offline;
        SpaceJumpBridge bridge = new SpaceJumpBridge();
        Magicka.GameLogic.Entities.Avatar player = new Magicka.GameLogic.Entities.Avatar();
        Check(!bridge.Update(player, true, false, true, .016f), "FPS disabled");
        Check(!bridge.Update(player, true, true, true, .016f), "no trigger on held Space");
        bridge.Update(player, false, true, true, .016f);
        Check(!bridge.Update(player, true, true, false, .016f), "gameplay blocked");
        Check(player.Body.JumpCount == 0, "blocked did not add jump");

        bridge.Update(player, false, true, true, .016f);
        Magicka.Network.NetworkManager.Instance.State = Magicka.Network.NetworkState.Server;
        Check(!bridge.Update(player, true, true, true, .016f), "network games disabled");
        Check(player.Body.JumpCount == 0, "network did not add jump");
        Magicka.Network.NetworkManager.Instance.State = Magicka.Network.NetworkState.Offline;

        bridge.Update(player, false, true, true, .016f);
        player.Body.IsTouchingGround = false;
        Check(!bridge.Update(player, true, true, true, .016f), "airborne blocked");
        player.Body.IsTouchingGround = true;
        bridge.Update(player, false, true, true, .016f);
        Check(bridge.Update(player, true, true, true, .016f), "grounded jump accepted");
        Check(player.Body.JumpCount == 1 && player.Body.LastJump.X == 0f &&
              player.Body.LastJump.Y == 6.25f && player.Body.LastJump.Z == 0f,
              "vertical impulse via native AddJump signature");
        Check(player.CurrentState.GetType().Name == "JumpState" && !player.Body.AllowMove,
              "native state transition locks movement after AddJump");
        Check(!bridge.Update(player, true, true, true, .016f), "held Space not repeated");

        player.Land();
        bridge.Update(player, false, true, true, .016f);
        Check(!bridge.Update(player, true, true, true, .016f), "cooldown after landing");
        bridge.Update(player, false, true, true, .40f);
        player.Body.Velocity = new Microsoft.Xna.Framework.Vector3(2f, 0f, -1f);
        Check(bridge.Update(player, true, true, true, .016f), "jump reenabled after cooldown + release + landing");
        Check(player.Body.JumpCount == 2, "only two impulses");
        Check(player.Body.LastJump.X == 2f && player.Body.LastJump.Z == -1f,
            "walking jump carries horizontal velocity into new impulse");

        bridge.Reset();
        player.Land();
        player.Busy();
        Check(!bridge.Update(player, true, true, true, .016f), "no forced transition from casting/busy");
        bridge.Reset();
        player.Land();
        player.Dead = true;
        Check(!bridge.Update(player, true, true, true, .016f), "dead blocked");
        bridge.Reset();
        player.Dead = false;
        player.IsEntangled = true;
        Check(!bridge.Update(player, true, true, true, .016f), "entangled blocked");
        bridge.Reset();
        player.IsEntangled = false;
        player.Body.AllowMove = false;
        Check(!bridge.Update(player, true, true, true, .016f), "movement-locked blocked");
        bridge.Reset();
        player.Body.AllowMove = true;
        player.Body.IsLeavingGround = true;
        Check(!bridge.Update(player, true, true, true, .016f), "leaving-ground blocked");
        bridge.Reset();
        player.Body.IsLeavingGround = false;
        player.IsLevitating = true;
        Check(!bridge.Update(player, true, true, true, .016f), "levitating blocked");
        bridge.Reset();
        player.IsLevitating = false;
        player.Body.IsFlying = true;
        Check(!bridge.Update(player, true, true, true, .016f), "flying blocked");
        Console.WriteLine("PASS: " + _count + " offline structural assertions");
        return 0;
    }
}
