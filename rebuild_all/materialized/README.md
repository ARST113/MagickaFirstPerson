# Magicka 1: exact-source diffuse0 textures in separate Blender projects

This is a read-only integration of original game XNB references and the
existing 690 decoded PNGs into separately saved Blender 4.5 scenes. Every
original model, OBJ/MTL, source blend, game binary, exporter and source PNG
is read-only. All output is confined to rebuild_all/materialized.

## Source authentication

The materializer receives six files after the Blender -- separator:

    original.blend original.blender_report.json original.export.json original-level.xnb new.blend new.materials.json

It checks the source Blender schema-2 report, the actual source OBJ SHA-256
against the reported imported source, the original level XNB SHA-256 against
exporter source_sha256, the original XNB/OBJ names, and the exact material root
IDs in the export JSON. Every original texture is resolved strictly relative
to the full original model XNB path. For example, the raw native xnb_ref
path ..\Textures\Surface\Structure\Stone\wall_stone01_0 from a model at
Content/Levels/Swamp/sw_s2S.xnb points to the unique source
Content/Levels/Textures/Surface/Structure/Stone/wall_stone01_0.xnb.

Only when the actual resolved source lies under Content/Levels/Textures and
the correspondingly mirrored textures/png/...png exists is a texture loaded.
The script never searches by basename, modifies the number of .. components,
uses unrelated Content/Models sources, or substitutes a lookalike PNG.
Both XNB and PNG SHA-256 hashes and paths are recorded for linked materials.

Only diffuse0 is materialized. No normal, specular, diffuse1, ambient,
material, reflection, masking or game-specific XNA shader layers are invented.
Materials with no diffuse0 reference or unsupported provenance remain as
placeholders and appear explicitly in the report.

## Verified wc_s1 pilot

From the installed Magicka game root:

    $root = '.\FirstPersonMod\rebuild_all'
    $blender = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
    & $blender -b -t 1 --factory-startup --python "$root\materialized\materialize_blend.py" -- "$root\output\blender_scenes\WizardCastle\wc_s1.blend" "$root\output\blender_reports\WizardCastle\wc_s1.json" "$root\exports\wc_s1.export.json" '.\Content\Levels\WizardCastle\wc_s1.xnb' "$root\materialized\scenes\WizardCastle\wc_s1.blend" "$root\materialized\reports\WizardCastle\wc_s1.materials.json"

Result:

    MATERIALIZATION_OK linked=99 unlinked=21 image_files=17

The original exporter contains 120 root materials. Exactly 99 original root
materials had an authenticated diffuse0 source and usable decoded PNG;
the remaining 21 lack a diffuse0 source and were not guessed. The 99 links
use 17 unique original PNG files. The script loaded the original Blender
scene, recorded mesh vertices/faces/loops and UV layer counts, added native
Blender Image Texture/UV Map/Principled BSDF nodes only to the copy,
saved the copy, and REOPENED the newly saved blend for verification. For
all 99 links it verified the exact existing absolute PNG path, image
dimensions, UV map node, Image Texture vector input, and Principled Base
Color connection. No original geometry changed.

The pilot files are:

    materialized/scenes/WizardCastle/wc_s1.blend
    materialized/reports/WizardCastle/wc_s1.materials.json

The JSON contains per-material source XNB and PNG SHA-256, original source
blend/OBJ/MTL/export XNB hashes, output blend SHA-256, UV and material counts,
and true readback_saved_blend_passed and
all_linked_images_exist_and_uv_verified fields. A separate SHA-256 check
confirmed that the published blend matches the report and the original
blend remains byte-identical.

This provides real visible original diffuse0 maps in Blender Material
Preview/Rendered modes. It does not reproduce the original deferred engine
or Magicka runtime, and transparent/alpha material behavior may need more
work. Linked images are absolute references to the local PNG files, not
packaged/embedded textures; moving the project to another machine requires
source-proven relinking or packing.

## Prepared sequential batch: 141 verified scenes, NOT RUN

MaterializeAll.ps1 requires the independent 142-scene verification report,
uses only its 141 hash-verified scenes, and excludes the missing Highlands
hl_s2 rather than fabricating inputs. It creates outputs under materialized
and refuses to replace any existing artifact without successful SHA checks.
It checks for other Blender processes before every run, uses one Blender
thread, and stops immediately on error.

Dry run, default with no Blender process:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\materialized\MaterializeAll.ps1

Short dry run:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\materialized\MaterializeAll.ps1 -MaxScenes 5

An explicitly authorized bounded run can use:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\materialized\MaterializeAll.ps1 -Execute -MaxScenes 1

The 141-scene full batch is blocked unless the prime explicitly authorizes
it with both Execute and ApproveFullBatch switches. The worker preparing
these files deliberately performed only the single wc_s1 Blender pilot,
not the all-scenes batch. Batch summaries/logs, if authorized, will appear
under materialized/batch_logs only.
