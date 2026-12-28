# Magicka 1: reverse engineering of controls, magic, jumping and camera

**Source pin.** Installed `D:\SteamLibrary\steamapps\common\Magicka\Magicka.exe`, managed assembly `Magicka, Version=1.10.4.2`, SHA-256 `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3` (verified on 2026-11-08). Decompiled with ILSpy 9.1.0.7988, independently enumerated with Mono.Cecil 0.11.6 and verified against Cecil method bodies. All observations below are static evidence. **Gameplay, runtime patching and load order are not yet experimentally verified.** No installed EXE, DLL or production mod files were modified.

## Definitive gameplay entry points

| Exact managed member signature | Verified role |
|---|---|
| `System.Void Magicka.GameLogic.GameStates.PlayState::Update(PolygonHead.DataChannel,System.Single)` | Calls `UpdatePhysics`, AI, entity updates and **then** `ControlManager.Instance.HandleInput` (decompiled lines 2150–2235); input sets movement state for the **following** physics tick, as in vanilla. |
| `System.Void Magicka.GameLogic.Controls.ControlManager::HandleInput(PolygonHead.DataChannel,System.Single)` | Updates XInput controllers, DirectInput controllers, then `mMenuController.Update` (`ControlManager.decompiled.cs`, lines 168–180). |
| `System.Void Magicka.GameLogic.Controls.KeyboardMouseController::Update(PolygonHead.DataChannel,System.Single)` | Reads `Magicka.CoreFramework.CoreGame.Game.Instance.KeyboardState` and `.MouseState`; checks focus, chat, cutscenes and interactions; drives local Avatar, including all elemental shortcuts (`KeyboardMouseController.decompiled.cs`, lines 157–815). |
| `Magicka.GameLogic.Player Magicka.GameLogic.Player::get_Local()` | Local player selector. `Player` also exposes `get_Avatar()` and internal `get_Controller()`. |
| `Magicka.GameLogic.Entities.Avatar Magicka.GameLogic.Player::get_Avatar()` | Local controlled character. |
| `Magicka.Graphics.MagickCamera Magicka.GameLogic.GameStates.PlayState::get_Camera()` | Current scene camera cast to MagickCamera (`PlayState.decompiled.cs`, line ~991). |
| `System.Boolean Magicka.GameLogic.Controls.ControlManager::get_IsInputLimited()` | Global input locking, including cutscenes/dialogue. |
| `System.Boolean Magicka.GameLogic.Controls.ControlManager::IsPlayerInputLocked(System.Int32)` | Local player-specific input lock. |

`GameStateManager.Instance.CurrentState as PlayState`, `Game.Instance.Focused`, `Player.Playing`, `PlayState.IsInCutscene`, `NetworkChat.Instance.Active`, `ControlManager.Instance.IsInputLimited` and `IsPlayerInputLocked(player.ID)` are relevant guards already present in vanilla input control; any first-person input layer needs equivalent guards.

## Current keyboard and mouse layout: hard conflicts with WASD

`Magicka.KeyboardBindings` enum entries are indexed in `KeyboardMouseController.mKeyboardBindings` and set by `KeyboardMouseController.LoadDefaults()`. Vanilla defaults verified in decompiled source lines 1232–1268 and the exact Cecil instructions at `selected_il.txt:5307–5415`:

| Binding / action | Default input | Enum index |
|---|---|---:|
| Water | Q | 0 |
| Life | W | 1 |
| Shield | E | 2 |
| Cold | R | 3 |
| Lightning | A | 4 |
| Arcane | S | 5 |
| Earth | D | 6 |
| Fire | F | 7 |
| Cast (`Force`/`Area` depending on Shift) | right mouse button | 8 |
| CastSelf | middle mouse button | 9 |
| Boost | Space | 10 |
| Move / context interaction | left mouse button | 11 |
| Block | LeftControl | 12 |
| Shift (modifies cast / melee) | LeftShift | 13 |
| Inventory | Tab | 14 |
| PrevMagick / NextMagick | scroll up / down | 15 / 16 |

**There is no `KeyboardBindings.Jump` entry.** `Space` is already a Boost action. Directly reading WASD while leaving vanilla bindings active will conjure Life/Lightning/Arcane/Earth on movement edges. Binding Space to jumping without remapping Boost creates double activation. `KeyboardMouseController.SetKey(Magicka.KeyboardBindings, Microsoft.Xna.Framework.Input.Keys)` is **public** and writes the shared static binding array (`KeyboardMouseController.decompiled.cs:1221–1225`); this method does **not** itself persist to `SaveManager`. `KeyboardMouseController.GetBinding(Magicka.KeyboardBindings)` is assembly-visible. Changing these bindings affects all keyboard/mouse controller consumers: retain and restore original values when turning the mode off; do not invoke `LoadDefaults()` as a restore mechanism because it also overwrites saved default keybindings.

## Character movement: exact signatures and dataflow

| Exact signature | Behavior proven by code |
|---|---|
| `System.Void Magicka.GameLogic.Entities.Avatar::MouseMove()` | Sets `mMove = true`; distinct from actual world-space velocity. |
| `System.Void Magicka.GameLogic.Entities.Avatar::MouseMoveStop()` | Sets `mMove = false`. |
| `System.Void Magicka.GameLogic.Entities.Avatar::UpdateMouseDirection(Microsoft.Xna.Framework.Vector2,System.Boolean)` | Converts XY mouse-to-world-plane direction into XZ world vector, maintains `mDesiredInputDirection`, and writes `CharacterBody.Movement`; respects global/per-player input lock, charms, panic etc. |
| `System.Void Magicka.GameLogic.Entities.Avatar::UpdatePadDirection(Microsoft.Xna.Framework.Vector2,System.Boolean)` | Alternate gamepad direction path, sets `mDesiredInputDirection` and character movement, respecting locks. |
| `Microsoft.Xna.Framework.Vector3 Magicka.GameLogic.Entities.Avatar::get_DesiredInputDirection()` | Internal aim/direction state (distinct from Body.Movement). |
| `Magicka.Physics.CharacterBody Magicka.GameLogic.Entities.Character::get_CharacterBody()` | The character's specialized JigLibX body. |
| `System.Void Magicka.Physics.CharacterBody::set_Movement(Microsoft.Xna.Framework.Vector3)` | Zeroes Y, normalizes directions exceeding unit magnitude and updates `mDesiredDirection`; values below threshold stop movement. |
| `System.Void Magicka.Physics.CharacterBody::set_DesiredDirection(Microsoft.Xna.Framework.Vector3)` | Selects separate horizontal facing direction (normalized, nonzero); useful after setting strafe movement. |
| `System.Void Magicka.Physics.CharacterBody::AddExternalForces(System.Single)` | Actual physics integration, including ground contact, velocity, terrain/surface friction, movement gating and gravity. |

The vanilla movement direction derives from `KeyboardMouseController.GetMousePick(ref Matrix, ref Point, ref MouseState, out Vector3)` and `Avatar.UpdateMouseDirection`, which intersects a ray from the screen cursor with the **horizontal plane at avatar Y** (`KeyboardMouseController.decompiled.cs:899–929`). Movement is initiated through left-mouse `MouseMove()` / `MouseMoveStop()` and subject to `mInteractMoveLock`. Camera-space WASD must bypass this mouse-to-ground-plane method; it becomes unstable with horizontal first-person look rays.

`CharacterBody.Movement` works in world space on the **XZ plane**. For first-person navigation, compute yaw-relative world forward and right axes, combine them according to WASD, normalize diagonals, set `CharacterBody.Movement = moveVector`, then restore `CharacterBody.DesiredDirection = lookForwardXZ` so strafe does not rotate the avatar toward the strafing direction. `CharacterBody.AddExternalForces` uses `Movement * MaxVelocity * SpeedMultiplier` only while on ground and `AllowMove` is true; collision and water/ice/grease are retained by using the body rather than direct position/transform writes. While casting, different character states can disable movement/rotation: respect `AllowMove` and `AllowRotate` rather than overriding them. Verify any desired airborne steering separately (vanilla ground movement is applied in the grounded branch).

`Magicka.GameLogic.Entities.CharacterStates.MoveState::OnEnter(Character)` enables `CharacterBody.AllowMove` and `.AllowRotate`. `MoveState::Update(Character,float)` transitions into attack, block, cast/charge and idle states depending on active actions/velocity; overwriting character animation or bypassing the state machine is unnecessary for WASD.

## Complete elemental spell pathway

The following existing `Avatar` methods are **internal**, with no arguments and exact return type `System.Void`; all were located in Cecil and decompiled:

```text
System.Void Magicka.GameLogic.Entities.Avatar::ConjureWater()
System.Void Magicka.GameLogic.Entities.Avatar::ConjureLife()
System.Void Magicka.GameLogic.Entities.Avatar::ConjureShield()
System.Void Magicka.GameLogic.Entities.Avatar::ConjureCold()
System.Void Magicka.GameLogic.Entities.Avatar::ConjureLightning()
System.Void Magicka.GameLogic.Entities.Avatar::ConjureArcane()
System.Void Magicka.GameLogic.Entities.Avatar::ConjureEarth()
System.Void Magicka.GameLogic.Entities.Avatar::ConjureFire()
System.Void Magicka.GameLogic.Entities.Avatar::HandleCombo(Magicka.ControllerDirection)
System.Void Magicka.GameLogic.Entities.Avatar::Attack()
System.Void Magicka.GameLogic.Entities.Avatar::AttackRelease()
System.Void Magicka.GameLogic.Entities.Avatar::ForcePressed()
System.Void Magicka.GameLogic.Entities.Avatar::ForceReleased()
System.Void Magicka.GameLogic.Entities.Avatar::AreaPressed()
System.Void Magicka.GameLogic.Entities.Avatar::AreaReleased()
System.Void Magicka.GameLogic.Entities.Avatar::Special()
System.Void Magicka.GameLogic.Entities.Avatar::SpecialRelease()
System.Void Magicka.GameLogic.Entities.Avatar::Boost()
System.Void Magicka.GameLogic.Entities.Avatar::CastSpell(System.Boolean,System.String)
System.Void Magicka.GameLogic.Entities.Avatar::CombineSpell()
System.Boolean Magicka.GameLogic.Entities.Avatar::CastButton(Magicka.GameLogic.Spells.CastType)
```

`KeyboardMouseController.Update` first checks `mElements.CanCast(Elements.<element>)`, then calls the corresponding `Conjure*()`, followed by `mElements.Cooldown(Elements.<element>)` (`KeyboardMouseController.decompiled.cs:774–813`). `Conjure*` uses a pair of `ControllerDirection` values into `Avatar.HandleCombo`, then `SpellManager.Instance.HandleCombo(player)` and `TryAddToQueue(..., 5, ref spell)`. This preserves the **five-element queue, opposites, status self-damage, magick interpretation and network ConjureElement messages**. Directly calling `Conjure*` from a new input layer would omit the controller's elemental cooldown unless separately reimplemented.

Additional signatures:

```text
Magicka.GameLogic.Spells.Spell Magicka.GameLogic.Spells.SpellManager::HandleCombo(Magicka.GameLogic.Player)
System.Boolean Magicka.GameLogic.Spells.SpellManager::TryAddToQueue(Magicka.GameLogic.Player,Magicka.GameLogic.Entities.Character,Magicka.StaticList`1<Magicka.GameLogic.Spells.Spell>,System.Int32,Magicka.GameLogic.Spells.Spell&)
Magicka.GameLogic.Spells.Spell Magicka.GameLogic.Spells.SpellManager::Combine(Magicka.StaticList`1<Magicka.GameLogic.Spells.Spell>)
System.Boolean Magicka.GameLogic.Spells.SpellManager::IsMagickAllowed(Magicka.GameLogic.Player,Magicka.GameLogic.GameStates.GameType,Magicka.GameLogic.Spells.MagickType)
System.Void Magicka.GameLogic.Spells.SpellManager::Update(PolygonHead.DataChannel,System.Single,Magicka.GameLogic.GameStates.PlayState)
```

To retain the original magic pipeline, the simplest first implementation should remap **eight elements to number keys 1–8** using `KeyboardMouseController.SetKey`, remap Boost away from Space, and leave vanilla mouse cast/self-cast handlers intact. This gives all eight elements, compound spells, magicks, self-cast, ward/weapon charged spells, cooldown and network behavior without reproducing spell internals. Later add configurable bindings; do not overwrite the user's saved control preferences.

Note that vanilla **LMB = movement / interaction / attack** and **RMB = force/area casting**. A first-person mouse scheme needs to explicitly handle LMB attack/interaction independently, with release matching `AttackRelease`; preserve `Special`/`SpecialRelease` and `ForcePressed`/`ForceReleased`, `AreaPressed`/`AreaReleased` pairing. A naïve replacement of the entire `KeyboardMouseController.Update` would also disable interaction, UI, chat, inventory, timing and spell cooldowns.

## Jump and collision

| Exact signature | Verified mechanics |
|---|---|
| `System.Void Magicka.GameLogic.Entities.Character::Jump(Microsoft.Xna.Framework.Vector3,System.Single)` | Projectile/ballistic jump toward target delta, with elevation angle and gravity-based speed; dispatches `ActionType.Jump` on server before applying impulse. Intended for scripted, AI or action jumps, not a straight vertical jump with zero horizontal displacement. |
| `System.Void Magicka.Physics.CharacterBody::AddJump(Microsoft.Xna.Framework.Vector3)` | Applies a velocity impulse, marks `mIsJumping`, `mIsLeavingGround`, clears previous velocity. Aborts if entangled, not on ground, already leaving ground, or movement disabled. |
| `System.Boolean Magicka.Physics.CharacterBody::get_IsTouchingGround()` | Physics ground contact, with a grace period determined by `mTimeSinceGroundContact` (up to 0.2 s) or levitation. |
| `System.Boolean Magicka.Physics.CharacterBody::get_IsJumping()` | Active jump flag, cleared when grounded in `AddExternalForces`. |
| `System.Boolean Magicka.Physics.CharacterBody::get_AllowMove()` | State-machine gate respected by AddJump. |
| `System.Void Magicka.Physics.CharacterBody::ProcessCollisionPoints(System.Single)` | Collision and ground contact update through JigLibX. |
| `System.Void Magicka.Physics.CharacterBody::AddExternalForces(System.Single)` | Applies pending impulse and normal gravity; clears `IsLeavingGround` following takeoff. |
| `System.Void Magicka.GameLogic.Entities.CharacterStates.JumpState::OnEnter(Magicka.GameLogic.Entities.Character)` | Plays `Animations.move_jump_up` or `move_jump_mid`, but sets `AllowMove=false`, `AllowRotate=false`. |
| `Magicka.GameLogic.Entities.CharacterStates.BaseState Magicka.GameLogic.Entities.CharacterStates.JumpState::Update(Magicka.GameLogic.Entities.Character,System.Single)` | Plays jump-down animation on descent and transitions to `LandState` once no longer jumping. |

**Proposed first-person jump:** edge-trigger Space, only for local active avatar while focused and not input locked, guard `!Dead`, `!IsEntangled`, `CharacterBody.AllowMove`, `CharacterBody.IsTouchingGround`, `!CharacterBody.IsLeavingGround`, then call `CharacterBody.AddJump(new Vector3(0, v, 0))`. Choose velocity `v` from an intentional jump-height target and runtime `PhysicsManager.Instance.Simulator.Gravity.Y`: `v = sqrt(2 * -gravityY * jumpHeight)`, with sanity bounds. This is a direct upward impulse, unlike `Character.Jump` which normalizes horizontal delta and requires nonzero horizontal distance. For animation, experiment with `JumpState` only **after** impulse; its entry method deliberately disables moving and rotation while jumping. Follow ground-collision and landing updates in live test and keep gravity/skin enabled. Avoid injecting transforms, or relying on a guessed impulse magnitude.

## Camera structure relevant to control/aim

```text
Magicka.Graphics.MagickCamera : PolygonHead.Camera
System.Void Magicka.Graphics.MagickCamera::.ctor(Microsoft.Xna.Framework.Vector3,Microsoft.Xna.Framework.Vector3,Microsoft.Xna.Framework.Vector3,System.Single,System.Single,System.Single,System.Single)
System.Void Magicka.Graphics.MagickCamera::Update(PolygonHead.DataChannel,System.Single)
System.Void Magicka.Graphics.MagickCamera::Follow(Magicka.GameLogic.Entities.Entity)
System.Void Magicka.Graphics.MagickCamera::AttachPlayers(Magicka.GameLogic.Entities.Character)
System.Void Magicka.Graphics.MagickCamera::SetPosition(Microsoft.Xna.Framework.Vector3,System.Boolean)
Microsoft.Xna.Framework.Vector3 Magicka.Graphics.MagickCamera::get_GroundPosition()
Microsoft.Xna.Framework.Vector3 Magicka.Graphics.MagickCamera::get_EyeOfTheBeholder()
System.Boolean Magicka.Graphics.MagickCamera::get_CollisionEnabled()
System.Void Magicka.Graphics.MagickCamera::set_CollisionEnabled(System.Boolean)
System.Void Magicka.Graphics.MagickCamera::set_LockInput(System.Boolean)
```

In vanilla, `MagickCamera.Update` uses follow-player center, entity follow, camera snapping, zoom and collision, then sets `base.Position = mCurrentPosition + CAMERAOFFSET` and `base.Fov = DEFAULTFOV / mMagnification` **each update**. The static constants are `CAMERAOFFSET = new Vector3(0f,144f,171f)` and `DEFAULTFOV = radians(5f)` (`MagickCamera.decompiled.cs:606–607, 927–928`); the constructor calls `Set(CAMERAOFFSET, Vector3.Forward, Vector3.Up, ...)`. First-person mode therefore needs a per-frame orientation/eye-position override integrated before base-camera view/frustum refresh; setting camera position once at initialization will be overwritten. Aim/hit tests currently use the mouse ray from `GetMousePick` plus the ground-plane intersection; when looking horizontally, the ground-plane intersection can be absent, so aiming/crosshair must use the camera forward ray and entity collision segments independently from ground-plane movement.

Rendering visible hands requires examining `Avatar` model skeleton/animation and render stage; camera placement alone does not guarantee visible arms. This is an asset/render research item, outside this controls-only analysis.

## Safe implementation order for the main agent

1. Add a reversible, opt-in managed patch module (Harmony or an equivalent game-loader integration, after confirming runtime injection). Verify the assembly SHA/version on startup. Prefer patching an existing managed input/frame callback to redirect behavior, without binary-writing `Magicka.exe`.
2. In single-player `PlayState` with local active avatar, temporarily remap QWER/ASDF elemental bindings to 1–8 and Boost to an unoccupied key using existing `SetKey`. Restore original binding array when FPS mode exits; preserve the user's saved mapping. Do not trigger elemental operations twice.
3. Inject WASD using `Game.Instance.KeyboardState` and a **postfix on** `ControlManager.HandleInput(DataChannel,float)`: vanilla mouse direction changes happen in the input handler; the postfix can impose camera-yaw movement **for the next physics tick**, consistent with vanilla's `PlayState.Update` sequence (`UpdatePhysics` → `UpdateEntitiesA` → `ControlManager.HandleInput`). Verify data-channel scheduling and avoid input injection while `iDeltaTime=0` in a live run. Set movement and then facing independently, and gate on focused, chat, cutscene, paused, input-limited, player-locked, dead, entangled, and AllowMove/AllowRotate status. For aiming, update `Avatar`'s `mDesiredInputDirection` via an appropriate existing direction method or a narrowly scoped field patch, while checking it does not rewrite Movement after the WASD override.
4. Hook Space with rising-edge handling in that same gameplay callback and apply ground-checked `AddJump`. Confirm expected animation/landing and tune jump height from actual runtime gravity. Guard against repeated jump while held.
5. Separately patch camera mode with orientation, pitch, eye height and frustum coherency; implement crosshair ray/interaction replacing the ground-plane assumption; check spell targeting, melee, doors, NPC interactions and UI cursor compatibility.
6. Run a test matrix with Q/W/E/R/A/S/D/F replacement bindings, consecutive elemental combinations, self/area/force/weapon casting, game chat and pause, WASD diagonal speed, facing during strafe, jump collision and landing, cutscenes, save/load, focus loss, and disabling/re-enabling the mod. Multiplayer only after verifying synchronization and authority of the new movement/jump semantics.

## Reproducible supporting evidence

`extract_metadata.ps1` can be invoked via:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\research\controls\extract_metadata.ps1
```

It reads the installed assembly, uses `FirstPersonMod/tools/cecil/lib/net40/Mono.Cecil.dll`, and regenerates `signatures.txt` (85 selected relevant type definitions and their field/method signatures), `selected_il.txt` (selected IL instruction bodies and offsets) and `related_calls.tsv` (reference/call-site evidence). Additional owned ILSpy outputs under `research/controls/*.decompiled.cs` contain the exact retrieved type implementations; the previously generated read-only `research/KeyboardMouseController.decompiled.cs` and `research/MagickCamera.decompiled.cs` were also inspected. All decompilation artifacts remain **local for research** and should not be redistributed as source code. No runtime validation occurred in this research assignment.
