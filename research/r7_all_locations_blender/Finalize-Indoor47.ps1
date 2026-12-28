[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$fullPath=Join-Path $here 'coverage_142_blender_verified.json'
$full=Get-Content -LiteralPath $fullPath -Raw -Encoding UTF8|ConvertFrom-Json
$preflightPath=[IO.Path]::GetFullPath((Join-Path $here '../../rebuild_all/enclosures/auto_eye_clearance_preflight/results_final/summary.json'))
$pre=Get-Content -LiteralPath $preflightPath -Raw -Encoding UTF8|ConvertFrom-Json
$rootPath=Join-Path $here 'native_roots_index_142.json'
$roots=Get-Content -LiteralPath $rootPath -Raw -Encoding UTF8|ConvertFrom-Json
$rows=New-Object 'System.Collections.Generic.List[object]'
$allTri=0;$allTiny=0;$allNativeRoots=0;$allVisible=0;$allHidden=0;$allUnlinked=0;$fullRepair=0;$local=0;$recon=0
foreach($r in $full.scenes){
  $s=$r.scene
  if($s.indoor -ne $true){continue}
  $allTri += [int]$s.native_static_triangles
  $allTiny += [int]$r.blender_textured.polygons_zero_or_near_zero_area
  $allNativeRoots += [int]$s.native_root_count
  $allVisible += [int]$s.native_visible_root_count
  $allHidden += [int]$s.native_hidden_root_count
  $allUnlinked += [int]$s.textured_diffuse0_unlinked
  switch($s.existing_reconstruction_status){
      'INTERIOR_RECONSTRUCTION_PENDING'{$fullRepair++}
      'LOCAL_GEOMETRY_REPAIR_ONLY_NOT_FULL_ROOM'{$local++}
      'RECONSTRUCTED_BLENDER_INTERIOR'{$recon++}
      default {throw ('FAIL_CLOSED indoor status unknown '+$s.scene_xml+' '+$s.existing_reconstruction_status)}
  }
  if(-not $s.source_file_integrity_pass -or -not $r.blender_offline_open_and_source_face_count_pass -or -not $s.r16_menc_header_verified){throw ('FAIL_CLOSED indoor source or Blender failure '+$s.scene_xml)}
  $rows.Add([pscustomobject]@{
     scene_xml=$s.scene_xml;model=$s.source_model;source_xnb_relative=$s.source_model_xnb;source_original_xnb_sha256=$s.source_model_xnb_sha256
     original_scene_xml_sha256=$s.scene_xml_sha256;source_original_obj_sha256=$s.source_original_obj_sha256
     native_static_roots=$s.native_root_count;native_visible_roots=$s.native_visible_root_count;native_hidden_roots=$s.native_hidden_root_count;native_static_tris=$s.native_static_triangles
     blender_original_sha256=$s.source_blender_sha256;blender_textured_sha256=$s.textured_blender_sha256
     blender_original_face_count=$r.blender_original.faces;blender_textured_face_count=$r.blender_textured.faces
     blender_original_and_textured_pass=$r.blender_offline_open_and_source_face_count_pass
     original_degenerate_or_tiny_polygons=$r.blender_textured.polygons_zero_or_near_zero_area;original_missing_external_images=$r.blender_textured.missing_external_image_count
     linked_source_diffuse0=$s.textured_diffuse0_linked;unlinked_source_diffuse0=$s.textured_diffuse0_unlinked
     actual_reconstruction_status=$s.existing_reconstruction_status;existing_reconstruction_blender_sha256=$s.reconstructed_blender_sha256
     reconstructed_blender_faces=if($null -ne $r.blender_reconstructed){$r.blender_reconstructed.faces}else{$null}
     r16_menc_source_header_sha256=$s.r16_menc_sha256;r16_menc_triangle_count=$s.r16_menc_triangles
     original_affine_markers=$s.native_affine_marker_count;original_floor_opacity_unverified_probes=$s.native_floor_opacity_unverified_eyes
     native_render_and_depth_shaders_proven=$false;native_collision_proven=$false;new_roof_approved=$false;gameplay_proven=$false
     release_blockers=($s.release_blockers -join '|')
  })|Out-Null
}
if($rows.Count -ne 47 -or $fullRepair -ne 32 -or $local -ne 9 -or $recon -ne 6){throw 'FAIL_CLOSED expected 47=32+9+6 indoor scenes'}
if($allTri -ne 1349396 -or $allNativeRoots -ne 4074 -or $allVisible -ne 4065 -or $allHidden -ne 9 -or $allTiny -ne 926 -or $allUnlinked -ne 339){throw 'FAIL_CLOSED indoor source stats disagree with source XNB and Blender'}
if($pre.source_proven_scenes -ne 47 -or $pre.source_original_affine_locators_scanned -ne 284 -or $pre.source_valid_eyes -ne 44 -or $pre.source_rejected_eyes -ne 36 -or $pre.source_geometry_clear_floor_native_opacity_unverified -ne 204 -or $pre.automatic_cut_volumes_approved -ne 0){throw 'FAIL_CLOSED original floor/camera preflight source proof changed'}
$output=[ordered]@{
   schema='magicka.r7_all_locations_blender.indoor47.v1'
   status='PASS_ALL_47_INDOOR_SOURCE_GEOMETRY_BLENDER_OPEN_OFFLINE_ONLY'
   source_full_blender_report_sha256=(Get-FileHash -LiteralPath $fullPath -Algorithm SHA256).Hash.ToLowerInvariant()
   source_original_eye_preflight_sha256=(Get-FileHash -LiteralPath $preflightPath -Algorithm SHA256).Hash.ToLowerInvariant()
   source_root_inventory_sha256=(Get-FileHash -LiteralPath $rootPath -Algorithm SHA256).Hash.ToLowerInvariant()
   scene_count=$rows.Count;full_interior_reconstruction_pending=$fullRepair;partial_repair_not_full_room=$local;reconstructed_blender_interior=$recon
   original_native_static_roots=$allNativeRoots;original_native_visible_roots=$allVisible;original_native_hidden_roots=$allHidden
   original_native_static_triangles=$allTri;blender_original_and_textured_pass=47
   original_tiny_or_degenerate_polygons=$allTiny;original_unlinked_diffuse0_materials=$allUnlinked
   all_r16_menc_headers_source_sha_verified=47
   original_xnb_affine_locators_examined=$pre.source_original_affine_locators_scanned
   original_geometry_strict_valid_eyes=$pre.source_valid_eyes
   original_geometry_rejected_eyes=$pre.source_rejected_eyes
   original_geometry_floor_native_shader_alpha_unproven_eyes=$pre.source_geometry_clear_floor_native_opacity_unverified
   strict_automatic_cut_volumes_approved=$pre.automatic_cut_volumes_approved
   collision_verification_approved=0
   native_shader_depth_verification_approved=0
   gameplay_qa_approved=0
   new_roofs_approved=0
   original_game_and_shared_code_unchanged=$true
   original_game_not_launched=$true
   scenes=@($rows.ToArray())
}
$csv=Join-Path $here 'indoor_47_source_blender_matrix.csv'
$json=Join-Path $here 'indoor_47_source_blender_matrix.json'
$rows|Export-Csv -LiteralPath $csv -NoTypeInformation -Encoding UTF8
[IO.File]::WriteAllText($json,($output|ConvertTo-Json -Depth 15),(New-Object Text.UTF8Encoding($false)))
Write-Output ('PASS_ALL_47_INDOOR_BLENDER scene='+$rows.Count+' pending='+$fullRepair+' partial='+$local+' rebuilt_blender='+$recon+' roots='+$allNativeRoots+' native_tris='+$allTri+' unknown_floor_eye='+$pre.source_geometry_clear_floor_native_opacity_unverified)
