# Native hands / equipped staff — isolated on-render-thread candidate

**Status: built successfully against the user's installed Magicka 1 / XNA 3.1; not hooked, not launched, not visually verified.** The production `src/HandsOverlay.cs` still contains an opt-in provisional 2D arm/staff overlay. This research intentionally does not modify or replace the production source, `Magicka.exe`, patcher, `dist`, or game configuration.

## Source and standalone entry points

| File within `FirstPersonMod/research/hands` | Function |
|---|---|
| `NativeGeometryProbe.cs` | `public static void NativeGeometryProbe.OnRender(object game)`, independent on-render-thread diagnostics without drawing. `Capture(Avatar, GraphicsDevice)` obtains actual geometry/skin/equipment evidence. |
| `NativeHandsCandidate.cs` | `public static void NativeHandsCandidate.Draw(object game)`, diagnostic plus optional genuine native mesh draw. Default `ProbeOnly = true`, so it **cannot draw until runtime evidence is inspected**. There is also `Draw(Avatar, GraphicsDevice)` when the caller already has an initialized local avatar. |
| `NativeArmSubsetTrial.cs` | Read-only original avatar vertex/index buffer parsing and hand-bone triangle extraction; owns a **new private subset index buffer** and a separate XNAnimation forward skinned shader. It does not mutate original content resources or the game's bone matrices. |
| `NativeStaffTrial.cs` | Real `Equipment[1].Item.Model` mesh forward draw, reading its original diffuse material and vertex/index buffers. No synthetic/stylized staff geometry. |
| `NativeHandsTrial.bundle.dll` | **Isolated four-source trial assembly**, not copied into the game or referenced by the live patcher. |

## Exact render-thread integration contract for the prime

This worker did **not** install a hook. The exact integration site is `Magicka.Game.Draw(GameTime)`, immediately following the existing call:

```csharp
RenderManager.Instance.RenderScene(currentState.Scene, nextChannelToRender,
    ref gameTime, iPersistentScene);
// IN EXPERIMENTAL/TEST-ONLY BUILD, prime may call ONE of:
FirstPersonMod.Research.Hands.NativeGeometryProbe.OnRender(this); // probe only
// OR:
FirstPersonMod.Research.Hands.NativeHandsCandidate.Draw(this); // probe + optional renderer
base.Draw(gameTime);
```

As verified in `research/graphics/Magicka.Game.decompiled.cs:669-713`, the call runs under `lock(base.GraphicsDevice)`, so both the GPU GetData diagnostic and eventual rendering occur on the correct XNA thread. The caller must link or load `NativeHandsTrial.bundle.dll` into the **same** game AppDomain (a file left in `research/hands` is not automatically loaded). No user-facing game edit, patch or launch has been executed here. The experimental hook must be wired by the prime in its own zone.

**Safe first phase:** leave `NativeHandsCandidate.ProbeOnly = true`. The first active first-person frame writes `NativeHandsProbe.log` (default `AppDomain.CurrentDomain.BaseDirectory`; override with `NativeGeometryProbe.SetLogPath(...)`). The report includes thread ID, model/skeleton information, actual left/right attachment matrices and names, per-bone parent hierarchy, joint-derived left/right arm subset, genuine attached `Equipment[0]` weapon and `Equipment[1]` staff model and transforms, source shaders, vertex declaration, `StreamOffset`, `BaseVertex`, `BufferUsage`, original buffer byte counts, and **real GPU buffer `GetData` outcome**, with exception type and message on failure. The probe caches avatar/model/device identity to avoid a repeated readback or repeated detailed logs on every draw.

**Explicit experimental draw phase:** only after reviewing the probe output, set `NativeHandsCandidate.ProbeOnly = false` in the prime's test setup. This attempts `NativeArmSubsetTrial.TryCreate` once per live avatar/model and `NativeStaffTrial.TryCreate` once per equipped staff model. Both original arm subsets must have at least 12 triangles, and `RequireEquippedStaff = true` rejects a missing/unsupported staff. Unknown vertex formats, missing joint indices, GPU readback errors and missing original item shader cause a descriptive `NATIVE BLOCKED:` entry and **no invented fallback geometry**. The candidate keeps native resources private, catches exceptions, disables itself after a draw failure and exposes `Reset()` for explicit render-thread cleanup on scene exit or graphics device reset.

**Rendering mathematics:** `SkinnedModelBasicEffect.SetTechnique(Technique.NonDeffered)` binds the original model's skin matrices/UV/material for real forearms and palms; source mats are unmodified. Current viewmodel matrix is `Inverse(avatar.GetOrientation()) * RotationY(ViewmodelYawRadians) * Translation(ViewmodelOffset)`, with independent perspective projection. The staff uses its real `Item.Transform` multiplied by the same viewmodel matrix. All exposed placement numbers are intentionally marked **unverified calibration values**, not standard first-person poses. The candidate draws native staff first, then arms, preserves important XNA 3.1 device states and never intercepts spell input or modifies weapon physics.

## Source-verified feasibility and explicit unknowns

1. **Original animated model is accessible:** `Character.Model` is a public `XNAnimation.SkinnedModel`, with `Model.Model.Meshes[*].MeshParts[*]` and `SkinnedModel.SkeletonBones`. `Character.AnimationController.SkinnedBoneTransforms` exists and consists of the `inverseBindPose * absoluteAnimatedWorldTransform` skin matrices (decompiled `XNAnimation.Controllers.AnimationController.UpdateAbsoluteBoneTransforms`). `Character:4452-4457` renders actual vertex/index buffers using `SkinnedModelBasicEffect` origin materials; the game body lives in world space.
2. **Actual hand bone start indices are available:** `Character.mLeftHandJoint` and `mRightHandJoint` (`Character:1432-1438`) are `Magicka.GameLogic.Entities.BindJoint`, with public `mIndex`, populated from `CharacterTemplate` (`:3245`). The experiment reads these read-only fields, gathers each wrist/hand bone, the first two ancestors and child finger bones, and prints their *actual* names before filtering; no hardcoded bone names required.
3. **Actual staff/weapon is available:** `Character.Equipment` is public (`Character:2317`), slot 0 is weapon and slot 1 staff (`Avatar.Initialize`). `Character:4118-4134` shows the engine sets `Item.Transform = GetItemAttachOrientation(slot)` each update and continues spell orb/weapon transforms; this is the real mesh attachment that the candidate reuses. `Pickable.Model` is the original item mesh. It uses `PolygonHead.Effects.RenderDeferredEffect` in world pass; `RenderDeferredEffect.DiffuseTexture0` and `DiffuseColor0` provide a provisional forward material for real staff geometry, with known differences from the deferred original.
4. **Original XNB vertex/index buffers are not automatically write-only.** Direct decompilation of the installed `Microsoft.Xna.Framework.dll` **v3.1.0.0**, `Microsoft.Xna.Framework.Content.VertexBufferReader.Read`, shows `new VertexBuffer(input.GraphicsDevice, num, BufferUsage.None)` followed by `SetData(data)`; `IndexBufferReader.Read` likewise uses `BufferUsage.None`. `XNAnimation.SkinnedModel.Read` calls `input.ReadObject<Model>()`, whose normal `ModelReader` uses those content objects. Therefore a **write-only buffer blocker is not supported by current source evidence** for standard XNB model meshes. Runtime `GetData` must still be measured, because other custom readers or device reset behavior can differ.
5. **Forward skinning shader exists:** `XNAnimation.Effects.SkinnedModelBasicEffect` exposes `Technique.NonDeffered` -> `AnimatedModelNonDeffered` as well as real `Bones`, `DiffuseMap0`, `DiffuseMap1`, etc. Its constructor accepts `(GraphicsDevice, EffectPool)`. The **presence** and XNA API compile success are confirmed; the shader's working GPU technique and displayed output are not yet runtime validated.
6. **Renderer-state safety:** `NativeHandsCandidate` saves and restores depth enable/write/function, alpha blend/test, scissor, blend factors, cull/fill modes, color writes, vertex declaration, index buffer, vertex stream source/offset/stride and texture slot 0 in `finally`. XNA 3.1 `VertexStream` **does not have `GetSource`**; the actual installed API exposes `VertexBuffer`, `OffsetInBytes`, `VertexStride`, and `SetSource(...)`. Candidate compilation verified those exact members. Original assets, models, textures and animator are never disposed.

## Remaining blockers and pass/fail criteria

**Unresolved until a separately authorized gameplay test:** the actual `BLENDINDICES`/`BLENDWEIGHT` formats and complete vertex declaration of a specific equipped wizard, successful real buffer readback, retained arm triangle counts, proper skinned shader binding, first-person camera-space positioning, hand/staff grip alignment, material/light parity and depth occlusion. There is no screenshot or runtime log yet; no claim of a working visual fix is justified. Even if the native shader draws, the research candidate still has an uncalibrated root transform and uses a simple forward material for staff rather than reproducing all deferred scene lighting layers. The initial subset threshold `0.55` deliberately rejects triangles with substantial non-arm influence, which can cut off cloak sleeves; that seam quality requires visual inspection.

If `NATIVE BLOCKED` records `No blend indices/weights` or an unsupported format, export the exact logged vertex declaration and implement that specific original game encoding before integration. If `GETDATA=FAILED`, retain exception text plus `BufferUsage` and establish whether a non-ContentReader resource was loaded; the standard XNA 3.1 source itself supports `BufferUsage.None`. If `SkinnedModelBasicEffect` compilation or draw fails, retain full exception and GPU profile rather than drawing default black geometry. If only the staff fails, inspect its real `Item.Model.MeshParts[0].Effect` and the source texture channels; do not substitute a fake staff.

### Suggested acceptance checks for the prime's controlled test

- Verify log contains an active player, both valid hand joints, full source material/declaration and two successful original buffer `GetData` results. Save SHA256 of live `Magicka.exe`, trial DLL, XNB model, and debug log for reproducibility.
- Activate native render only in an isolated build; require both hands and the currently equipped staff visible with original textures and continuous mesh sections, correct orientation/grip, and no black quads. Rotate view 360 degrees, walk, cast with left hand and swing with right.
- Check game spells, projectiles, staff bonuses, normal game HUD, particle pass, pause/menu, death and respawn, equipment change, scene transitions and graphics reset. Confirm other players' original third-person rendering unaffected.
- Check no sustained draw-call state leakage, no vertex/index buffer disposal of shared game resources, no repeated per-frame `GetData`, no shader exception and no FPS degradation.

## Build evidence

PowerShell, working directory `/magicka`:

```powershell
& 'C:\Windows\Microsoft.NET\Framework\v2.0.50727\csc.exe' /nologo /target:library /out:FirstPersonMod\research\hands\NativeHandsTrial.bundle.dll /reference:Magicka.exe /reference:XNAnimation.dll /reference:PolygonHead.dll /reference:'C:\Windows\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll' /reference:'C:\Windows\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll' FirstPersonMod\research\hands\NativeArmSubsetTrial.cs FirstPersonMod\research\hands\NativeStaffTrial.cs FirstPersonMod\research\hands\NativeGeometryProbe.cs FirstPersonMod\research\hands\NativeHandsCandidate.cs
```

Successfully compiled against real installed .NET 2.0 and XNA 3.1; process exit code **0**, no diagnostics. ILSpy lists all four exact expected trial classes. Current 45,056-byte `NativeHandsTrial.bundle.dll` SHA256: `0CEA175D93660FC2CBCE930A9CE70EB5A7331AEBB2951D5D2C8EB3CD10E91F3F`. Trial DLL is stored only in `research/hands`; no EXE, shared `src`, patcher, installer, `dist`, and no game launch were performed by this worker. The live `Magicka.exe` was **concurrently changed by another process** during this investigation: early sample SHA256 `4BFA0FB3898B3DC913E8B6493AD36A929B5A2E016EE39090A8B67D92ACA5970A`, latest sample `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`. No executable changes were made by this worker; pin the precise target again before experimental injection.
