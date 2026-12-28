# Magicka 1 (1.10.4.2): hands, weapons, spells and first-person rendering

## Outcome and confidence

The installed game contains reusable original **skinned wizard meshes** and **separate equipment meshes**. The engine exposes the avatar's model, animation controller and attachment transforms. These are source-confirmed prerequisites for a first-person hands/weapon viewmodel. Rendering **only arms** from a full wizard mesh is **not yet demonstrated**: the XNB files are compressed, and the decompiled path renders the first mesh's first part as a full-character part. Do not claim a working hands-only mesh without runtime mesh inspection/segmentation. A separate purely visual viewmodel is feasible without modifying spell simulation or the stock model/effect assets.

This worker did not start Magicka or modify its executable, production mod sources, deployment files or installed assets.

## Concrete installed assets

Paths are relative to `D:\SteamLibrary\steamapps\common\Magicka` (`/magicka`).

| Type | Evidence | Observation |
|---|---|---|
| Classic wizard body | `Content/Models/Characters/Wizard/avatar_wizard1_mesh_0.xnb` | 60,634 B; SHA256 `EDE07C86557D89F4C97BAD15E800B30DD3D0FA82D270B5F14B857E0FCC0D2685` |
| Original palette/diffuse | `Content/Models/Characters/Wizard/avatar_base_0.xnb`, `avatar_details_0.xnb` | Real bundled image content; mapping to a particular model material must be checked at runtime |
| Alternate original outfits | `Content/Models/Characters/Wizard/avatar_wizard2_mesh_0.xnb`, `avatar_wizard3_mesh_0.xnb`, `avatar_wizard4_mesh_0.xnb`, `avatar_bathrobe_mesh_0.xnb`, `avatar_crusader_mesh_0.xnb`, many more `avatar_*_mesh_0.xnb` | Existing skin variants; reuse the selected avatar model rather than hardcoding `wizard1` |
| Equipment examples | `Content/Models/Items_Wizard/excalibur_0.xnb`, `doom_gauntlet_0.xnb`, `alucarts_gauntlet_0.xnb`, `daemon_arm_0.xnb`, `rifle_nagant_0.xnb` | Physical equipment mesh files; `excalibur_0.xnb` 3,836 B, SHA256 `2CC92DCB2AB26DBE2B2EC6F098FF03312761CF37E8E0ED553A2CA2B48FE3FC5B` |
| Special DLC assets | `Content/FBX/*/avatar_*.fbm/*.xnb` and `Content/FBX/*/weapon_*.fbm/*.xnb` | Additional textures for special skins/items; must resolve linked model/material selection |

Binary check: both `avatar_wizard1_mesh_0.xnb` and `excalibur_0.xnb` begin with `58 4E 42 77 04 80` (`XNBw`, version 4, compressed flag 0x80), so binary `strings`/blind vertex assumptions will not establish bone names or hand-only geometry. Local XNA 3.1 (`Dependencies/xnafx31_redist.msi`, `XNAnimation.dll`) and the game's own content loader understand them.

Source identity: the inspected `Magicka.exe` has SHA256 `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`. Decompiled excerpts are under `FirstPersonMod/research/controls` and `/graphics`; `Character.decompiled.cs` SHA256 `61CB20103F1A828FC39DCC6A3223731B518CACFE4652DE4C8BB3CBB9BB3EDAC8`.

## Model access and renderer

1. `Character.Model : XNAnimation.SkinnedModel` and `Character.AnimationController : XNAnimation.Controllers.AnimationController` are **public** (`controls/Character.decompiled.cs:2006-2008`). `SkinnedModel.SkeletonBones` contains named bones; `AnimationController.SkinnedBoneTransforms` supplies the current per-bone matrices (`Character:4350-4359`). `Character.GetRightAttachOrientation()`, `GetLeftAttachOrientation()`, `GetBoneOrientation(...)` and `GetItemAttachOrientation(int)` are public (`Character:5236-5282`). These are actual world-character attachment results, not automatically suitable camera-space viewmodel transforms. Clone/reposition for viewmodel use; never overwrite gameplay bone transforms.
2. `Character.ApplyTemplate` selects the **active** `CharacterTemplate.Models[iModel].Model`, binds its skeleton and equipment (`Character:3233-3272`). `Avatar.Initialize` restores the local player's `[0]` weapon and `[1]` staff, and attaches additional items by skeleton bone (`controls/Avatar.decompiled.cs:832-868`). Observe active `Avatar.Model`/`Equipment` rather than loading one fixed item model. The game supports weapon switching and nonstandard outfit/skeleton cases.
3. Engine body pass uses `mModel.Model.Meshes[0].MeshParts[0]`, its vertex/index buffers, `SkinnedModelBasicEffect` material and `SkinnedModelDeferredEffect`, passing skinning matrices (`Character:4452-4502`, `Character:1100-1206`). Thus `SkinnedModel` has actual bone-driven data, but the available code does not show a standalone `hands` part. Splitting triangles by bone weights would need vertex declaration/index inspection, material preservation and validation of boundaries and seams.
4. Game's `Draw` calls `RenderManager.Instance.RenderScene(...)` while holding the graphics-device lock (`graphics/Magicka.Game.decompiled.cs:669-713`). Its `RenderScene` performs depth and deferred geometry, lighting, additive particles, post-processing and finally a GUI render target (`graphics/PolygonHead.RenderManager.decompiled.cs:402-484`). `Scene.AddRenderableGUIObject(DataChannel, IRenderableGUIObject)` and `Scene.DrawGui` are available (`graphics/PolygonHead.Scene.decompiled.cs:149-155, 801-811`); drawing a custom viewmodel *early* in this GUI target before HUD is a possible integration route. It would require own XNA 3D view/projection, appropriate skin/material effect, controlled depth, restored render state, correct ZIndex/sort order and per-data-channel lifecycle. This integration route is **not runtime-tested**.
5. `XNAnimation.Effects.SkinnedModelBasicEffect` supports `Bones`, `ViewProjection`, `DiffuseMap0` (see `XNAnimation.xml:201-260`). This is a plausible simpler forward rendering effect for a camera-space 3D viewmodel than the engine's scene G-buffer effect; verify texture access/shader technique under XNA 3.1 before integrating.

## Recommended hands/weapon strategy

For the first functional iteration, use a **dedicated foreground viewmodel** synchronized with `Player.Local.Avatar`; leave the real character, collisions, spell emitters and original scene-visible weapon untouched. Compute a perspective matrix for the foreground pass, with the virtual model aligned relative to the FPS camera. Render the weapon model derived from the actual `Equipment[0]` or staff from `Equipment[1]` and synchronize idle/walk/cast/melee pose from `CurrentAnimation`/animation events. Use original materials/textures, avoid drawing in world depth or shadow passes, do not disable other players' avatar models. On death, polymorph, cutscenes, changes of actor or camera, and equipment changes, update/disable the foreground model accordingly.

**Arm geometry choices, in order of evidence:** (a) inspect original skinned model vertex declarations, bone indices and how the mesh is partitioned via `HandsModelProbe.cs`, then render a verified arms-only subset with original skinning and textures; (b) use an appropriately licensed/generated first-person forearm mesh compatible with an isolated local rig and existing outfit textures, if actual asset segmentation fails; (c) as an early temporary instrument, use a weapon-only foreground model until authentic hands are proven. Rendering the entire wizard model against the camera cannot guarantee visible hands: torso/head can obscure the image, and near-plane clipping is unstable. `doom_gauntlet` and `daemon_arm` are real *items*, but their names alone do not establish that they are usable universal hands.

For arm segmentation, **runtime diagnostic first**: list skeleton bone names/indices and mesh parts, inspect vertex `BlendIndices`/`BlendWeight` declarations and index-buffer format. Verify whether the XNB uses readable GPU buffers. If a single triangle spans torso and arm, bone-only selection leaves a seam; clip/remesh it or substitute a dedicated viewmodel asset. Do not assume a particular bone index or texture name across wizard variants.

Draw-order trade-off: a GUI-target draw is the least coupled candidate, with a new viewmodel pose and near/far range, but has independent lighting and depth; inserting into deferred G-buffer entails material/effect/stencil complexity and is not needed for an initial foreground model. A direct draw *after* `RenderScene` (in `Game.Draw`) may cover the HUD and produce depth mismatch; prefer the earliest GUI pass position or an explicit foreground stage before HUD. Every shader and GPU resource must be created/disposed on the render thread and renewed on device reset.

## All eight elements, Magicks and default key collision

The actual `Magicka.KeyboardBindings` enum was obtained via ILSpy (`-t Magicka.KeyboardBindings Magicka.exe`); defaults are in `research/KeyboardMouseController.decompiled.cs:1232-1268`:

| Default key | Original binding | Element |
|---|---|---|
| Q | Water | Water |
| W | Life | Life |
| E | Shield | Shield |
| R | Cold | Cold |
| A | Lightning | Lightning |
| S | Arcane | Arcane |
| D | Earth | Earth |
| F | Fire | Fire |

Other defaults: RMB=`Cast`, MMB=`CastSelf`, LMB=`Move` (also melee/weapon cast/interact), Space=`Boost` (**Magick**), left Ctrl=`Block`, left Shift=`Shift` (area mode), Tab=`Inventory`, wheel up/down=`PrevMagick`/`NextMagick`. WASD movement conflicts with the native W/A/S/D element keys; Space jump conflicts with `Boost`/Magick. Simply reading keyboard for WASD while still passing the old bindings into `KeyboardMouseController` will cause inadvertent spell additions. A viable user-configurable layout uses number row `1..8` for Water, Life, Shield, Cold, Lightning, Arcane, Earth, Fire; another free key for `Boost` (e.g. G); Space reserved for jump; mouse buttons retain original spell/weapon semantics pending player preference. These are **proposed** new keys, not original defaults. Saved/rebound keys must continue to work.

The stock controller calls `mAvatar.ConjureWater/Lightning/Life/Arcane/Shield/Earth/Cold/Fire()` with `ElementManager.CanCast`/`Cooldown` (`research/KeyboardMouseController.decompiled.cs:774-813`). `Avatar.Conjure*` calls the original two-direction `HandleCombo` (`controls/Avatar:1534-1592`); `SpellManager` has all **eight basic elements** (`controls/SpellManager:55-101`), performs `Combine` for queued spells (`:341-357`), and resolves Magicks with game-mode and unlock checks (`:359-407`). `Avatar.Boost()` calls `SpellManager.CombineMagick` and sets `CastType.Magick` (`controls/Avatar:1679-1705`). `Avatar.CastSpell` routes normal, weapon-enchanted and staff casting through base routines (`controls/Avatar:1913-1944`). The `MagickType` enum has 34 player-available named variants `Revive` through `Amalgameddon` **before** `NrOfMagicks`, plus internal enum values. Do not hardcode Magick sequences or bypass eligibility/unlock checks.

The safest FPS input bridge consumes movement/jump commands before the original control mapping, retains `Conjure*`, `Boost`, `Special`, `Attack`, `ForcePressed` and `AreaPressed` decisions of the native controller and preserves its edge transitions and cooldowns. For first-person aiming, pass camera-derived, physics-validated world direction to the appropriate existing aim/cast systems. Purely cosmetic hands/weapon recoil must never modify spell origin, damage, target selection, collision, or network messages.

## Isolated diagnostics and validation

`HandsModelProbe.cs` is intentionally an **unwired** read-only source helper. When the prime has a safe in-game diagnostic integration, call `HandsModelProbe.Describe(initializedAvatar)` on the rendering thread and log its returned string (one call per selected costume, not every frame). The probe prints original model bone names, mesh-part count, declaration formats and current hand attach translations; it will show whether arms can be segmented safely. No game launch was performed here.

**Compile validation passed offline:** `C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe` successfully produced `research/hands/HandsModelProbe.dll` referencing the original `Magicka.exe`, `XNAnimation.dll`, `PolygonHead.dll` and installed XNA 3.1 (`Microsoft.Xna.Framework.dll`, `Microsoft.Xna.Framework.Game.dll` from `C:\Windows\assembly\GAC_32`). This establishes source/API compatibility with the installed .NET/XNA assembly versions; no test proves runtime model loading, skin geometry extraction or rendering.

Before declaring hands complete, verify one base wizard, one DLC robe, staff/melee item changes, live spell actions and all eight element inputs with WASD+Space; exercise area/self/weapon/Magick cast, pause/cutscene/death, GPU reset/resize, multiplayer spectator or split-screen if supported. In graphics QA inspect the body occlusion, forearm seams, culling and overlay-vs-HUD order. Treat these as pending tests, not passing tests.

