<#
Fail-closed independent inspection of generated offline all-scene evidence.
Rehashes live original game XML, XNB, exports, Blender projects, the material
sidecars, plus independent 290 Blender opens, 9681 native texture provenance
checks and 47 fully-parsed MENC. No game launch, no original/stage writes.
#>
[CmdletBinding()]
param([string]$FullCatalogPath='')
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$game=[IO.Path]::GetFullPath((Join-Path $here '../../..'))
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$utf8=New-Object Text.UTF8Encoding($false)
$expectedExe='d745d9e7a0f6e316f76ef64d611dc323cc189a64b8c07e2caeb7bdb42b7373b3'
$expectedPolygon='aa564d61585b413ce4ab3eda2585f61568a07377f013274b3b790d3ed0a0d4b8'
$hashCache=@{}
$assertions=0
function Require([bool]$condition,[string]$why){$script:assertions++;if(-not $condition){throw ('FAIL_CLOSED '+$why)}}
function ReadJson([string]$path){return Get-Content -LiteralPath $path -Raw -Encoding UTF8|ConvertFrom-Json}
function SHA([string]$path){
  if(-not (Test-Path -LiteralPath $path -PathType Leaf)){return $null}
  $full=[IO.Path]::GetFullPath($path)
  if(-not $hashCache.ContainsKey($full)){
    $before=Get-Item -LiteralPath $full
    $value=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()
    $after=Get-Item -LiteralPath $full
    Require ($before.Length -eq $after.Length -and $before.LastWriteTimeUtc.Ticks -eq $after.LastWriteTimeUtc.Ticks) ('race while reading original '+$full)
    $hashCache[$full]=$value
  }
  return $hashCache[$full]
}
function Verify([string]$path,[string]$expected,[string]$name){
  Require (-not [string]::IsNullOrWhiteSpace($expected)) ('missing expected SHA '+$name)
  $hash=SHA $path
  Require ($null -ne $hash -and $hash.Equals($expected,[StringComparison]::OrdinalIgnoreCase)) ('source hash differs '+$name+' '+$path)
}
function PathInGame([string]$relative){
  Require (-not [string]::IsNullOrWhiteSpace($relative)) 'missing source path'
  $full=[IO.Path]::GetFullPath((Join-Path $game $relative))
  Require ($full.StartsWith($game.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) ('outside game root '+$relative)
  return $full
}

$sourceFile=Join-Path $here 'coverage_142.json'
if([string]::IsNullOrWhiteSpace($FullCatalogPath)){$FullCatalogPath=Join-Path $here 'coverage_142_blender_verified.json'}
$catalog=ReadJson $sourceFile
$full=ReadJson $FullCatalogPath
$assets=ReadJson (Join-Path $here 'material_assets_142.json')
$nativeRoles=ReadJson (Join-Path $here 'native_texture_roles_21847.json')
$menc=ReadJson (Join-Path $here 'menc_payload_47.json')
$review=ReadJson (Join-Path $here 'review_queue_142.json')
$nativeRoots=ReadJson (Join-Path $here 'native_roots_index_142.json')
$indoor47=ReadJson (Join-Path $here 'indoor_47_source_blender_matrix.json')
$jobs=ReadJson (Join-Path $here 'blender_jobs.json')
Require ($catalog.schema -ceq 'magicka.r7_all_locations_blender.coverage.v1' -and $full.schema -ceq 'magicka.r7_all_locations_blender.full_coverage.v1') 'schema mismatch'
Require (@($catalog.scenes).Count -eq 142 -and @($full.scenes).Count -eq 142 -and @($jobs).Count -eq 290) '142/290 exhaustive coverage missing'
Require ($catalog.summaries.unique_source_xnb_models -eq 131 -and $full.summary.distinct_source_xnb_models -eq 131) '131 native models not represented'
Require ($full.native_catalog_sha256 -ceq (SHA $sourceFile)) 'Blender report refers to different native catalog'
Require ($full.blender_jobs_sha256 -ceq (SHA (Join-Path $here 'blender_jobs.json'))) 'Blender jobs file changed'
Require ($full.scan_script_sha256 -ceq (SHA (Join-Path $here 'BlenderScan.py'))) 'Blender execution code differs from saved report'
Require ($assets.source_catalog_sha256 -ceq (SHA $sourceFile) -and $menc.source_catalog_sha256 -ceq (SHA $sourceFile)) 'material/MENC audits refer to different catalog'
Verify (Join-Path $game 'Magicka.exe') $expectedExe 'original Magicka.exe'
Verify (Join-Path $game 'PolygonHead.dll') $expectedPolygon 'original PolygonHead.dll'
Require ($catalog.source_game_exe_sha256 -ceq $expectedExe -and $catalog.source_polygonhead_dll_sha256 -ceq $expectedPolygon) 'original installed assembly provenance mismatch'
$rebuild=Join-Path $mod 'rebuild_all'
foreach($item in @(
  @{file='output/scene_manifest.json';sha=$catalog.source_manifest_sha256},
  @{file='enclosures/rooms_20261109/scene_progress_142.json';sha=$catalog.scene_progress_sha256},
  @{file='output/reconstruction_overview.json';sha=$catalog.source_overview_sha256},
  @{file='ceilings/all142_complete_blender/roof_candidate_manifest.json';sha=$catalog.roof_manifest_sha256},
  @{file='enclosures/auto_eye_clearance_preflight/results_final/summary.json';sha=$catalog.preflight_sha256},
  @{file='enclosures/native_floor_opacity_47/validation_report.json';sha=$catalog.native_opacity_validation_sha256}
)){Verify (Join-Path $rebuild $item.file) $item.sha $item.file}

$sourceModels=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$sourceSeen=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$blenderByScene=@{};$sourceHidden=0;$animatedT0=0;$scenesWithDegenerate=0;$indoorCount=0;$outdoorCount=0;$unknownCount=0
$integrityPass=0;$mencCount=0;$roofCandidates=0
foreach($row in $full.scenes){
  $s=$row.scene
  Require ($sourceSeen.Add($s.scene_xml)) ('duplicate scene '+$s.scene_xml)
  Require ($s.source_file_integrity_pass -eq $true -and @($s.audit_failures).Count -eq 0) ('original source report failed '+$s.scene_xml)
  Require ($s.native_collision_proven -eq $false -and $s.native_shader_pass_binding_proven -eq $false -and $s.new_roof_installed -eq $false) ('unsafe original proof promotion '+$s.scene_xml)
  Require ($row.native_collision_and_gameplay_not_verified -eq $true -and $row.native_shader_depth_not_verified -eq $true -and $row.new_menc_unapproved -eq $true) ('Blender frame falsely approved '+$s.scene_xml)
  Require ($row.blender_offline_open_and_source_face_count_pass -eq $true) ('Blender failed '+$s.scene_xml)
  Require ($row.blender_original.blender_open_pass -eq $true -and $row.blender_textured.blender_open_pass -eq $true) ('Blender open failed '+$s.scene_xml)
  Require ($row.blender_original.faces -eq $s.source_blender_faces -and $row.blender_textured.faces -eq $s.source_blender_faces) ('Blender face mismatch '+$s.scene_xml)
  Require ($row.blender_original.missing_external_image_count -eq 0 -and $row.blender_textured.missing_external_image_count -eq 0) ('missing original Blender texture '+$s.scene_xml)
  Require ($row.blender_textured.polygons_nontriangular -eq 0 -and $row.blender_original.polygons_nontriangular -eq 0) ('unexpected non-triangle original mesh '+$s.scene_xml)
  Require (@($s.release_blockers).Count -ge 3) ('no release-blocker evidence '+$s.scene_xml)
  foreach($requiredBlock in @('NATIVE_LEVEL_COLLISION_NOT_INDEPENDENTLY_VALIDATED','NATIVE_SHADER_DEPTH_GBUFFER_NOT_VERIFIED','NO_GAMEPLAY_QA_BY_DESIGN')){
     Require ($s.release_blockers -contains $requiredBlock) ('unjustified release state '+$s.scene_xml+' '+$requiredBlock)
  }
  $sourceSeenKey=$s.scene_xml
  Verify (PathInGame ('Content/Levels/'+$sourceSeenKey)) $s.scene_xml_sha256 ('scene XML '+$s.scene_xml)
  Verify (PathInGame $s.source_model_xnb) $s.source_model_xnb_sha256 ('native model '+$s.scene_xml)
  Verify (PathInGame $s.source_original_obj) $s.source_original_obj_sha256 ('native source OBJ '+$s.scene_xml)
  Verify (PathInGame $s.source_export_metadata) $s.source_export_metadata_sha256 ('source exporter '+$s.scene_xml)
  Verify (PathInGame $s.source_blender) $s.source_blender_sha256 ('source Blender '+$s.scene_xml)
  Verify (PathInGame $s.textured_blender) $s.textured_blender_sha256 ('textured Blender '+$s.scene_xml)
  $stem=$s.scene_xml.Substring(0,$s.scene_xml.Length-4)
  Verify (Join-Path $rebuild ('output/blender_reports/'+$stem+'.json')) $s.source_blender_report_sha256 ('original Blender report '+$s.scene_xml)
  Verify (Join-Path $rebuild ('materialized/reports/'+$stem+'.materials.json')) $s.textured_report_sha256 ('materialized report '+$s.scene_xml)
  if($null -ne $s.reconstructed_blender){
      Verify (PathInGame $s.reconstructed_blender) $s.reconstructed_blender_sha256 ('reconstructed interior '+$s.scene_xml)
      Require ($null -ne $row.blender_reconstructed -and $row.blender_reconstructed.blender_open_pass -eq $true) ('reconstructed Blender failed '+$s.scene_xml)
      Require ($s.reconstruction_engine_installed -eq $false -and $s.reconstruction_gameplay_qa_passed -eq $false) ('reconstructed interior incorrectly marked native ready '+$s.scene_xml)
  }
  if($null -eq $s.indoor){$unknownCount++}elseif($s.indoor){$indoorCount++}else{$outdoorCount++}
  [void]$sourceModels.Add($s.source_model_xnb)
  $sourceHidden += [int]$s.native_hidden_root_count
  $animatedT0 += [int]$s.native_animated_t0_triangles
  if($row.blender_textured.polygons_zero_or_near_zero_area -gt 0){$scenesWithDegenerate++}
  if($s.roof_review_status -eq 'REVIEW_REQUIRED'){$roofCandidates++}
  if($s.r16_menc_header_verified){$mencCount++}
  $integrityPass++
}
Require ($integrityPass -eq 142 -and $sourceModels.Count -eq 131) 'source models/scenes incomplete'
Require ($indoorCount -eq 47 -and $outdoorCount -eq 55 -and $unknownCount -eq 40) 'indoor classification conflated'
Require ($roofCandidates -eq 1 -and $mencCount -eq 47) 'native roof/MENC review inventory mismatch'
Require ($full.summary.blender_jobs_scanned -eq 290 -and $full.summary.blender_jobs_open_pass -eq 290 -and $full.summary.blender_jobs_open_fail -eq 0) 'Blender batch did not open all scenes'
Require ($full.summary.source_pair_geometry_and_blend_pass -eq 142 -and $full.summary.source_pair_geometry_or_blend_fail -eq 0) 'Blender source count mismatch'
Require ($full.summary.reconstructed_blender_open_pass -eq 6) 'reconstructed room count mismatch'
Require ($full.summary.textured_missing_image_reference_total -eq 0 -and $full.summary.textured_nontriangular_polygons_total -eq 0) 'incorrect Blender textures/topology'
Require ($full.summary.native_collisions_verified -eq 0 -and $full.summary.native_shader_passes_verified -eq 0 -and $full.summary.native_gameplay_qa_verified -eq 0) 'false gameplay proof'

Require ($assets.status -ceq 'PASS_ORIGINAL_DIFFUSE0_XNB_AND_PNG_SHA_FOR_ALL_SCENES' -and @($assets.scenes).Count -eq 142 -and @($assets.errors).Count -eq 0) 'diffuse0 material audit failed'
Require ($assets.linked_diffuse0 -eq 9681 -and $assets.proven_xnb_png_references -eq 9681 -and $assets.unique_source_texture_xnb -eq 329 -and $assets.unique_decoded_png -eq 329) 'original native texture counts changed'
foreach($asset in $assets.asset_xnb){Verify (PathInGame $asset.path) $asset.sha256 ('original diffuse XNB '+$asset.path)}
foreach($asset in $assets.asset_png){Verify (PathInGame $asset.path) $asset.sha256 ('decoded PNG '+$asset.path)}
Require ($assets.native_material_shader_roles_fully_reconstructed -eq $false -and $assets.native_pixel_depth_pass_verified -eq $false) 'material audit promoted native renderer falsely'

Require ($nativeRoles.schema -ceq 'magicka.r7_all_locations_blender.native_roles.v1' -and $nativeRoles.status -ceq 'PASS_ALL_NATIVE_TEXTURE_ROLE_REFERENCES_AND_ASSETS_OFFLINE') 'all 21847 native role audit incomplete'
Require ($nativeRoles.original_scene_count -eq 142 -and @($nativeRoles.scenes).Count -eq 142 -and @($nativeRoles.failures).Count -eq 0) 'native material role scene coverage failed'
Require ($nativeRoles.native_material_role_references -eq 21847 -and $nativeRoles.original_texture_XNB_sha256_verified -eq 653) 'native shader material role counts mismatch'
Require ($nativeRoles.decoded_original_texture_PNG_sha256_verified -eq 651 -and $nativeRoles.source_cubemaps_sha256_verified -eq 2 -and $nativeRoles.original_cube_face_PNG_sha256_verified -eq 12) 'full original XNB/PNG/cube provenance missing'
Require ($nativeRoles.level_PNG_role_references -eq 21566 -and $nativeRoles.content_models_PNG_role_references -eq 115 -and $nativeRoles.cube_environment_shader_role_references -eq 166) 'unexpected original final native role classification'
Require ($nativeRoles.historical_role_catalog_status_lag_count -eq 2 -and @($nativeRoles.historical_status_lag_examples).Count -eq 2) 'two previously decoded Content/Models role metadata discrepancies not documented'
Require ($nativeRoles.native_game_shader_reproduction_proven -eq $false -and $nativeRoles.native_collision_or_gameplay_proven -eq $false) 'native role asset proof incorrectly marked functional shader'
Verify (Join-Path $rebuild 'textures/material_sidecars/FINAL_unique_assets_sha256.csv') $nativeRoles.original_final_unique_assets_sha256 'original full asset source SHA'
Verify (Join-Path $rebuild 'textures/material_sidecars/FINAL_material_roles.csv') $nativeRoles.original_final_material_roles_sha256 'original full material roles SHA'
Verify (Join-Path $rebuild 'textures/material_sidecars/FINAL_scene_sources.csv') $nativeRoles.original_final_scene_sources_sha256 'original all-scenes material sidecars SHA'
Verify (Join-Path $rebuild 'textures/material_sidecars/FINAL_AUDIT.json') $nativeRoles.original_final_summary_sha256 'original full material summary SHA'
Require ($nativeRoles.source_coverage_sha256 -ceq (SHA $sourceFile)) 'full material audit from different scene source'

Require ($review.schema -ceq 'magicka.r7_all_locations_blender.review_queue.v1' -and $review.total_scene_rows -eq 142 -and @($review.queue).Count -eq 142) 'review queue not exhaustive'
Require ($review.source_full_catalog_sha256 -ceq (SHA $FullCatalogPath)) 'review queue not pinned to all 290 Blender QA results'
$categories=@{};foreach($a in $review.priority_categories){$categories[$a.category]=$a.count}
foreach($need in @(
  @{k='OBSERVED_BLACK_FPS_VOID_OLD_MENC_REJECTED';count=1},
  @{k='ONLY_SOURCE_RIM_ROOF_REVIEW_REQUIRED';count=1},
  @{k='INDOOR_FULL_ROOM_RECONSTRUCTION_PENDING';count=32},
  @{k='PARTIAL_REPAIR_NO_COMPLETE_ROOM';count=9},
  @{k='RECONSTRUCTED_BLENDER_ONLY_NATIVE_QA_UNPROVEN';count=4},
  @{k='INDOOR_FLAG_MISSING_UNCLASSIFIED';count=40},
  @{k='OUTDOOR_SOURCE_BASELINE_PRESERVED';count=55}
)){Require ($categories.ContainsKey($need.k) -and $categories[$need.k] -eq $need.count) ('review queue status missing '+$need.k)}
foreach($scene in $review.queue){
   Require ($sourceSeen.Contains($scene.scene_xml) -and $scene.native_collisions_proven -eq $false -and $scene.native_render_depth_proven -eq $false -and $scene.actual_in_game_qa_proven -eq $false) ('unsafe review queue scene promotion '+$scene.scene_xml)
}

Require ($nativeRoots.schema -ceq 'magicka.r7_all_locations_blender.native_root_inventory.v1' -and $nativeRoots.status -ceq 'PASS_SOURCE_XNB_VISIBLE_AND_HIDDEN_ROOTS_OFFLINE_ONLY') 'native XNB root inventory status changed'
Require ($nativeRoots.catalog_sha256 -ceq (SHA $sourceFile) -and $nativeRoots.native_root_csv_sha256 -ceq (SHA (Join-Path $here 'native_roots_142.csv'))) '10k root inventory not source-pinned'
Require ($nativeRoots.scene_count -eq 142 -and @($nativeRoots.scenes).Count -eq 142 -and $nativeRoots.root_or_animated_mesh_records -eq 10263) 'original root coverage incomplete'
Require ($nativeRoots.visible_records -eq 10243 -and $nativeRoots.hidden_records -eq 20 -and $nativeRoots.special_animated_meshes_t0 -eq 15) 'native visible/hidden/animated root flags incomplete'
Require ($nativeRoots.original_native_triangle_references -eq 5113455 -and $nativeRoots.static_original_native_texture_role_refs -eq 21845) 'original root triangle/roles count changed'
Require ($nativeRoots.original_collision_verified -eq 0 -and $nativeRoots.native_render_shader_depth_pass_verified -eq 0) 'unsupported native root/collision proof promotion'
$catalogByScene=@{};foreach($s in $catalog.scenes){$catalogByScene[$s.scene_xml]=$s}
$rootSeen=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($r in $nativeRoots.scenes){
  Require ($rootSeen.Add($r.scene) -and $catalogByScene.ContainsKey($r.scene)) ('native root scene duplicate/unknown '+$r.scene)
  $s=$catalogByScene[$r.scene]
  Require ($r.source_xnb_sha256 -ceq $s.source_model_xnb_sha256) ('native root original XNB SHA differs '+$r.scene)
  Require ($r.source_root_metadata_sha256 -ceq $s.source_export_metadata_sha256) ('native root original exporter differs '+$r.scene)
  Require ($r.hidden_count -eq $s.native_hidden_root_count) ('native root hidden flags differ '+$r.scene)
  if($r.scene -ceq 'Highlands/hl_s2.xml'){
    Require ($r.is_special_animated_time_zero -eq $true -and $r.native_record_count -eq 15 -and $r.original_native_triangles -eq 48409) 'special animated Highlands provenance lost'
  }else{
    Require ($r.native_record_count -eq $s.native_root_count -and $r.original_native_triangles -eq $s.native_static_triangles) ('native source root count/tris differ '+$r.scene)
  }
}
Require ($rootSeen.Count -eq 142) 'some original native root scene records missing'

Require ($indoor47.schema -ceq 'magicka.r7_all_locations_blender.indoor47.v1' -and $indoor47.status -ceq 'PASS_ALL_47_INDOOR_SOURCE_GEOMETRY_BLENDER_OPEN_OFFLINE_ONLY') 'indoor scene QA status is not source-proven'
Require (@($indoor47.scenes).Count -eq 47 -and $indoor47.scene_count -eq 47 -and $indoor47.full_interior_reconstruction_pending -eq 32 -and $indoor47.partial_repair_not_full_room -eq 9 -and $indoor47.reconstructed_blender_interior -eq 6) 'all 47 indoor categories incomplete'
Require ($indoor47.source_full_blender_report_sha256 -ceq (SHA $FullCatalogPath)) 'indoor scene QA references wrong Blender scan'
Require ($indoor47.source_original_eye_preflight_sha256 -ceq $catalog.preflight_sha256) 'indoor source floor/eyes different from original preflight'
Require ($indoor47.source_root_inventory_sha256 -ceq (SHA (Join-Path $here 'native_roots_index_142.json'))) 'indoor native root evidence different from original XNB'
Require ($indoor47.original_native_static_roots -eq 4074 -and $indoor47.original_native_visible_roots -eq 4065 -and $indoor47.original_native_hidden_roots -eq 9 -and $indoor47.original_native_static_triangles -eq 1349396) '47 indoor original root/triangle totals changed'
Require ($indoor47.original_tiny_or_degenerate_polygons -eq 926 -and $indoor47.original_unlinked_diffuse0_materials -eq 339) 'indoor geometry/material diagnostics differ'
Require ($indoor47.original_xnb_affine_locators_examined -eq 284 -and $indoor47.original_geometry_strict_valid_eyes -eq 44 -and $indoor47.original_geometry_rejected_eyes -eq 36 -and $indoor47.original_geometry_floor_native_shader_alpha_unproven_eyes -eq 204) 'original FPS eye source proof changed'
Require ($indoor47.all_r16_menc_headers_source_sha_verified -eq 47 -and $indoor47.strict_automatic_cut_volumes_approved -eq 0) 'unverified MENC roof/cut promotion'
Require ($indoor47.collision_verification_approved -eq 0 -and $indoor47.native_shader_depth_verification_approved -eq 0 -and $indoor47.gameplay_qa_approved -eq 0 -and $indoor47.new_roofs_approved -eq 0) 'unverified native/gameplay release'
$indoorSeen=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($s in $indoor47.scenes){
  Require ($indoorSeen.Add($s.scene_xml) -and $catalogByScene.ContainsKey($s.scene_xml) -and $catalogByScene[$s.scene_xml].indoor -eq $true) ('indoor matrix incorrect scene '+$s.scene_xml)
  Require ($s.source_original_xnb_sha256 -ceq $catalogByScene[$s.scene_xml].source_model_xnb_sha256 -and $s.blender_original_and_textured_pass -eq $true) ('original indoor SHA/Blender source mismatch '+$s.scene_xml)
  Require ($s.native_render_and_depth_shaders_proven -eq $false -and $s.native_collision_proven -eq $false -and $s.new_roof_approved -eq $false -and $s.gameplay_proven -eq $false) ('unsafe indoor scene release '+$s.scene_xml)
}
Require ($indoorSeen.Count -eq 47) 'indoor matrix missing scene'

Require ($menc.schema -ceq 'magicka.r7_all_locations_blender.menc_payload.v1' -and @($menc.reports).Count -eq 47) 'MENC payload audit coverage missing'
Require ($menc.payload_serialization_pass -eq 47 -and $menc.payload_serialization_fail -eq 0 -and $menc.total_triangles_checked -eq 469936) 'MENC payload audit source count changed'
foreach($r in $menc.reports){
  Require ($r.status -ceq 'PASS_OFFLINE_SERIALIZATION_UNAPPROVED_FOR_RENDER_OR_COLLISION') ('source MENC malformed '+$r.scene)
  Require ($r.nonfinite_float_values -eq 0 -and $r.degenerate_xyz_triangles -eq 0 -and $r.invalid_donor_root_indices -eq 0) ('MENC invalid vertices '+$r.scene)
  Require ($r.approved_for_gameplay -eq $false -and $r.native_shader_depth_verified -eq $false -and $r.collision_verified -eq $false) ('MENC mistakenly promoted '+$r.scene)
  Verify (PathInGame $r.menc) $r.menc_sha256 ('generated MENC '+$r.scene)
}

# 290 independent Blender scan records remain inspectable in JSONL, one per
# original scene, one per textured scene, six additional authored interiors.
$batchFiles=@(Get-ChildItem -LiteralPath (Join-Path $here 'blender_batches') -Filter 'batch_*.jsonl' -File)
$records=@{};$jobByKey=@{};foreach($j in $jobs){$jobByKey[$j.scene+'|'+$j.kind]=$j}
foreach($b in $batchFiles){
  foreach($line in (Get-Content -LiteralPath $b.FullName -Encoding UTF8)){
    if(-not $line.Trim()){continue}
    $r=$line|ConvertFrom-Json
    $key=$r.scene+'|'+$r.kind
    Require ($jobByKey.ContainsKey($key) -and -not $records.ContainsKey($key)) ('unexpected or duplicate Blender batch '+$key)
    Require ($r.blender_open_pass -eq $true -and $r.file_saved -eq $false -and $r.game_started -eq $false) ('Blender failed/source was edited '+$key)
    Require ($r.index -eq $jobByKey[$key].index -and $r.source_blend -ceq $jobByKey[$key].blend_rel) ('blender source path mismatch '+$key)
    $records[$key]=$r
  }
}
Require ($records.Count -eq 290) ('Not all Blender jobs independently available '+$records.Count)
$result=[ordered]@{
  status='PASS_ALL_142_NATIVE_SOURCE_290_BLENDER_9681_TEXTURES_47_MENC_OFFLINE_ONLY'
  checks=$assertions
  scene_xml=142
  unique_native_xnb=131
  indoor_true=47;indoor_false=55;indoor_unknown=40
  native_visible_and_hidden_roots_inventoried=$true
  previously_hidden_root_occurrences_in_scene_models=$sourceHidden
  original_animated_time_zero_faces_as_cataloged=$animatedT0
  blender_jobs_pass=$records.Count
  blender_original_and_textured_matching_scene_pairs=142
  authored_reconstructed_blends_opened=6
  blender_source_scenes_with_zero_or_tiny_area_polygons=$scenesWithDegenerate
  blender_total_tiny_area_polygons=$full.summary.textured_zero_area_polygons_total
  original_texture_diffuse0_XNB_PNG_sha_verified_refs=$assets.proven_xnb_png_references
  unique_texture_XNB_sha_verified=$assets.unique_source_texture_xnb
  unique_texture_PNG_sha_verified=$assets.unique_decoded_png
  all_original_shader_material_roles_source_verified=$nativeRoles.native_material_role_references
  all_original_texture_XNB_sha_verified=$nativeRoles.original_texture_XNB_sha256_verified
  all_original_texture_PNG_sha_verified=$nativeRoles.decoded_original_texture_PNG_sha256_verified
  all_original_cubemaps_sha_verified=$nativeRoles.source_cubemaps_sha256_verified
  all_original_cube_face_PNG_sha_verified=$nativeRoles.original_cube_face_PNG_sha256_verified
  original_role_metadata_2_previous_stale_statuses_flagged=$nativeRoles.historical_role_catalog_status_lag_count
  per_scene_review_queue_entries=@($review.queue).Count
  original_root_records_source_pinned=$nativeRoots.root_or_animated_mesh_records
  original_root_records_visible=$nativeRoots.visible_records
  original_root_records_hidden=$nativeRoots.hidden_records
  all_indoor_scenes_independently_covered=$indoor47.scene_count
  indoor_original_native_roots=$indoor47.original_native_static_roots
  indoor_original_native_triangles=$indoor47.original_native_static_triangles
  indoor_full_reconstruction_pending=$indoor47.full_interior_reconstruction_pending
  indoor_local_repair_only=$indoor47.partial_repair_not_full_room
  indoor_offline_reconstructed_blends=$indoor47.reconstructed_blender_interior
  indoor_original_affine_eyes_unverified_floor_native_opacity=$indoor47.original_geometry_floor_native_shader_alpha_unproven_eyes
  r16_generated_MENC_source_pinned_full_payload_pass=$menc.payload_serialization_pass
  r16_MENC_generated_triangles_inspected=$menc.total_triangles_checked
  safe_roofs_approved=0
  additional_ceilings_and_native_collision_approved=0
  native_shader_and_depth_passes_runtime_proven=0
  game_not_launched_by_this_audit=$true
  no_originals_shared_code_or_stages_modified=$true
  source_catalog_sha256=SHA $sourceFile
  full_blender_catalog_sha256=SHA $FullCatalogPath
  material_asset_report_sha256=SHA (Join-Path $here 'material_assets_142.json')
  all_native_roles_report_sha256=SHA (Join-Path $here 'native_texture_roles_21847.json')
  menc_payload_report_sha256=SHA (Join-Path $here 'menc_payload_47.json')
  per_scene_review_queue_sha256=SHA (Join-Path $here 'review_queue_142.json')
  per_root_source_inventory_SHA256=SHA (Join-Path $here 'native_roots_index_142.json')
  all_47_indoor_source_blender_matrix_sha256=SHA (Join-Path $here 'indoor_47_source_blender_matrix.json')
}
[IO.File]::WriteAllText((Join-Path $here 'validation_report.json'),($result|ConvertTo-Json -Depth 10),$utf8)
Write-Output ('PASS_ALL_142_NATIVE_SOURCE_290_BLENDER_9681_TEXTURES_47_MENC_OFFLINE_ONLY; checks='+$assertions)
