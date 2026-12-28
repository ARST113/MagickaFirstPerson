# Magicka levels: offline OBJ import to Blender 4.5

This importer converts an OBJ produced by the separate XnbExport.exe worker into an editable .blend and a machine-readable .json diagnostics report. It does not change the input OBJ, XNB assets, game files or production mod. It does not create/fill ceilings, weld, flip face winding, decimate or mutate topology.

## Tool and command

Tested Blender version: 4.5.14 LTS.

    F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe

From the Magicka game root, in PowerShell:

    $blenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
    $script = '.\FirstPersonMod\rebuild_all\blender_import.py'
    & $blenderExe -b -t 1 --factory-startup --python $script -- '.\FirstPersonMod\rebuild_all\exports\wc_s1.obj' '.\FirstPersonMod\rebuild_all\exports\wc_s1.blend' '.\FirstPersonMod\rebuild_all\exports\wc_s1.mesh_report.json'
    if ($LASTEXITCODE -ne 0) { throw 'Blender import failed; inspect report' }

The upstream OBJ exporter is another worker's component:

    FirstPersonMod\rebuild_all\XnbExport.exe INPUT_LEVEL.xnb OUTPUT_LEVEL.obj

The Blender script requires exactly three positional arguments after the double-dash separator: existing input.obj, new output.blend, and new report.json. Output parent folders must exist. If either output already exists, the importer exits without overwriting it. On processing failure it writes a report with status=failed where possible and returns a nonzero exit code. Successful imports print BLENDER_IMPORT_OK and create both requested files. Writes are staged in a private temporary directory inside the output folder, published only after geometry validation and saving.

For all levels, an external orchestrator should enumerate completed exporter OBJ files and run the same command sequentially, one level per Blender process, with -t 1. Do not launch hundreds of Blender processes simultaneously. The following command is an example for later orchestration and was not executed for the entire game:

    $root = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\rebuild_all'
    $blenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
    Get-ChildItem -LiteralPath (Join-Path $root 'exports') -Filter '*.obj' -File | Sort-Object Name | ForEach-Object {
      $blend = Join-Path $_.DirectoryName ($_.BaseName + '.blend')
      $report = Join-Path $_.DirectoryName ($_.BaseName + '.mesh_report.json')
      if ((Test-Path -LiteralPath $blend) -or (Test-Path -LiteralPath $report)) { Write-Warning ('Existing output: ' + $_.BaseName) }
      else {
        & $blenderExe -b -t 1 --factory-startup --python (Join-Path $root 'blender_import.py') -- $_.FullName $blend $report
        if ($LASTEXITCODE -ne 0) { Write-Warning ('Failed: ' + $_.FullName) }
      }
    }

## Geometry and provenance preservation

The script calls Blender 4.5 bpy.ops.wm.obj_import using forward_axis=Y, up_axis=Z, global_scale=1.0, use_split_objects=True, use_split_groups=False and validate_meshes=False. This axis setup keeps OBJ X/Y/Z in the same world-space directions at unit scale. **The original Magicka/XNA game uses Y as the vertical axis**; Blender's ordinary Z-up viewport convention is different. The import deliberately retains original Magicka X/Y/Z coordinates. Ceiling diagnostics therefore use **height Y and projected horizontal XZ**, and all reported world-space coordinates remain in native game axes. Scene diagnostics compute world coordinates after applying each object's matrix_world.

Before accepting the scene, the importer independently scans the source OBJ and compares all of these invariants with the Blender meshes:

- Total face count and total polygon corner count must agree.
- Source XYZ bounding box must match imported world-space XYZ bounds within floating-point tolerance.
- Source mean and second moment of FACE CORNER world-space XYZ must match the corresponding imported face-corner statistics, independently of vertex duplication at material and UV seams.
- Imported mesh objects must have a UV layer if source face references contain UV indices.

On check failure no successful .blend is published. Vertex count alone is reported but not required to match because UV/material/object splitting may create duplicates or the exporter may include unused vertices. The above checks detect significant face loss, axis rotation, scale or translation differences but are not a cryptographic proof that every vertex position is identical.

**Exact exception for malformed source triangles:** Blender 4.5 may silently omit an OBJ triangle that repeats the same original vertex index. Such a face cannot form a valid triangle; its loss is allowed only if source OBJ analysis identifies precisely those repeated-index triangles, the per-original-object polygon losses equal their count, the total face-corner losses equal exactly their three source corners each, and the world bounds and face-corner moments match after subtracting just those original degenerate corners. Other losses, including triangles with three distinct indices but zero/near-zero area, remain hard failures. The JSON always retains original counts and exact source line, object, indices and coordinates of each confirmed lost nonpolygon face. The success classification for such an import is lossless_original_except_nonpolygon_degenerate, with source_degenerate_faces_dropped explicitly recorded; normal unchanged imports say lossless_original_as_imported. No synthetic triangle is created.

No mesh post-processing operators run after importing. mesh.calc_loop_triangles computes a diagnostic cache only; it does not triangulate or change stored polygons. The report includes source MTL library names, OBJ usemtl names, Blender material names, per-mesh material face counts and UV layer names. Original MTL and texture files are untouched. Imported external texture paths are kept absolute in the saved .blend so relocating it from its temporary staging directory does not break references. Existing source images are not packed or copied. The JSON lists each external image path and whether it exists.

## Diagnostics and open-ceiling candidates

The JSON top level includes schema_version, status, source_path, blender_version, source_obj.sha256, imported_scene, geometry_edit_policy, and output_blend_bytes for completed imports.

| Report field | Meaning |
| --- | --- |
| imported_scene.mesh_vertices / mesh_faces | Mesh vertex and polygon face counts |
| imported_scene.mesh_face_corners / triangles_if_triangulated | Face corners and theoretical triangle count |
| imported_scene.bbox_min / bbox_max | World-space XYZ bounds |
| imported_scene.face_normal_directions | Up/down/side-or-sloped/zero face normal counts |
| imported_scene.mesh_boundary_edges_per_object_total | Edges incident to exactly one face per mesh |
| imported_scene.mesh_nonmanifold_edges_per_object_total | Edges incident to three or more faces |
| imported_scene.mesh_objects | Per-object bounds, matrix, UV layers, materials, normals and topology |
| imported_scene.checks | Original OBJ vs imported geometry invariants |
| imported_scene.boundary.open_edge_count | Globally exposed edges after canceling coincident object seams |
| imported_scene.boundary.closed_boundary_loops | Connected boundary components forming cycles |
| imported_scene.boundary.candidate_count | Large near-horizontal loops mostly bordered by vertical faces |
| imported_scene.boundary.candidate_loops | Candidate XZ area, perimeter, center XYZ, Y-height span, XZ bounds |
| geometry_preservation | Exact source/import face counts, degenerate policy classification and confirmed lost source faces |

The ceiling classifier is deliberately a heuristic. It looks for closed cycles of exposed edges at approximately constant **Y**, with projected **XZ** area of at least 4 square world units, perimeter at least 8 units, and at least 70% of adjacent faces near vertical (absolute normal **Y** below 0.45). Candidates are sorted by area descending. The report contains up to 200 detailed candidates and flags any omission. Boundary endpoints are spatially quantized to 0.0001 units ONLY inside the QA algorithm; the Blender mesh remains untouched. Report schema version 2 uses these native Magicka axes; earlier schema version 1 reports from pilot development used Blender's Z-up diagnostic convention and their ceiling candidates must be recomputed.

Edges may belong to intentional doors, skylights, windows, portals, caves or level boundaries. A boundary loop is only a reconstruction candidate; original scene geometry, doors and navigability must be checked before any new ceiling geometry is authored. An absent roof without a closed boundary may evade detection. To limit memory, if more than 750,000 distinct boundary edge keys are encountered, analysis_truncated=true and no complete open-boundary claim is made.

## Synthetic verification performed

Under FirstPersonMod/rebuild_all/_test_tmp, the worker created an eight-vertex Magicka Y-up OBJ room with a 5 x 5 XZ floor, four walls rising to Y=3, and intentionally NO CEILING, with UV coordinates and a named stone material. The successful final-axis test command from /magicka was:

    & 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe' -b -t 1 --factory-startup --python .\FirstPersonMod\rebuild_all\blender_import.py -- .\FirstPersonMod\rebuild_all\_test_tmp\open_ceiling_yup.obj .\FirstPersonMod\rebuild_all\_test_tmp\open_ceiling_yup.blend .\FirstPersonMod\rebuild_all\_test_tmp\open_ceiling_yup.report.json

Blender 4.5.14 LTS exited 0 with BLENDER_IMPORT_OK. The output reported 5/5 source/imported faces, 20/20 face corners, eight vertices, identical world bounds, UVMap present, four exposed ceiling edges, one closed ceiling candidate, XZ area 25 and perimeter 20, center (2.5, 3, 2.5), vertical-sidewall fraction 1.0.

The exporter-produced real wc_s1 OBJ was also successfully imported in a **single controlled pilot**: 49,865 source faces and 49,864 imported faces. The sole omitted source triangle is line 120925 of wc_s1.obj, object root_0050_visible, vertex indices 43243/43244/43243, all at the identical position (10.02001, -0.2623213, 11.9847908). Corrected face-corner mean error is approximately 3.6e-9, and no other face loss is permitted. The full pilot .blend is 8,118,826 bytes. Reprocessing it into the worker's temporary area with corrected Y-up diagnostics found **six** significant possible open ceiling contours rather than the erroneous zero of the initial Z-up diagnostics. Its final-axis result is stored in _test_tmp/wc_s1_yup.report.json. The original successful wc_s1 output report was subsequently upgraded to schema 2 by the read-only re-audit tool described below, preserving the existing .blend and keeping a backup of the previous JSON.

The first synthetic OBJ (an early Z-up sample) contained a harmless UTF-8 BOM warning from Windows PowerShell 5.1; the final Y-up sample was written without a BOM. The worker did not run the all-level Blender batch or change any game/production file.

## Re-audit earlier schema-1 reports without changing existing Blender scenes

The all-level batch may have started while the initial importer was using Blender's Z-up convention for boundary diagnostics. The actual geometry was always imported with native Magicka XYZ coordinates, so existing .blend files do **not** need to be recreated for this specific diagnostic correction. Use blender_reaudit.py to open each existing .blend read-only and recompute its native Y-up diagnostics:

    $blenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
    & $blenderExe -b -t 1 --factory-startup --python .\FirstPersonMod\rebuild_all\blender_reaudit.py -- .\FirstPersonMod\rebuild_all\exports\wc_s1.obj .\FirstPersonMod\rebuild_all\output\blender_scenes\WizardCastle\wc_s1.blend .\FirstPersonMod\rebuild_all\output\blender_reports\WizardCastle\wc_s1.json

The command accepts an existing OBJ, an **existing** blend, and an **existing successful** JSON report. A schema-2 report exits cleanly with BLENDER_REAUDIT_ALREADY_SCHEMA2. For schema 1, it:

1. Validates the original source OBJ path and SHA-256 against the existing report.
2. Hashes the existing blend and opens it without executing file scripts or saving it.
3. Recomputes world-space mesh topology, normal distribution, boundaries and horizontal XZ openings using the same implementation as the importer.
4. Applies the same strict geometry preservation policy, including explicit repeated-index source triangle losses.
5. Retains the original JSON bytes in a sibling filename ending in .json.schema1.bak, and atomically replaces the report with schema 2. The original .blend SHA-256 is verified before and after re-audit.

The backup is not a second .json report, so normal report discovery using the *.json filter does not accidentally double count it. Existing different backup bytes are protected. If an interrupted run already created an identical backup, the re-audit may resume safely.

For a sequential second-phase migration of already successful reports:

    $root = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\rebuild_all'
    $blenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
    Get-ChildItem -LiteralPath (Join-Path $root 'output\blender_reports') -Filter '*.json' -File -Recurse |
      Sort-Object FullName | ForEach-Object {
        $reportPath = $_.FullName
        $metadata = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
        if ($metadata.status -eq 'ok' -and $metadata.schema_version -eq 1) {
          & $blenderExe -b -t 1 --factory-startup --python (Join-Path $root 'blender_reaudit.py') -- $metadata.source_path $metadata.blend_path $reportPath
          if ($LASTEXITCODE -ne 0) { Write-Warning ('Re-audit failed: ' + $reportPath) }
        }
      }

Verified on the existing real WizardCastle/wc_s1.blend: Blender 4.5.14 exited 0 with BLENDER_REAUDIT_OK schema=2 candidate_count=6, copied the original report to wc_s1.json.schema1.bak and left the 8,118,826-byte .blend unmodified. A second dry-run on a synthetic legacy JSON copy in _test_tmp also upgraded successfully using the atomic replacement implementation.

## Controlled whole-folder schema-1 migration with status logging

The separate PowerShell wrapper ReauditAll.ps1 scans all current JSON reports under output/blender_reports, counts schema-1 successful reports, schema-2 successful reports and failures, validates that each report refers to the approved exports or output/geometry_obj source tree and the output/blender_scenes destination tree, then runs Blender in one process at a time with one worker thread. It stops at the first failed conversion; it never attempts to repair a failed import or replace an existing .blend. Use:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\ReauditAll.ps1 -DryRun
    powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\ReauditAll.ps1 -MaxItems 1
    powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\ReauditAll.ps1

The dry run lists all eligible reports without touching them. MaxItems 1 is a safe one-scene validation. Omitting these flags processes every currently successful schema-1 JSON until all are upgraded or a failure occurs. Each run writes a UTC-stamped run_*.jsonl event log, per-scene Blender stdout log and summary_*.json to output/blender_reaudit. The summary records attempted/succeeded/failed counts, initial schema counts, remaining pending count and any failure reason. A per-scene success requires schema 2, native Y-up diagnostics, a verified schema-1 backup and an unchanged SHA-256 for the preexisting .blend.

The first dry run on the real output folder observed 139 report JSON files, including 15 successful schema-1 reports, 123 successful schema-2 reports and one historical failed report. A real one-scene test of ReauditAll.ps1 -MaxItems 1 successfully upgraded BattleField/bf_s1.json to schema 2, found six Y-up ceiling candidates, preserved its existing .blend checksum, created bf_s1.json.schema1.bak and wrote a successful batch status summary. At that point 14 successful schema-1 reports remained pending for the full sequential migration.
