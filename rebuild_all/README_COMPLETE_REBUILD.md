# Magicka 1: all 142 scene models — offline Blender reconstruction record

Date: 2026-11-08. Original game: Steam Magicka 1 v1.10.4.2, XNA 3.1.

## Integrity and interpretation

**The installed game is untouched.** All programs below operate under
`FirstPersonMod/rebuild_all/` or other explicitly isolated research folders.
Neither the original `Magicka.exe`, `PolygonHead.dll` nor any `Content/**/*.xnb`
is modified. Control SHA-256 of original installed files:

| File | SHA-256 |
|---|---|
| `Magicka.exe` | `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3` |
| `PolygonHead.dll` | `AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8` |

**142/142** valid XML scene entries are now represented by actual imported
Blender scenes and schema-2 geometry diagnostics under
`output/blender_scenes/**` and `output/blender_reports/**`. The 142 entries
correspond to **131 distinct original XNB model paths**. The source geometry
uses **Y-up**, with XYZ and winding preserved by an identity import; all
closed-boundary area diagnostics use XZ as their horizontal plane.

The independent source-provenance audit
`verification/VerifyAllScenes.ps1` checks original XNB SHA, OBJ SHA against
Blender reports, source material names and Blender file validity. Its
successful *142 verified / 0 failed* result is a source-integrity check. It
does **not** prove that the original game camera can safely enter all rooms,
that ceilings are complete, or that the FPS mod is playable.

## Exceptional original XNB models

Three Challenge models had unusual native reader order or root counts. They
were recovered without altering original geometry or UV:

| Model | Native triangle count | Blender faces | Explanation |
|---|---:|---:|---|
| `Challenges/chs_dungeons_ch2_s1` | 30,857 | 30,857 | Reordered effect reader IDs |
| `Challenges/chs_dungeons_ch2_s2` | 60,352 | 60,328 | Original 871 BiTree roots; 24 repeated-index degenerate triangles |
| `Challenges/chs_dungeons_ch2_s7` | 55,518 | 55,504 | Reordered effect reader IDs; 14 repeated-index degenerate triangles |

The fourth exceptional model, `Highlands/hl_s2.xnb`, has **zero static BiTree
roots**, followed by **4 top-level animated entities** and 16 nested nodes.
`exports/animated_recovery/AnimatedModelProbe.cs` reads the actual native
XNA3.1 `ModelReader` geometry, 13 ModelMeshPart meshes and 2 native liquid
meshes, producing 15 objects, **82,015 vertices/UV**, **48,409 faces**, and a
source-derived first-frame pose (`AnimatedLevelPart.Update`, local × parent
matrix order). This original geometry appears in
`output/blender_scenes/Highlands/hl_s2.blend`; the 0-triangle *static* XNB
export must **never** be mistaken for this actual reconstructed scene.

This is a **time-zero pose only**, with no animation timeline. At time zero,
the original scene also hides `animated_g00002_HIDDEN_IN_XNB` and
`animated_g00012_HIDDEN_IN_XNB`; a separate visual-review copy with these
hidden but preserved is at
`review_previews/Highlands__hl_s2.t0_VISIBILITY_REVIEW.blend`.

## Original texture extraction

The offline XNB reader processes native XNA 3.1 Texture2D and cube formats
without touching game assets. Proven extracted files:

| Source | PNG result | Destination |
|---|---:|---|
| `Content/Levels/Textures` Texture2D | 690 | `textures/png/` |
| Referenced `Content/Models` Texture2D | 40 | `textures/png_models/` |
| Six `Content/Levels/Textures` sky TextureCube | 36 faces | `textures/cube/` |

The six faces of a native sky cube are exported with native XNA cube face
names/directions and no invented rotation. `textures/material_sidecars/`
contains the source paths, source-asset SHA and per-root role mapping. The
regular original scene MTL files are still **non-textured provenance
placeholders**, not magically converted to native engine materials.

The authoritative *final* 142-scene texture audit is
`textures/material_sidecars/FINAL_AUDIT.json`: **21,847** explicit role
references, **651 verified source assets with PNG**, **166 native cube-map
role references**, six verified six-face cubemap exports, **0 unavailable
assets / 0 invalid source paths**. The two final `Content/Models` assets,
`wurstmacher_diffuse_0` and `wurstmacher_spg_0`, were independently decoded
after being discovered in one of the recovered Challenge scenes; both
source XNB SHA and output PNG SHA were verified. The original audit files
from before this correction were preserved with the suffix
`.before_last2_20261108`.

The safe `materialized/` pipeline creates separate Blender `.blend` copies
with **only proven original `diffuse0` textures** mapped to the original UV
and checks PNG existence and source SHA. Other roles (normals, material/SPG,
reflections/cube, additive/water) are not silently treated as diffuse.
`Highlands/hl_s2` has special animated shared-effect identifiers with no
verified diffuse file paths, so none can be guessed or attached.

**First complete materialization batch finished**: 142/142 derived Blender
projects under `materialized/scenes/` and 142/142 corresponding JSON reports
under `materialized/reports/`. Independent `validation/VerifyTexturedScenes.ps1`
recomputed output/source SHA-256 and the attached PNG/XNB asset SHA for every
scene, confirming 142/142 valid, 0 failed, 9,681 verified `diffuse0` bindings
and 329 distinct PNGs used by those bindings. Evidence:
`validation/results/verify_textured_scenes_20261108T150154.json`.
Of the 40 original `Content/Models` textures, 67 `diffuse0` references across
36 scenes were outside the deliberately conservative *Levels-only* materializer.
Those original PNGs are already decoded; any secondary relinking must be
provided as an independent, non-overwriting derived preview with its own
proof, never by silently rewriting the 142 verified first-pass outputs.

## Missing ceilings / proposed reconstruction

`ceilings/Run-CeilingBatch.ps1` has completed a conservative geometric pass
over the **142 XML scene entries / 131 distinct source models**. Latest
catalog: `ceilings/all142_complete_blender/roof_candidate_manifest.json`.

| Outcome | Distinct model count |
|---|---:|
| Outdoor: skip | 48 |
| Indoor status unconfirmed: skip | 36 |
| Inspected, no verified safe closed upper wall rim | 46 |
| Supplemental roof **REVIEW_REQUIRED** | 1 |

The only source-backed candidate is in `Swamp/sw_s2S`, 4 vertices / 2
triangles, area 11.2464 source units squared, 17/17 floor evidence and
verified original wall material. Its optional non-destructive preview is
`review_previews/Swamp__sw_s2S.REVIEW_REQUIRED.blend`, increasing scene
face count from 6,018 to 6,020 while preserving the source scene unchanged.

**Do not interpret 1,637 heuristic Blender boundary loops as 1,637 actual
roofs.** In most locations the original geometry lacks enough closed upper
wall boundaries to infer a roof without obstructing doors, shafts, portals
or outdoor areas. Further individual manual Blender modelling and game
camera/collision testing is required. No supplemental geometry has been
packaged into the game.

## Paths and rerun commands

From the actual Magicka root directory:

```powershell
# Full 142-scene diagnostic summary
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\ReportReconstruction.ps1

# Independent read-only source provenance audit
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\verification\VerifyAllScenes.ps1 -RoofManifest .\FirstPersonMod\rebuild_all\ceilings\all142_complete_blender\roof_candidate_manifest.json

# Safe 3-level static recovery preflight
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\recovery\ImportRecoveredStatic.ps1 -PreflightOnly

# Animated native ModelReader preflight only
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\recovery\ImportAnimatedHighlands.ps1 -PreflightOnly

# Independently verify all 142 derived Blender scenes, all linked PNG + XNB SHA
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\validation\VerifyTexturedScenes.ps1
```

The actual export sources are `XnbExport.cs`,
`exports/animated_recovery/AnimatedModelProbe.cs`, and `blender_import.py`.
Both recovery scripts are idempotent only for verified existing artifacts:
they refuse overwriting any differing file. `MaterializeAll.ps1` creates
derived Blender copies under `materialized/scenes/` and reports under
`materialized/reports/`, never replacing base scenes.

## Game-facing FPS functionality is separate

The earlier Magicka FPS prototype exhibited black holes, incorrect/non-native
hands and staff, nonfunctional magic, and persistent auto-movement. Its
patched EXE and DLL were removed from the installed game at the user's
request, and only the original EXE/DLL remain. A source-pinned research-only
runtime mesh adapter lives in `research/runtime_mesh/`. Runtime use would
still require native XNB serialization, correct deferred GPU rendering and
separately integrated collision/navigation/camera systems. **The Blender
reconstruction does not by itself install a working FPS modification.**
