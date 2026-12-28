# Magicka 1 FPS / reviewed location meshes — runtime-injection feasibility

**Scope and status:** read-only examination of the installed `Magicka.exe` v1.10.4.2, `PolygonHead.dll` v1.0.0.0, XNA 3.1 runtime, earlier offline `XnbExport.cs`, and the Blender reconstruction output. One isolated **compilable test-only** visual-registration adapter was placed in `FirstPersonMod/research/runtime_mesh/`. No production code or original game asset was edited, no injection was installed, and Magicka/Blender was not launched.

## 1. Exact render pipeline and viable injection point

The installed `PolygonHead.Scene` provides `AddRenderableObject(DataChannel, IRenderableObject)` (source-pinned offline decompilation `FirstPersonMod/research/graphics/PolygonHead.Scene.decompiled.cs:92-100`). The method inserts into a **per-channel sorted queue**, sorting by **effect type, shader technique, and vertex-buffer hash**, *not world-space distance* (`:842-860`). Calls can be synchronized by its internal list lock. It does not load files or allocate collision.

`PolygonHead.RenderManager.RenderScene` consumes the queue as follows:

| Pass | Verified call | Implication for added geometry |
|---|---|---|
| Pre-render update | `RenderManager.decompiled.cs:402` | Registered `IPreRenderRenderer` gets a chance to update effect data, but ordinary opaque meshes do not require implementing it |
| Depth/occlusion | `:403-406` -> `Scene.DrawDepth` (`Scene:430-511`) | Proper geometry contributes to the depth buffer if `DepthTechnique=4` (RenderDeferredEffect enum) and valid bounds/vertex format are supplied |
| G-buffer geometry | `RenderManager:407-415` -> `Scene.Draw` (`Scene:513-610`) | Receives original deferred material, writes color/normals, uses world geometry depth/stencil |
| Lighting | `RenderManager:416-449` | Deferred lights consume G-buffer; extra geometry must arrive **before** this stage |
| Additive effects/particles | `:450-451` | Different queue; use only for explicit additive meshes |
| Post effects and GUI | `:452-468` | Full scene, particles and lighting already composited; post-`RenderScene` `HandsOverlay.Draw` timing is unsuitable for level walls/ceilings |

`Scene.DrawDepth` and `Scene.Draw` set `CullMode.CullCounterClockwiseFace`, enable depth test/depth write, and bind the registered effect by `RenderManager.GetEffect(renderable.Effect)`. Their drawing methods do **not** preserve per-mesh stream offsets: both use `GraphicsDevice.Vertices[0].SetSource(renderable.Vertices, 0, renderable.VertexStride)` (`Scene:465`, `:557`). **The adapter rejects any native `ModelMeshPart.StreamOffset != 0` instead of silently misrendering.** All mesh partitions must have the vertex declaration expected by the effect and a correct index range.

**Critical scheduler constraint:** `Magicka.GameLogic.GameStates.PlayState.Update(DataChannel,float)` explicitly calls `mScene.ClearObjects(iDataChannel)` near its start (`FirstPersonMod/research/controls/PlayState.decompiled.cs:2152`). `PolygonHead.Scene.ClearObjects` empties the per-channel opaque, additive, pre-render, GUI and post-effect lists (`Scene:814-822`). A **one-time** `AddRenderableObject` at scene load disappears at the next channel update. Injecting **after** `RenderManager.RenderScene` is also too late for its depth and G-buffer passes. The right future hook is in the **producer/update path after ClearObjects for the actual `DataChannel`, before publishing it for rendering**. The most source-specific candidate is just after `Magicka.Levels.LevelModel.Update(DataChannel,float,GameScene)` calls `mModel.AddToScene(iDataChannel, iScene.PlayState.Scene)`; alternatively just after `GameScene.Update` invokes `mModel.Update`. This uses the same channel as native level triangles. Both method names and calls were directly decompiled from installed `Magicka.exe` with `ilspycmd`. A test hook must first verify the threading, scene transition, and channel handoff; neither entry point was runtime-tested by this worker.

## 2. Native visual mesh compatibility

The engine's official generic helper **already exists**:

```csharp
PolygonHead.RenderableObject<
    PolygonHead.Effects.RenderDeferredEffect,
    PolygonHead.Effects.RenderDeferredMaterial>
```

Decompiled directly from installed `PolygonHead.dll`, `RenderableObject`2`. `SetMesh(ModelMesh,ModelMeshPart,int depth,int main,int shadow)` fetches `RenderDeferredMaterial` from the part's `RenderDeferredEffect`, binds original vertex/index buffers/declaration and registers its effect type if missing. `RenderDeferredMaterial.AssignToEffect` and `AssignOpacityToEffect` transfer diffuse/normal/material textures and alpha information to the original G-buffer/depth shader; `RenderableObject.Cull` uses its `mBoundingSphere`.

`RenderDeferredEffect.Technique` is source-defined in `PolygonHead.dll`: `SingleLayer=0`, `DualLayer=1`, `SingleLayerReflection=2`, `DualLayerReflection=3`, `Depth=4`, `Shadow=5`. The exact single-/dual-layer choice matches the game `PolygonHead.Models.BiTreeModel.RenderData` constructor: choice of second diffuse map and reflection map, then `RenderDeferredMaterial.FetchFromEffect`. `RenderManager` pre-registers a native `RenderDeferredEffect` and `GetEffect(hash)` returns the registered effect or null (`RenderManager.decompiled.cs:323,494-500,724-732`).

The isolated `ReviewedNativeMeshProbe.cs` wraps **already-loaded `Microsoft.Xna.Framework.Graphics.Model`** objects containing `RenderDeferredEffect` mesh-part materials:

* `TryPrepare(Model, Matrix world, bool castShadows, out adapter, out reason)` performs fail-closed validation for effect type, disposed GPU resources, opaque alpha, zero stream offset, triangle/vertex counts, finite world transform and bounds. It then prepares one original `RenderableObject` per `ModelMeshPart` without editing the source Model or copying its GPU buffers.
* `SetWorldTransform` updates the independent renderer material matrix and transformed bounding sphere; it does not modify physics or original model geometry.
* `Queue(Scene, DataChannel, out reason)` calls `Scene.AddRenderableObject` for each prepared part. **Caller** must invoke it each update with the correct channel before that channel is consumed. A scene can then apply the normal engine depth, lighting and optional shadow passes to that mesh.
* `HasCollision` is deliberately **false**. The component contains no OBJ parser, no invented material shader, no collision registration, no asset installer and no automatic hooking. A successful compile never proves actual visual rendering.

**This is the minimal proven test path** for a newly reviewed native `Model` XNB asset. It is not yet a proven path for Magicka **level** XNB, which has a different custom schema described below. Transparent geometry is intentionally rejected because its ordering/depth/shading need a dedicated design.

## 3. Blender .blend, OBJ, XNB, and runtime type differences

| Artifact | Nature | Loadable by `Content.Load<Model>()` as-is? |
|---|---|---|
| `FirstPersonMod/rebuild_all/output/blender_scenes/.../*.blend` | Blender 4.5 native edit project: mesh objects, material references, transforms, UVs and scene-side metadata | **No.** Magicka/XNA ContentManager has no built-in Blender project reader; this is offline authoring output |
| `FirstPersonMod/rebuild_all/output/geometry_obj/.../*.obj` plus MTL | Wavefront mesh/UV/material geometry exported from *original* XNB; does not include XNA runtime effect instances or LevelModel collision/nav schema | **No.** OBJ/MTL cannot be renamed `.xnb` and read as an XNA `Model` |
| A validated, separately built **XNA 3.1 Content Pipeline Model XNB** with correct `RenderDeferredEffect` material | Runtime `Model` model mesh + vertex/index buffers + XNB type readers/content references | **Potentially** by `Content.Load<Model>()` when correct reader/asset path/dependencies are installed and shader vertex declaration matches; **not built or loaded here** |
| Original `Content/Levels/<area>/<scene>.xnb` | Game-specific `Magicka.Levels.LevelModel`: contains `PolygonHead.Models.BiTreeModel`, animation, lighting, multiple JigLibX collision meshes, camera mesh, triggers, locators, NavMesh | **Not a generic XNA Model.** Direct `Content.Load<Model>()` would demand the wrong root type |

Source proof: `Magicka.Levels.LevelModel(ContentReader)` decompiled from the installed `Magicka.exe` calls `ReadObject<BiTreeModel>()`, then reads scene physics and `TriangleMesh` primitives, optional camera geometry, trigger areas, locators and `new NavMesh(this,iInput)`. `PolygonHead.Models.BiTreeModel.Read(ContentReader)` and `BiTreeRootNode` use their own reader, buffers and culling tree. The existing offline pipeline `rebuild_all/XnbExport.cs` is explicitly `XNB -> Wavefront OBJ`; `rebuild_all/blender_import.py` is explicitly `OBJ -> .blend`, with geometry/UV validation. Neither is a verified writer for `Model` XNB or original `LevelModel` XNB.

**Build-system blocker:** the probed paths `C:\Program Files (x86)\Microsoft XNA\XNA Game Studio\v3.1` and `v4.0` exist locally but contained only a `Redist` folder. No standalone Content Pipeline build toolchain, OBJ importer/processor or game-specific `LevelModel` writer was verified. A separate converter/packer can be created later, but it must first reproduce the target XNB reader schema, effect/material bindings, vertex declarations, triangle indices and dependency paths. This worker made **no claim** that reviewed Blender meshes are currently game-loadable.

## 4. Collision, camera occlusion, navigation, scene switching

Adding `IRenderableObject` provides **rendering only**, not collision or movement constraints. The installed `Magicka.Levels.LevelModel` separately owns a `JigLibX.Collision.CollisionSkin`; its constructor creates up to 10 `JigLibX.Geometry.TriangleMesh` collision primitives from vectors/indices with `TriangleMesh.CreateMesh(vertices, indices, 16, 2f)`, then `CollisionSkin.AddPrimitive` with material properties, and `RegisterCollisionSkin()` adds it to `PhysicsManager.Instance.Simulator.CollisionSystem`. `LevelModel.Dispose` removes it. It also maintains an **independent camera collision mesh** and a `Magicka.PathFinding.NavMesh`; triggers/locators are distinct and cannot be inferred from rendering topology.

Consequently, a new ceiling/house can render and occlude other polygons via the **depth pass**, but the player, projectiles, camera and AI may still move through it if equivalent collision/navigation semantics have not been separately validated and registered. Creating a JigLibX mesh only because OBJ has triangles is unsafe: it can block doors, corridors and teleporters, produce incorrect one-sided normals and invalidate pathfinding. Camera LOS is also governed by the game's own `CameraMesh`, not the G-buffer. The researched visual adapter deliberately refuses to report collision or navigation support. Collision integration needs a separate source-pinned representation, occupancy/door/portal QA and scene-lifecycle strategy.

Shading and shadows similarly depend on correct vertex normals/UV tangent layout, native shader effect, source texture dependencies, shadow-map registration and scene light states. The generic adapter can cast using the shader's shadow technique, but that does not prove physically correct shadows for changed geometry. It respects native opaque depth and deferred lighting **only if** the runtime test demonstrates that each original part's vertex declaration matches the installed effect.

**Draw order:** sorted opaque mesh queues are effect/buffer batches, not guaranteed visual layering. Opaque surfaces rely on depth buffer; add transparent windows separately with dedicated sorting. Draw call state and `mBoundingSphere` must remain correct when new geometry moves. Original `RenderState.CullMode = CullCounterClockwiseFace` removes back faces; indoor roofs and reversed wall normals require a deliberate two-sided material or source-topology correction, not an unconditional global culling hack that affects the entire scene.

## 5. Reproducible offline build verification

Executed from `/magicka`, which maps to the installed game's directory:

```powershell
& 'C:\Windows\Microsoft.NET\Framework\v2.0.50727\csc.exe' /nologo /target:library /out:FirstPersonMod\research\runtime_mesh\ReviewedNativeMeshProbe.dll /reference:Magicka.exe /reference:PolygonHead.dll /reference:'C:\Windows\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll' /reference:'C:\Windows\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll' FirstPersonMod\research\runtime_mesh\ReviewedNativeMeshProbe.cs
```

Result: `csc.exe` exited **0**, no compiler errors/warnings, `ReviewedNativeMeshProbe.dll` **9,728 bytes**, SHA256 `A0F87811177872B2F47AACD4791CEC2A130ADB825BAA72564E12513CFAFDD56F`. The read-only game hash at the time of verification was `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`. Every file changed by this worker is confined to `FirstPersonMod/research/runtime_mesh/`.

## 6. Test-only deployment protocol for owner / prime (NOT performed)

1. Select a single small reviewed mesh and record source OBJ/.blend and actual native asset hashes, vertex count, triangles, UVs, world units and camera-space axes; verify doors/holes are not capped. Export it into a separately validated XNA 3.1 `Model` XNB whose mesh parts use the installed `PolygonHead.Effects.RenderDeferredEffect` and verified vertex declarations. Do not overwrite any original XNB.
2. Test `Content.Load<Model>(reviewedAssetName)` with the right ContentManager rooted to a new, isolated mod Content directory. Do **not** try `Content.Load<Model>` on an original `Content/Levels` `LevelModel` file.
3. After `PlayState.Update` clears the selected channel, and after native `LevelModel.Update` adds its BiTreeModel for that channel, run `ReviewedNativeMeshProbe.TryPrepare` once (on a graphics-safe thread) and `Queue(scene, channel)` for every subsequent relevant producer frame. Do not queue from the post-`RenderScene` hands hook, and do not repeat GPU resource creation every frame.
4. Capture actual screenshot/draw diagnostics for three-sided interior walls, floors, ceilings, doors and character occlusion. Validate native diffuse/normal materials, shadow behavior, performance and device resource cleanup. Verify both culling and winding with FPS camera at multiple angles and on another level.
5. For physically solid geometry, **separately** build and test compatible JigLibX `CollisionSkin`/camera mesh and validate game movement, projectile rays, NavMesh portals, routefinding, trigger entrances and scene unloading. A visual-only test must keep `HasCollision=false`.

The present source-backed conclusion is **visual mesh insertion is technically available through the original Scene's opaque render queues for a compatible native `Model`; no verified in-game arbitrary OBJ/.blend loader or full-fidelity all-level reconstruction pipeline exists yet.** This distinction is essential before promoting any experimental geometry to production.
