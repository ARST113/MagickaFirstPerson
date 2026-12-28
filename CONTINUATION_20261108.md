# Continuation, 8 November 2026

This installation is not a Git repository. Work continues in FirstPersonMod;
original game binaries and Content assets must retain their source hashes.

1. Independently reopen and compare all 36 Models overlay Blender projects,
   verify 67 new diffuse0 bindings and preserve existing Levels bindings.
2. Integrate the already researched wc_s1 ceiling in a separate staged build.
   Register before the actual RenderScene call, on its graphics thread and
   exact DataChannel; release owned buffers on that thread on scene changes.
   Preserve FPS/cutscene gating and original textures. No invented collision.
3. Verify assembly injection, lifecycle/gating, geometry, compilation and source
   hashes. Preserve previous dist artifacts in a versioned build directory.
4. Record limitations and exact next game QA steps. Compilation and offline
   audits must never be presented as completed gameplay validation.

Design decision: continue the existing native IRenderableObject implementation
for the small source-backed starter ceiling. Repacking all 142 level XNBs is
unnecessary for this stage and there is no verified LevelModel writer.

Progress: independent Blender audit completed: 36/36 overlays, 67 Models links,
3,203 prior Levels links preserved. Report models_overlay/independent_audit_20261108T123228221611Z.json.

## 16:10 — Claude took over (Codex went quiet after 15:58)
- build.ps1 now compiles RelativeMouseInput, SceneEnclosureGeometry, SkyBackground
  (WizardCastleCeiling.cs dropped: superseded by the generated enclosures).
- PatchPolygonHead: new hook at Scene.DrawAdditive entry -> SkyBackground.Draw
  (fallback sky cube for outdoor scenes without an authored sky map).
- Built dist/geometry_preview_20261108_r3: VerifyInputIL PASS, InputPolicy 14/14,
  GeometryLifecycle PASS, SkyBackground PASS. Originals hashes unchanged.
- r3/game_test: reconstructed_ceilings=true, FirstPersonEnclosures/ has the 11
  generated scenes (12 index rows). 36 indoor scenes still have no enclosure.
- Launch: must be started from the user's own shell (Launch-Preview.ps1); started
  from the agent sandbox, Steam API init fails ("Steam must be running").
- Game reaches the main menu. NOT yet tested in a level: mouse drift fix,
  enclosures, sky.

## Current offline continuation — game launch prohibited by user
- Resumed from externally advanced r13; did not discard Claude changes.
- r14 baseline compiled; review found four correctness defects.
- Removed blanket body Movement setter injection and post-physics velocity clamp.
  Native slow/water/ice/forced status movement must remain authoritative.
- Fixed stale WASD on focus/avatar loss and F8-off; added native forced-state ownership.
- Bound each enclosure binary to current GameScene.mModelName as well as source SHA.
- Added regression tests. Old r14 failed native-movement IL regression, r15/r16 pass.
- Added 12 source-material outer background triangles behind each indoor scene's
  full visible source bounds; 47 indoor scenes, 564 extra triangles, original v2
  additions unchanged. Largest span 567.17, FPS far plane 750.
- Final package: dist/geometry_preview_20261108_r16_offline. Includes all47 binaries.
- Offline mouse/lifecycle/source/vertex/sky/release/IL/CLR2 JIT checks passed.
- Independent outer-shell binary audit 47/47 passed. Full sampled ray audit
  completed: 47 models, 0 failed; all sampled upward/side directions covered.
  Reports: r16/enclosure_checks.log and qa/enclosures/verify_report.json.
- Original EXE/DLL, campaign.sav and Settings.sav match r2 pre-test hashes.
  Profile.sav differs from that early baseline; retained without overwriting.
  No game launched during this offline continuation.
- Ruling: far outer enclosure is a background behind missing surfaces, not a claim
  that all rooms/portals were manually rebuilt. No new collision. Appearance and
  portals require future game QA only after user authorizes launch again.
- Deferred minor: unused sMouseCentered compiler warning; source has dormant legacy
  physics/authority helper methods but new patcher injects neither (tested).

## Blender visual review — r16 geometry REJECTED

The user explicitly prohibited launching Magicka and requested actual Blender
inspection because earlier tests passed despite bad appearance. No game launch
was performed. Do NOT present the previous ray coverage as scene readiness.

- Reopened source .blend files, verified producer hashes, imported the exact v3
  MENC triangles and rendered ORIGINAL / local v2 / full r16 at identical eyes.
- Reviewed all 47 indoor scene contact sheets (282 panorama images), with
  independent reviewers covering 21 Challenges and 16 regional scenes; root10.
  This does not cover the other95 outdoor/default-outdoor XML scenes.
- Automatic largest-face cameras often landed on roofs or below levels.
  Read-only LocatorViewProbe.cs now extracts source start/move/exit candidates;
  Blender checks floor rays and eye clearance. Six scenes still use explicitly
  UNRELIABLE fallbacks; some source locators also have bad visual coverage.
- Canonical notes/gallery: rebuild_all/enclosures/visual_review_20261108.json
  and .html. r16 README_RU.md and validation_summary.json mark visual FAILED.
- Confirmed opaque additions obstruct original geometry: Ruins ru_s4/ru_s5
  arches, Challenges ch2_s1 stairs, ch2_s10 low circular platform and chs_mines
  ring opening. Swamp sw_s7BF has huge purple/gold overlapping slabs. Full r16
  also adds oversized repeat-textured boxes and incompatible prop/carpet atlases.
- Retracted earlier claims: ch1_s9 below-bridge roof was a bad camera inference;
  ru_s3 closed doorway is not confirmed at new source-locator views. See notes.
- Native alpha flags omitted by prior .blend material preview were read from
  all47 XNBs with a diagnostic copy of the verified reader (no re-export).
  An EXPERIMENTAL raw-mask pass (`blender_visual_r16_masked`) had the wrong
  alpha-flag hypothesis. It is NOT proof of native holes. ShaderAlphaProbe.cs
  disassembled 7 ps_3_0 programs in each native deferred effect without opening
  a graphics device/game. See shader_alpha_evidence/README_RU.md.
  `blender_visual_r16_shader_checked` uses simple alpha cutout only with b2=false,
  b3=false. Complex vertex-alpha/Sharpness b3=true stays opaque because original
  vertex colours were not retained in OBJ. This remains a geometry study, not
  faithful native materials/lighting. Never equate AlphaMask0Enabled with raw
  texture cutout.
- Started a separate wc_s1 local wooden ceiling study in manual_review_wc_s1.
  It uses researched corridor bounds and root44, only2 triangles. The renders
  expose disconnected room sides: NOT accepted as a complete room repair.
- A source-measured ru_s5 portal candidate is in manual_review_ru_s5; final
  shader-checked copy follows in manual_review_ru_s5_shader_checked. The v2
  generator extended native low threshold root30 through native arch root46.
  Crop its four added triangles to the exact original arch profile; preserve
  every other MENC group. Candidate changes only group17;101 original clear
  rays blocked by r16 become clear. This fixes ONE portal, not the huge box or
  all rooms. It is not installed or substituted into the rejected r16 package.
