# Magicka 1 — independent read-only IL and graphics QA

Audit date: 2026-11-08. The review inspected compiled binaries, the patcher, original game decompilation, actual XNA 3.1 assembly and Mono.Cecil metadata. Worker-2 neither launched Magicka nor installed, patched or rebuilt any executable. The only file written by this worker during this QA pass is this report.

## Pinned artifact snapshot

| File | SHA-256 | Meaning |
| --- | --- | --- |
| Magicka.exe.before_firstperson_v11042 | D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3 | Original 3,485,696-byte game, assembly version 1.10.4.2 |
| FirstPersonMod/dist/Magicka.FPS.staged.exe | DD4DE2C9CF46AB72E4012AE342249598927CDCCEC92286B1E6B6943A08359AE3 | Patched 3,497,984-byte x86 EXE |
| FirstPersonMod/dist/MagickaFirstPerson.dll | E7688A9784D6C4A70F895051FAF7FFDF5E9546C3680019392EE78934DAB6443F | 23,040-byte x86 runtime DLL |

During QA the prime agent installed a patched Magicka.exe and runtime DLL into the game root; the original executable was retained as the named backup above. The final observed root EXE and DLL hashes matched the staged pair. This installation was performed by another participant and was not part of this read-only audit. After installation, comparing current root Magicka.exe with staged would misleadingly show zero changes: the correct original comparator is Magicka.exe.before_firstperson_v11042.

## Structural verification

Using Mono.Cecil, 12,918 original method bodies were matched to the staged assembly by metadata token. Exactly the four intended methods differ in instruction count or declared maximum stack size:

| Method | Original → staged IL instructions | Declared MaxStack | Added hooks |
| --- | --- | --- | --- |
| KeyboardMouseController.Update(DataChannel,float) | 1,931 → 1,948 | 5 → 5 | 1 BeforeInput(object) at entry; 5 AfterInput(object,float) before all five returns |
| MagickCamera.Update(DataChannel,float) | 799 → 803 | 5 → 6 | 1 CameraPose(Camera,DataChannel,float) before base Camera.Update |
| Character.UpdateRenderData(DataChannel,BoundingSphere,float) | 1,145 → 1,149 | 9 → 9 | HideThirdPersonBody(object):bool, conditional branch to original body or return |
| Magicka.Game.Draw(GameTime) | 99 → 101 | 5 → 5 | HandsOverlay.Draw(object) immediately after RenderManager.RenderScene |

All nine imported calls were checked against actual public static methods and return/parameter types in the pinned DLL: **9/9 resolve, zero ABI mismatches**. There are no new method exception handlers; Game.Draw retains its three original finally handlers.

An independent Cecil-based forward control-flow and stack-depth analysis computed operand pushes and pops for every instruction, including call signatures, conditional/unconditional branches, branch targets, leave stack clearing, return stacks and separately seeded exception-handler entries. Observed results:

| Patched method | Instructions reached | Observed / declared maximum stack | EH | Underflows, invalid merges, nonempty return stacks |
| --- | --- | --- | --- | --- |
| Keyboard input Update | 1,948 / 1,948 | 5 / 5 | 0 | 0 |
| Gameplay camera Update | 803 / 803 | 6 / 6 | 0 | 0 |
| Character UpdateRenderData | 1,149 / 1,149 | 9 / 9 | 0 | 0 |
| Game.Draw | 101 / 101 | 5 / 5 | 3 finally | 0 |
| **Total** | **4,001 / 4,001** | **Within declared limits** | **3** | **0** |

The camera hook is correctly inserted when the original receiver, DataChannel and deltaTime triple is already on the stack. Loading the same triple for CameraPose temporarily requires depth six; the call consumes only that additional triple, leaving the original three arguments for PolygonHead.Camera.Update. The declared MaxStack=6 is sufficient. In the input method, every ret is preceded by the two argument loads plus call to AfterInput. Existing explicit branches to a ret are redirected to the injected load. No direct branch into a bare ret remains. The Character.UpdateRenderData hook leaves a balanced empty stack on both its early-return and normal paths. Game.Draw's extra hook is inside the existing graphics-device lock and does not alter its three monitor-finally regions.

**IL structural result: PASS.** This check demonstrates metadata and control-flow consistency. It is not a substitute for PEVerify or JIT execution; PEVerify was not present and the game was not launched by this auditor.

## Camera and XNA rendering

Vanilla MagickCamera.Update first computes follow-camera state, then overwrites its inherited Position and Fov, and finally calls PolygonHead.Camera.Update. The injected CameraPose runs after the vanilla position/FOV assignments and immediately before that base method. Base Camera.UpdateState regenerates the channel-indexed View, Projection, ViewProjection and BoundingFrustum from the FPS eye. RenderManager.RenderScene subsequently reads exactly that DataChannel's CameraState, including position and matrices for deferred shading, depth, culling, lighting and particles. Therefore the hook does not leave the rendered view/projection/frustum stale.

The default FOV is approximately 74.25 degrees, with near 0.15 and far 500 world units. These values satisfy XNA's perspective projection argument constraints; the yaw/pitch look vector is nonzero and pitch is clamped.

The game's logic-thread update and render-thread Draw use separate published DataChannel buffers. The hands hook executes after RenderManager.RenderScene, on the render thread while the original GraphicsDevice lock is held. RenderManager.Bloom selects the backbuffer using SetRenderTarget(0,null) before returning, so a final screen-space overlay is positioned to draw onto the backbuffer.

### Fixed critical defects discovered while source was changing

1. **WASD movement (fixed in final DLL).** An earlier RuntimeHooks source called Avatar.MouseMove() immediately before Avatar.UpdateMouseDirection(nonzero). Vanilla Avatar.UpdateMouseDirection resets movement to zero whenever mMove is true. The newer runtime instead calls MouseMoveStop(), provides horizontal aim and writes CharacterBody.Movement explicitly, restoring DesiredDirection for strafing. The old P0 was confirmed against decompiled game code, reported to prime, and was not retained in the final pinned DLL.
2. **HUD depth clipping (fixed in final DLL).** The first HandsOverlay emitted vertices with Z=+0.5 while projecting with Matrix.CreateOrthographicOffCenter(0,width,height,0,0,1). Independently decompiled installed XNA 3.1 Matrix.CreateOrthographicOffCenter has M33=1/(near-far)=-1, M43=0, so +0.5 maps to negative clip depth and makes all triangles invisible. The final source and DLL use vertex Z=-0.5, yielding clip depth +0.5. This correction was verified by decompiling the rebuilt runtime.
3. **Missing HandsOverlay during intermediate rebuild (fixed).** The patcher briefly referred to HandsOverlay.Draw before its class existed in the compiled DLL. The latest runtime contains the class, and all nine game import sites resolve.

### Remaining material runtime risks

- **P1 — inaccurate first-person eye position:** CameraPose uses Avatar.Position plus a fixed 1.55 world-unit vertical offset. Avatar.Position is a physics/entity position, not a verified eye bone. Eye height, model clipping, ground clearance and transitions must be tested against real character capsule geometry.
- **P1 — camera collision and tracking divergence:** The vanilla camera rebuilds four JigLibX collision planes from the newly modified FPS frustum; its original near clip was 105 and camera offset was (0,144,171). The FPS near plane 0.15 and eye inside the avatar can produce collision feedback. CameraPose also leaves the vanilla mCurrentPosition, mTargetPosition and AudioListener (located at GroundPosition plus 20 units) independent of the actual FPS viewpoint. MagickCamera.EyeOfTheBeholder remains a point 200 units along camera direction, potentially affecting special rendering assumptions.
- **P1 — crosshair and spell aim mismatch:** AfterInput updates Avatar.UpdateMouseDirection with a horizontal yaw vector, while CameraPose renders pitch as well. Vanilla KeyboardMouseController.GetMousePick intersects a ray with the horizontal plane at avatar height; upward/downward FPS aiming can therefore disagree with actual spell/interactable targeting. The current crosshair is primarily visual and requires a verified raycast-based aiming path for true free look.
- **P1 — input/render-thread race:** Mouse.SetPosition is called by BeforeInput on the logic thread while the draw thread samples Mouse.GetState inside its own input monitor. The recenter operation is not synchronized with the render-thread sample; mouse deltas can jitter, especially if the vanilla controller also moves the pointer to a locked target.
- **P1 — hiding the world model with mismatched activity guards:** HideThirdPersonBody checks enabled/remapped/local avatar, while CameraPose and HandsEnabled use additional pause, cutscene, focus, and draw-active guards. A temporary mode/UI transition can hide the local third-person body without drawing the FPS hands; verify state transitions and visibility.
- **P1 — viewmodel is provisional:** HandsOverlay renders simplified screen-space sleeve/hand/staff polygons, not the original 3D skinned arms and equipment. Device-reset behavior, effect disposal, render-state restoration and screenshot visibility remain untested. First overlay exception disables further hands rendering for the current process.
- **P1 — multiplayer and jump semantics:** SpaceJumpBridge deliberately blocks network jumps, while other camera and movement features can still run in multiplayer. Validate network authority and synchronization or explicitly limit initial FPS mode to offline play.

## Required live test before release

Run the installed EXE and matching DLL only under the prime's game-test workflow. Record startup success or missing-assembly/JIT exceptions, screenshot of the first-person camera with both hands/crosshair, continuous FPS movement W/A/S/D and diagonal speed, F8 restoration of all bindings, F9 hands toggle, each of eight elements and compound spell casting, high/low pitch aim versus impact, walls and elevated targets, jump impulse/landing, camera frustum collisions, focus loss, chat/dialogue/pause/cutscenes, gamepad and resolution/device reset. Monitor the mod log and XNA rendering exceptions. Check that the native third-person model remains visible to others when appropriate.

**Release status:** IL and hook ABI static QA PASS for the pinned pair; gameplay, mouse, camera collision, HUD visibility and spell aiming remain **NOT VERIFIED IN GAME**. Any new EXE/DLL hashes invalidate the pinned result and require rechecking the affected stage.

