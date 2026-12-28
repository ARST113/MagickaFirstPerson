# Magicka 1 v1.10.4.2: native Space-jump research (worker-3)

## Binary source pin

- Game binary: `D:\SteamLibrary\steamapps\common\Magicka\Magicka.exe`
- SHA-256: `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`
- Decompiled with local `FirstPersonMod/tools/ilspy/tools/net8.0/any/ilspycmd.dll`. All findings below refer to this binary; game was never run.
- Other inspected binary: `JigLibX.dll` (`JigLibX.Physics.Body.Velocity` public XNA Vector3 property).

## Exact native entry points and guards

1. `Magicka.GameLogic.Entities.Character` is `public abstract class`. Method `public void Jump(Microsoft.Xna.Framework.Vector3 iDelta, float iElevation)`: `../controls/Character.decompiled.cs:5070-5100`. It refuses entangled/dead characters, computes initial velocity using horizontal target displacement `sqrt(X²+Z²)`, target height `iDelta.Y`, angle **in radians** `iElevation` and physics gravity. Calls `CharacterBody.AddJump(result)`. If `iDelta.X == 0 && iDelta.Z == 0`, the normalization/ballistic formula divides by zero; native vertical-in-place Jump cannot be relied upon. Valid elevation must have nonzero cosine and a physically valid solution. The existing AI call in `JumpAbility.decompiled.txt:41-62` uses target offset and `mElevation`.
2. `Magicka.Physics.CharacterBody` is **internal class**. It exposes `public void AddJump(Microsoft.Xna.Framework.Vector3 iImpulse)`: `../controls/CharacterBody.decompiled.cs:300-309`. Conditions for acceptance: `!Owner.IsEntangled && mIsTouchingGround && !mIsLeavingGround && mAllowMove`. Upon acceptance it adds the vector to `mImpulse`, sets `mIsJumping=true`, `mIsLeavingGround=true`, then **sets Velocity to zero**. There is no jump timer or explicit native cooldown in this method. The internal body is obtained through `internal CharacterBody Character.CharacterBody`: `../controls/Character.decompiled.cs:1970`. An external assembly must use reflection or an internal-access shim.
3. `CharacterBody.IsJumping`, `IsTouchingGround`, `IsLeavingGround`, `AllowMove`, `IsFlying` are publicly accessible properties **of an internal type** (`../controls/CharacterBody.decompiled.cs:109-119,216-258`); the inherited `JigLibX.Physics.Body.Velocity` is public. `Character.IsLevitating` is public. Native gravity in `PhysicsManager.decompiled.txt:43-47` is `Vector3.Down * 9.82f * 2f`, giving `g=19.64` units/s². `6.25f` upward speed yields an ideal ballistic apex `6.25²/(2*19.64)=0.994` units above launch (without contacts/other forces).
4. Native ground detection is contact-dependent. Collision normals and ground timestamps are handled in `../controls/CharacterBody.decompiled.cs:460-525`; `AddExternalForces` in lines 597-736 marks `IsTouchingGround = (mTimeSinceGroundContact <= 0.2f || Owner.IsLevitating)`; starting a jump sets the timestamp to `0.3f`, clears ground touch and later clears `mIsLeavingGround`. On landing, `mIsJumping` resets to false. Consequently the physics permits approximately 0.2-second post-contact grace, while flying and levitating require separate prevention for a normal Space-jump. Walls, slope collision, fall damage and push/knockdown follow native JigLibX handlers; the helper never teleports or disables collision.
5. Native animation transitions: `Character.ChangeState(BaseState)` is public (`../controls/Character.decompiled.cs:3007-3017`). `JumpState` and `LandState` are internal singletons. `JumpState.OnEnter` disables `AllowMove` and `AllowRotate`, selecting `move_jump_up` or `move_jump_mid`; `JumpState.Update` returns `LandState.Instance` when `!CharacterBody.IsJumping` (`../controls/JumpState.decompiled.cs:27-60`). `LandState.Update` transitions to Idle/Move after landing animation (`LandState.decompiled.txt:27-59`). `IdleState` and `MoveState` then restore movement. **Sequence matters: first call `AddJump`, verify `IsJumping`, only then `ChangeState(JumpState.Instance)`**. Reversing the order makes native `AddJump` reject the request because `AllowMove=false`. The native `IdleState` and `MoveState` do **not** automatically change to `JumpState` based on `IsJumping`; helper explicitly initiates it.
6. Network restriction: `Magicka.Network.NetworkManager` is internal with public `Instance` and public `NetworkState State` (`NetworkManager.decompiled.txt:187-205,293-306`); the proof-of-concept requires `State == Offline`. `Character.Jump`'s server serialization (lines 5079-5082) writes `Param1F` twice (Y then Z), leaving `Param2F` unset, whereas remote `Character.NetworkAction` reads X/Y/Z from `Param0F/Param1F/Param2F` (lines 6856-6874). Direct `AddJump` bypasses native replication entirely. Multiplayer jumping needs a distinct network design and validation.
7. Space conflict: the stock `KeyboardMouseController` binds `KeyboardBindings.Boost` index 10 to `Keys.Space` (`../KeyboardMouseController.decompiled.cs:1255-1257`, `KeyboardBindings.decompiled.txt`), and game menus/dialogue explicitly use `Keys.Space` (`../KeyboardMouseController.decompiled.cs:238,286,301,348,379,423`). The FPS input integration must suppress/remap Boost and invoke the bridge only during active unlocked gameplay; preserve and restore the user's binding. The helper cannot consume the base controller's Space event by itself.

## Independent proof of concept

`SpaceJumpBridge.cs` is a standalone C# helper using reflection, with no compile-time Magicka/XNA dependency. Its `Update(character, spaceDown, firstPersonEnabled, gameplayInputAllowed, deltaSeconds)` handles Space rising edge, 0.30-second cooldown, offline/network guard, living/grounded/Idle-or-Move conditions, levitation/flying exclusions, and native `CharacterBody.AddJump`. The impulse includes the existing `Body.Velocity.X/Z` to preserve horizontal momentum, otherwise native `AddJump` would zero it; then transitions to the internal `JumpState`. It resolves nonpublic inherited `CharacterBody` explicitly through the type hierarchy.

Example integration sketch (execute on the game simulation thread, once per input update, before corresponding physics step):

```csharp
// Bridge is a persistent per-player instance; do not recreate each frame.
bool jumpStarted = spaceJumpBridge.Update(
    localAvatar, currentKeyboard.IsKeyDown(Keys.Space),
    fpsCameraEnabled,
    inActivePlay && !isPaused && !inCutscene && !chatOpen && !inputLocked,
    frameDeltaSeconds);
```

Caller must supply reliable game/UI flags, keep polling when disabled so Space-edge history is correct, and route the stock Boost binding separately. Currently air steering is not implemented by native character physics while `JumpState` holds `AllowMove=false`; initial X/Z velocity is preserved. Individual level collisions, hand animation visibility, post-jump camera positioning, and gameplay feel remain untested.

### Offline validation

From `D:\SteamLibrary\steamapps\common\Magicka` (PowerShell):

```powershell
& 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' /nologo /target:exe /out:.\FirstPersonMod\research\jump\SpaceJumpBridge.Tests.exe .\FirstPersonMod\research\jump\SpaceJumpBridge.cs .\FirstPersonMod\research\jump\SpaceJumpBridge.Tests.cs
& '.\FirstPersonMod\research\jump\SpaceJumpBridge.Tests.exe'
```

Result: **PASS, 22 structural assertions** against isolated mock `Avatar`, internal inherited `CharacterBody`, mock native `JumpState` and mock `NetworkManager`. Tests cover input edges, cooldown, offline/network, physical guards, transition ordering, basic inertia carry and cast-state isolation. These are schema/logic tests; runtime Magicka physics/animation integration requires a separately approved in-game QA.

SHA-256 of verified `SpaceJumpBridge.cs`: `AF5EDF8DD903378B8ADC8568D03B332A5A375E3684E3BC2BE69E2EE74A47EBE9`.

### Scope

All new work is contained inside `FirstPersonMod/research/jump/`; no changes to `Magicka.exe`, live mods, shared production source, Steam files, or game process.
