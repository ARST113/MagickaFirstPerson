[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$game=[IO.Path]::GetFullPath((Join-Path $here '../../..'))
$utf8=New-Object Text.UTF8Encoding($false)
$catalog=Get-Content -LiteralPath (Join-Path $here 'coverage_142.json') -Raw -Encoding UTF8|ConvertFrom-Json
$jobs=Get-Content -LiteralPath (Join-Path $here 'blender_jobs.json') -Raw -Encoding UTF8|ConvertFrom-Json
if(@($catalog.scenes).Count -ne 142 -or @($jobs).Count -ne 290){throw 'FAIL_CLOSED catalog or Blender jobs incomplete'}
$keyed=@{};$errors=New-Object 'System.Collections.Generic.List[string]';$pass=0;$count=0
$batchDir=Join-Path $here 'blender_batches'
$files=@(Get-ChildItem -LiteralPath $batchDir -Filter 'batch_*.jsonl' -File|Sort-Object Name)
foreach($file in $files){
  foreach($line in (Get-Content -LiteralPath $file.FullName -Encoding UTF8)){
    if([string]::IsNullOrWhiteSpace($line)){continue}
    try{$r=$line|ConvertFrom-Json}catch{throw ('FAIL_CLOSED invalid Blender JSONL in '+$file.Name)}
    $key=$r.scene+'|'+$r.kind
    if($keyed.ContainsKey($key)){throw ('FAIL_CLOSED duplicate Blender job '+$key)}
    if(-not (@('original','textured','reconstructed') -contains $r.kind)){throw ('Unknown Blender kind '+$r.kind)}
    $keyed[$key]=$r
    if($r.blender_open_pass){$pass++}else{$errors.Add($key+': '+($r.errors -join ' / '))|Out-Null}
    $count++
  }
}
if($count -ne @($jobs).Count){throw ('FAIL_CLOSED Blender coverage incomplete '+$count+'/290')}
foreach($job in $jobs){
    $key=$job.scene+'|'+$job.kind
    if(-not $keyed.ContainsKey($key)){throw ('FAIL_CLOSED missing Blender job '+$key)}
    $r=$keyed[$key]
    if($r.index -ne $job.index -or $r.source_blend -cne $job.blend_rel){throw ('FAIL_CLOSED Blender job/asset path mismatch '+$key)}
}
$byScene=@{};$fullRows=New-Object 'System.Collections.Generic.List[object]'
$imageMissingTotal=0;$zeroAreaTotal=0;$nonTriTotal=0;$sourceMismatchCount=0
foreach($s in $catalog.scenes){
    $original=$keyed[$s.scene_xml+'|original']
    $textured=$keyed[$s.scene_xml+'|textured']
    if($null -eq $original -or $null -eq $textured){throw ('FAIL_CLOSED source/textured Blender not loaded '+$s.scene_xml)}
    $reconstructed=if($null -ne $s.reconstructed_blender){$keyed[$s.scene_xml+'|reconstructed']}else{$null}
    if($null -ne $s.reconstructed_blender -and $null -eq $reconstructed){throw ('FAIL_CLOSED reconstructed Blender not scanned '+$s.scene_xml)}
    if($original.faces -ne $s.source_blender_faces -or $textured.faces -ne $s.source_blender_faces){$sourceMismatchCount++}
    $sourcePairPass=($original.blender_open_pass -and $textured.blender_open_pass -and $original.faces -eq $textured.faces)
    $reconPass=($null -eq $reconstructed -or $reconstructed.blender_open_pass)
    $all3=$sourcePairPass -and $reconPass
    $imageMissingTotal += [int]$textured.missing_external_image_count
    $zeroAreaTotal += [int]$textured.polygons_zero_or_near_zero_area
    $nonTriTotal += [int]$textured.polygons_nontriangular
    $fullRows.Add([pscustomobject]@{
      scene=$s
      blender_original=$original
      blender_textured=$textured
      blender_reconstructed=$reconstructed
      blender_offline_open_and_source_face_count_pass=$all3
      native_collision_and_gameplay_not_verified=$true
      native_shader_depth_not_verified=$true
      new_menc_unapproved=$true
    })|Out-Null
}
$out=[ordered]@{
   schema='magicka.r7_all_locations_blender.full_coverage.v1'
   native_catalog_sha256=(Get-FileHash -LiteralPath (Join-Path $here 'coverage_142.json') -Algorithm SHA256).Hash.ToLowerInvariant()
   blender_jobs_sha256=(Get-FileHash -LiteralPath (Join-Path $here 'blender_jobs.json') -Algorithm SHA256).Hash.ToLowerInvariant()
   scan_script_sha256=(Get-FileHash -LiteralPath (Join-Path $here 'BlenderScan.py') -Algorithm SHA256).Hash.ToLowerInvariant()
   no_game_launched=$true
   no_game_code_or_stages_modified=$true
   no_generated_enclosure_enabled=$true
   native_shader_collision_or_playability_verification_count=0
   summary=[ordered]@{
      total_source_xml_scenes=142;distinct_source_xnb_models=131;blender_jobs_expected=290;blender_jobs_scanned=$count;blender_jobs_open_pass=$pass;blender_jobs_open_fail=$count-$pass
      source_pair_geometry_and_blend_pass=@($fullRows|Where-Object {$_.blender_offline_open_and_source_face_count_pass}).Count
      source_pair_geometry_or_blend_fail=@($fullRows|Where-Object {-not $_.blender_offline_open_and_source_face_count_pass}).Count
      reconstructed_blender_total=6;reconstructed_blender_open_pass=@($fullRows|Where-Object {$null -ne $_.blender_reconstructed -and $_.blender_reconstructed.blender_open_pass}).Count
      source_faces_mismatch_count=$sourceMismatchCount
      textured_missing_image_reference_total=$imageMissingTotal;textured_zero_area_polygons_total=$zeroAreaTotal;textured_nontriangular_polygons_total=$nonTriTotal
      native_collisions_verified=0;native_shader_passes_verified=0;native_gameplay_qa_verified=0
   }
   blender_failures=@($errors.ToArray())
   scenes=@($fullRows.ToArray())
}
$jsonOutput=Join-Path $here 'coverage_142_blender_verified.json'
$csvOutput=Join-Path $here 'coverage_142_blender_verified.csv'
[IO.File]::WriteAllText($jsonOutput,($out|ConvertTo-Json -Depth 22),$utf8)
$fullRows|ForEach-Object {
  $s=$_.scene;$o=$_.blender_original;$t=$_.blender_textured;$r=$_.blender_reconstructed
  [pscustomobject]@{
   scene=$s.scene_xml;model=$s.source_model;source_xml_sha256=$s.scene_xml_sha256;source_xnb_sha256=$s.source_model_xnb_sha256;indoor=$s.indoor
   source_blender_sha256=$s.source_blender_sha256;textured_blender_sha256=$s.textured_blender_sha256;reconstructed_blender_sha256=$s.reconstructed_blender_sha256
   original_open_pass=$o.blender_open_pass;original_faces=$o.faces;original_meshes=$o.mesh_object_count;textured_open_pass=$t.blender_open_pass;textured_faces=$t.faces;textured_meshes=$t.mesh_object_count
   textured_missing_images=$t.missing_external_image_count;textured_zero_area_polygons=$t.polygons_zero_or_near_zero_area;textured_uv_missing_meshes=$t.meshes_with_zero_uv_layers
   reconstructed_open_pass=if($null -ne $r){$r.blender_open_pass}else{$null};reconstructed_faces=if($null -ne $r){$r.faces}else{$null};reconstructed_meshes=if($null -ne $r){$r.mesh_object_count}else{$null}
   native_static_roots=$s.native_root_count;native_visible_roots=$s.native_visible_root_count;native_animated_t0_triangles=$s.native_animated_t0_triangles
   source_integrity_pass=$s.source_file_integrity_pass;blender_source_count_pass=$_.blender_offline_open_and_source_face_count_pass
   roof_review_status=$s.roof_review_status;reconstruction_status=$s.existing_reconstruction_status;r16_menc_header_verified=$s.r16_menc_header_verified
   source_release_blockers=($s.release_blockers -join '|');blender_errors=(($o.errors+$t.errors+$(if($null -ne $r){$r.errors}else{@()})) -join '|')
  }
}|Export-Csv -LiteralPath $csvOutput -NoTypeInformation -Encoding UTF8
Write-Output ('BLENDER_FINALIZED scene='+$fullRows.Count+' jobs='+$count+' pass='+$pass+' fail='+($count-$pass)+' original_textured_count_pass='+$out.summary.source_pair_geometry_and_blend_pass+' missing_images='+$imageMissingTotal)
