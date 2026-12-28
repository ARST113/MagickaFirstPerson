[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$source=Get-Content -LiteralPath (Join-Path $here 'coverage_142_blender_verified.json') -Raw -Encoding UTF8|ConvertFrom-Json
if(@($source.scenes).Count -ne 142){throw 'FAIL_CLOSED no exhaustive source and Blender proof'}
$queue=New-Object 'System.Collections.Generic.List[object]'
foreach($row in $source.scenes){
  $s=$row.scene;$scene=$s.scene_xml
  $kind='';$rank=0;$next=''
  if($scene -ceq 'WizardCastle/wc_s1.xml'){
    $kind='OBSERVED_BLACK_FPS_VOID_OLD_MENC_REJECTED';$rank=0
    $next='Use research/r7_wc_s1_reconstruction/ source-visible wall-rim proof, actual original start-floor physics, native FX2 pass mapping and apron clearance; no existing MENC enable'
  }elseif($scene -ceq 'Swamp/sw_s2S.xml'){
    $kind='ONLY_SOURCE_RIM_ROOF_REVIEW_REQUIRED';$rank=1
    $next='Review exact 4-vertex/2-triangle original source rim and all 17 floor witness probes, exclude door/arch/portal overlaps, prove native depth/material and collision before staged candidate'
  }elseif($s.existing_reconstruction_status -ceq 'INTERIOR_RECONSTRUCTION_PENDING'){
    $kind='INDOOR_FULL_ROOM_RECONSTRUCTION_PENDING';$rank=2
    $next='Manually model from original source wall/corridor roots and real native passage apertures, separate architectural floor/root material from furniture; Blender offline source-bounded BVH and eye routes'
  }elseif($s.existing_reconstruction_status -ceq 'LOCAL_GEOMETRY_REPAIR_ONLY_NOT_FULL_ROOM'){
    $kind='PARTIAL_REPAIR_NO_COMPLETE_ROOM';$rank=3
    $next='Review existing localized repair root/triangle IDs, keep native floor and openings, determine if a bounded closure is possible; validate all source routes in Blender'
  }elseif($s.existing_reconstruction_status -ceq 'RECONSTRUCTED_BLENDER_INTERIOR'){
    $kind='RECONSTRUCTED_BLENDER_ONLY_NATIVE_QA_UNPROVEN';$rank=4
    $next='Offline check authored mesh boundary topology, original XNB donor UV/Color0 and geometry, native shader/depth/physics; do not equate Blender preview with game QA'
  }elseif($null -eq $s.indoor){
    $kind='INDOOR_FLAG_MISSING_UNCLASSIFIED';$rank=5
    $next='Determine intended indoor/outdoor scene from original XML and source envelope, avoid automated roof/sky until classification proven'
  }else{
    $kind='OUTDOOR_SOURCE_BASELINE_PRESERVED';$rank=6
    $next='Preserve original outdoor sky/horizon and source mesh, no automatic enclosure; check FPS-level behavior only under separate game-controlled QA'
  }
  $blocks=New-Object 'System.Collections.Generic.List[string]'
  foreach($b in $s.release_blockers){$blocks.Add($b)|Out-Null}
  if($row.blender_textured.polygons_zero_or_near_zero_area -gt 0){$blocks.Add('SOURCE_ZERO_OR_TINY_AREA_POLYGONS_REVIEW_ONLY')|Out-Null}
  if($s.textured_diffuse0_unlinked -gt 0){$blocks.Add('CONSERVATIVE_DIFFUSE0_UNLINKED_NOT_AUTOMATICALLY_MISSING')|Out-Null}
  $queue.Add([pscustomobject]@{
     rank=$rank;review_category=$kind;scene_xml=$scene;native_model_xnb=$s.source_model_xnb;source_xnb_sha256=$s.source_model_xnb_sha256;indoor=$s.indoor
     native_static_roots=$s.native_root_count;native_visible_roots=$s.native_visible_root_count;native_hidden_roots=$s.native_hidden_root_count
     native_static_triangles=$s.native_static_triangles;source_blender_faces=$s.source_blender_faces;source_animated_t0_triangles=$s.native_animated_t0_triangles
     original_blender_offline_pass=$row.blender_original.blender_open_pass;textured_blender_offline_pass=$row.blender_textured.blender_open_pass;reconstructed_blender_offline_pass=if($null -ne $row.blender_reconstructed){$row.blender_reconstructed.blender_open_pass}else{$null}
     source_0_area_polygons=$row.blender_textured.polygons_zero_or_near_zero_area;original_materials_unlinked_diffuse0=$s.textured_diffuse0_unlinked
     roof_review_status=$s.roof_review_status;source_rim_cycles=$s.roof_rim_cycles;MENC_header_source_pinned=$s.r16_menc_header_verified;MENC_triangles=$s.r16_menc_triangles;original_floor_opacity_unknown_eyes=$s.native_floor_opacity_unverified_eyes
     native_collisions_proven=$false;native_render_depth_proven=$false;actual_in_game_qa_proven=$false
     next_offline_action=$next;blocking_facts=($blocks.ToArray() -join '|')
  })|Out-Null
}
$sorted=@($queue|Sort-Object rank,scene_xml)
if($sorted.Count -ne 142){throw 'FAIL_CLOSED review queue incomplete'}
$sorted |Export-Csv -LiteralPath (Join-Path $here 'review_queue_142.csv') -NoTypeInformation -Encoding UTF8
$counter=@($sorted|Group-Object review_category|ForEach-Object {[ordered]@{category=$_.Name;count=$_.Count}})
$out=[ordered]@{
  schema='magicka.r7_all_locations_blender.review_queue.v1'
  status='SOURCE_PINNED_OFFLINE_REVIEW_PRIORITIES_NO_NATIVE_GAME_APPROVAL'
  source_full_catalog_sha256=(Get-FileHash -LiteralPath (Join-Path $here 'coverage_142_blender_verified.json') -Algorithm SHA256).Hash.ToLowerInvariant()
  total_scene_rows=142
  priority_categories=$counter
  queue=$sorted
  original_game_and_stages_not_modified=$true
}
[IO.File]::WriteAllText((Join-Path $here 'review_queue_142.json'),($out|ConvertTo-Json -Depth 15),(New-Object Text.UTF8Encoding($false)))
Write-Output ('REVIEW_QUEUE source_pinned 142 scenes; P0 wc_s1=1 P1 sw_s2S=1 pending_full=32 partial_local=9 other_blender_complete=4 indoor_unknown=40 outdoor=55')
