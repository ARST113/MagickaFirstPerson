<#
Offline-only exhaustive Magicka scene catalog. Reads installed Content, prior
derived output/Blender/MENC artifacts. All writes stay under this new research
directory. No game launch, no executable patch, no original edits or exports.
#>
[CmdletBinding()]
param([switch]$NoHashLargeBlends)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$rebuild=Join-Path $mod 'rebuild_all'
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$utf8=New-Object Text.UTF8Encoding($false)
$hcache=@{}
function Json([string]$path){return Get-Content -LiteralPath $path -Raw -Encoding UTF8|ConvertFrom-Json}
function FileHash([string]$path){
  if([string]::IsNullOrWhiteSpace($path) -or -not (Test-Path -LiteralPath $path -PathType Leaf)){return $null}
  $full=[IO.Path]::GetFullPath($path)
  if(-not $hcache.ContainsKey($full)){
    $before=Get-Item -LiteralPath $full
    $hash=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()
    $after=Get-Item -LiteralPath $full
    if($before.Length -ne $after.Length -or $before.LastWriteTimeUtc.Ticks -ne $after.LastWriteTimeUtc.Ticks){throw ('Concurrent source change: '+$full)}
    $hcache[$full]=$hash
  }
  return $hcache[$full]
}
function Exists([string]$path){return (-not [string]::IsNullOrWhiteSpace($path) -and (Test-Path -LiteralPath $path -PathType Leaf))}
function Rel([string]$path){
  if([string]::IsNullOrWhiteSpace($path)){return $null}
  $value=[IO.Path]::GetFullPath($path)
  $prefix=$game.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
  if(-not $value.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw ('Source not inside game root: '+$value)}
  return $value.Substring($prefix.Length).Replace('\','/')
}
function SameSha($actual,$expected){return (-not [string]::IsNullOrEmpty($actual) -and -not [string]::IsNullOrEmpty($expected) -and $actual.Equals($expected,[StringComparison]::OrdinalIgnoreCase))}
function PushBlock([System.Collections.Generic.List[string]]$list,[string]$item){if(-not $list.Contains($item)){$list.Add($item)|Out-Null}}
function CheckMenc([string]$path,[string]$originalSha,[string]$originalRelative){
  if(-not (Exists $path)){return [ordered]@{present=$false;header_verified=$false;triangles=0;groups=0;sha256=$null;why='MISSING'}}
  $out=[ordered]@{present=$true;header_verified=$false;triangles=0;groups=0;sha256=(FileHash $path);why='UNVERIFIED'}
  $reader=$null
  try{
    $reader=New-Object IO.BinaryReader([IO.File]::OpenRead($path))
    $magic=[Text.Encoding]::ASCII.GetString($reader.ReadBytes(4));$version=$reader.ReadInt32();$nameLen=$reader.ReadInt32();$groupCount=$reader.ReadInt32()
    if($magic -cne 'MENC' -or $version -ne 1 -or $nameLen -lt 1 -or $nameLen -gt 1024 -or $groupCount -lt 1 -or $groupCount -gt 10000){$out.why='INVALID_MENC_HEADER';return $out}
    $embeddedPath=[Text.Encoding]::UTF8.GetString($reader.ReadBytes($nameLen)).Replace('\','/')
    $embeddedHash=([BitConverter]::ToString($reader.ReadBytes(32)) -replace '-','').ToLowerInvariant()
    if(-not (SameSha $embeddedHash $originalSha) -or $embeddedPath -cne $originalRelative){$out.why='MISMATCH_ORIGINAL_XNB_PATH_OR_SHA';return $out}
    $total=0
    for($i=0;$i -lt $groupCount;$i++){
       $null=$reader.ReadInt32() # donor native root
       $vertices=$reader.ReadInt32()
       if($vertices -le 0 -or ($vertices%3) -ne 0 -or $vertices -gt 30000000){$out.why='BAD_VERTEX_COUNT';return $out}
       $remaining=[long]$vertices*60
       if(($reader.BaseStream.Position + $remaining) -gt $reader.BaseStream.Length){$out.why='TRUNCATED_MENC';return $out}
       [void]$reader.BaseStream.Seek($remaining,[IO.SeekOrigin]::Current)
       $total += $vertices/3
    }
    if($reader.BaseStream.Position -ne $reader.BaseStream.Length){$out.why='TRAILING_MENC_BYTES';return $out}
    $out.header_verified=$true;$out.triangles=[int]$total;$out.groups=$groupCount;$out.why='SOURCE_XNB_HEADER_ONLY_NOT_RUNTIME_VERIFIED'
  }catch{$out.why='MENC_PARSE_EXCEPTION: '+$_.Exception.Message}
  finally{if($null -ne $reader){$reader.Dispose()}}
  return $out
}

$manifestPath=Join-Path $rebuild 'output/scene_manifest.json'
$progressPath=Join-Path $rebuild 'enclosures/rooms_20261109/scene_progress_142.json'
$overviewPath=Join-Path $rebuild 'output/reconstruction_overview.json'
$roofPath=Join-Path $rebuild 'ceilings/all142_complete_blender/roof_candidate_manifest.json'
$preflightPath=Join-Path $rebuild 'enclosures/auto_eye_clearance_preflight/results_final/summary.json'
$nativeOpacityPath=Join-Path $rebuild 'enclosures/native_floor_opacity_47/validation_report.json'
$source=Json $manifestPath
$progress=Json $progressPath
$overview=Json $overviewPath
$roof=Json $roofPath
$preflight=Json $preflightPath
$opacity=Json $nativeOpacityPath
if($source.Count -ne 142 -or @($progress.scenes).Count -ne 142 -or @($overview.scenes).Count -ne 142 -or @($roof.models).Count -ne 131){throw 'FAIL_CLOSED catalogs disagree with 142-scene/131-model invariant'}
$progressByScene=@{};foreach($s in $progress.scenes){$key=$s.scene.Replace('\','/');if($progressByScene.ContainsKey($key)){throw 'Duplicate progress scene'};$progressByScene[$key]=$s}
$overviewByScene=@{};foreach($s in $overview.scenes){$overviewByScene[$s.scene.Replace('\','/')]=$s}
$roofByModel=@{};foreach($s in $roof.models){$roofByModel[$s.model]=$s}
$preflightByScene=@{};foreach($s in $preflight.scene_reports){$preflightByScene[$s.scene.Replace('\','/')]=$s}
$rows=New-Object 'System.Collections.Generic.List[object]'
$seenScene=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$catalogFailures=New-Object 'System.Collections.Generic.List[string]'
$index=0
foreach($entry in $source){
  $index++
  $scene=$entry.scene.Replace('\','/')
  if(-not $seenScene.Add($scene)){throw ('FAIL_CLOSED duplicate scene '+$scene)}
  $parts=$scene.Split('/');$model=$entry.model
  $folder=($parts[0..($parts.Length-2)] -join '/')
  $stem=[IO.Path]::GetFileNameWithoutExtension($parts[-1])
  $xmlPath=Join-Path (Join-Path $game 'Content/Levels') $scene
  $xnbPath=[IO.Path]::GetFullPath($entry.model_path)
  $expectedXnb=Join-Path (Join-Path $game 'Content/Levels') (($folder+'/'+$model+'.xnb'))
  $sceneFileStem=($folder+'/'+$stem)
  $obj=Join-Path $rebuild ('output/geometry_obj/'+$sceneFileStem+'.obj')
  $export=Join-Path $rebuild ('output/geometry_obj/'+$sceneFileStem+'.export.json')
  # The historic wc_s1 exporter was an independently verified pilot outside
  # output/geometry_obj. Its original OBJ is NOT absent or corrupted.
  if($scene -ceq 'WizardCastle/wc_s1.xml'){
    $obj=Join-Path $rebuild 'exports/wc_s1.obj'
    $export=Join-Path $rebuild 'exports/wc_s1.export.json'
  }
  $baseBlend=Join-Path $rebuild ('output/blender_scenes/'+$sceneFileStem+'.blend')
  $baseReport=Join-Path $rebuild ('output/blender_reports/'+$sceneFileStem+'.json')
  $texBlend=Join-Path $rebuild ('materialized/scenes/'+$sceneFileStem+'.blend')
  $materialReport=Join-Path $rebuild ('materialized/reports/'+$sceneFileStem+'.materials.json')
  $p=$progressByScene[$scene];$o=$overviewByScene[$scene]
  # Two XMLs use ../cross-directory XNB references. The roof inventory is
  # keyed by canonical XNB basename, not the raw path string in their XML.
  $modelCanonical=[IO.Path]::GetFileNameWithoutExtension($xnbPath)
  $roofData=$roofByModel[$modelCanonical]
  $block=New-Object 'System.Collections.Generic.List[string]'
  $fails=New-Object 'System.Collections.Generic.List[string]'
  if($null -eq $p -or $null -eq $o -or $null -eq $roofData){PushBlock $fails 'MISSING_CATALOG_ROW'}
  if(-not (Exists $xmlPath) -or -not (Exists $xnbPath) -or -not (Exists $export) -or -not (Exists $baseReport) -or -not (Exists $materialReport)){PushBlock $fails 'MISSING_REQUIRED_SOURCE_OR_REPORT'}
  $xmlHash=FileHash $xmlPath;$xnbHash=FileHash $xnbPath
  $objHash=FileHash $obj;$exportHash=FileHash $export
  $baseBlendHash=if($NoHashLargeBlends){$null}else{FileHash $baseBlend}
  $texBlendHash=if($NoHashLargeBlends){$null}else{FileHash $texBlend}
  $baseReportHash=FileHash $baseReport;$materialReportHash=FileHash $materialReport
  if(-not $xnbPath.Equals([IO.Path]::GetFullPath($expectedXnb),[StringComparison]::OrdinalIgnoreCase)){PushBlock $fails 'XNB_NOT_AT_EXACT_XML_MODEL_PATH'}
  $xmlDeclaredModel=$null;$xmlIndoor=$null;$xmlCollisionTags=0
  if(Exists $xmlPath){
    try{
      $xml=New-Object Xml.XmlDocument;$xml.Load($xmlPath)
      if($xml.DocumentElement.Name -cne 'Scene'){PushBlock $fails 'NOT_SCENE_XML'}
      $declared=$xml.SelectSingleNode('/Scene/model');if($null -ne $declared){$xmlDeclaredModel=$declared.InnerText.Trim()}
      $ind=$xml.SelectSingleNode('/Scene/Indoor');if($null -ne $ind){$xmlIndoor=$ind.InnerText.Trim()}
      $xmlCollisionTags=@($xml.SelectNodes("//*[contains(translate(local-name(),'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'collision')]")).Count
      if($xmlDeclaredModel -cne $model){PushBlock $fails 'XML_MODEL_DIFFERS_FROM_MANIFEST'}
      if($null -ne $ind -and $ind.InnerText.Trim().ToLowerInvariant() -notin @('true','false')){PushBlock $fails 'UNPARSEABLE_INDOOR_FLAG'}
    }catch{PushBlock $fails ('XML_PARSE_FAILED: '+$_.Exception.Message)}
  }
  $exportData=$null;$qa=$null;$mat=$null
  if(Exists $export){try{$exportData=Json $export}catch{PushBlock $fails 'EXPORT_JSON_INVALID'}}
  if(Exists $baseReport){try{$qa=Json $baseReport}catch{PushBlock $fails 'BLENDER_REPORT_INVALID'}}
  if(Exists $materialReport){try{$mat=Json $materialReport}catch{PushBlock $fails 'MATERIAL_REPORT_INVALID'}}
  $rootCount=0;$visibleRoots=0;$hiddenRoots=0;$additiveRoots=0;$shadowRoots=0;$nativeTris=0;$animatedTris=0;$animatedMeshes=0;$sourceTextureRoles=0;$sourceCollisionSerializedProof='NOT_PROVEN_BY_STATIC_EXPORT'
  if($null -ne $exportData){
     if(-not (SameSha $exportData.source_sha256 $xnbHash)){PushBlock $fails 'EXPORT_ORIGINAL_XNB_SHA_MISMATCH'}
     if($exportData.PSObject.Properties.Name -contains 'roots'){
       foreach($root in $exportData.roots){
          $rootCount++;$nativeTris += [int]$root.primitive_count
          if($root.visible_in_game){$visibleRoots++}else{$hiddenRoots++}
          if($root.effect -eq 'AdditiveEffect'){$additiveRoots++}
          if($root.cast_shadows){$shadowRoots++}
          foreach($ref in $root.texture_refs){if(-not [string]::IsNullOrWhiteSpace($ref.xnb_ref)){$sourceTextureRoles++}}
       }
     }elseif($model -eq 'hl_s2' -and $exportData.source_bi_tree_roots -eq 0){
       foreach($animated in $exportData.objects){
         $animatedMeshes++;$animatedTris += [int]$animated.triangle_count
         if($animated.visible_in_game){$visibleRoots++}else{$hiddenRoots++}
         if($animated.cast_shadows){$shadowRoots++}
       }
       $rootCount=0;$nativeTris=0
       PushBlock $block 'SPECIAL_ANIMATED_LEVELMODEL_NO_STATIC_BITREE'
     }else{PushBlock $fails 'UNRECOGNIZED_NATIVE_XNB_EXPORT_SCHEMA'}
  }
  if($null -ne $qa){
     if($qa.schema_version -ne 2 -or $qa.status -cne 'ok'){PushBlock $fails 'BASE_BLENDER_REPORT_NOT_OK'}
     if(-not (SameSha $qa.source_obj.sha256 $objHash)){PushBlock $fails 'BASE_BLENDER_SOURCE_OBJ_SHA_MISMATCH'}
     if($null -ne $exportData){
        $expectedTriangles=if($exportData.PSObject.Properties.Name -contains 'exported_triangles'){$exportData.exported_triangles}else{$exportData.triangles}
        if($qa.source_obj.face_count -ne $expectedTriangles){PushBlock $fails 'EXPORT_VS_BLENDER_FACE_COUNT_MISMATCH'}
     }
     if($qa.geometry_edit_policy -notmatch '^none:'){PushBlock $fails 'ORIGINAL_GEOMETRY_WAS_EDITED'}
  }
  if($null -ne $mat){
     if($mat.status -cne 'ok' -or -not $mat.saved_geometry_identical_to_source_by_counts -or -not $mat.readback_saved_blend_passed){PushBlock $fails 'MATERIALIZED_SCENE_SOURCE_QA_FAILED'}
     if(-not (SameSha $mat.source_original_xnb $xnbHash) -or -not (SameSha $mat.source_original_obj $objHash) -or -not (SameSha $mat.source_qa_report $baseReportHash)){PushBlock $fails 'MATERIALIZED_SOURCE_PROVENANCE_MISMATCH'}
     if(-not $NoHashLargeBlends){
       if(-not (SameSha $mat.input_blend.sha256 $baseBlendHash)){PushBlock $fails 'SOURCE_BLENDER_SHA_MISMATCH'}
       if(-not (SameSha $mat.output_blend.sha256 $texBlendHash)){PushBlock $fails 'TEXTURED_BLENDER_SHA_MISMATCH'}
     }
  }
  if(-not (Exists $baseBlend) -or -not (Exists $texBlend)){PushBlock $fails 'MISSING_BLENDER_SCENE'}
  $materialMissing=0;$materialLinked=0;$materialInvalid=0;$materialNoDiffuse=0
  if($null -ne $mat){
    foreach($mm in $mat.materials){
      if($null -eq $mm.diffuse0){$materialNoDiffuse++;continue}
      if($mm.linked){$materialLinked++}else{$materialMissing++}
      if($mm.diffuse0.status -ceq 'PROVEN_EXACT_SOURCE_AND_PNG'){
        if(-not (Exists $mm.diffuse0.source_xnb) -or -not (Exists $mm.diffuse0.decoded_png)){ $materialInvalid++;continue }
      }
    }
    if($materialInvalid -gt 0){PushBlock $fails 'MATERIAL_REFERENCED_SOURCE_ASSET_MISSING'}
    # Unlinked diffuse0 is a deliberate conservative restriction, not an invalid original.
    if($materialMissing -gt 0){PushBlock $block 'DIFFUSE0_NOT_ATTACHED_IN_CONSERVATIVE_BLEND'}
  }
  $expectedOverlay=if($null -ne $p){$p.original_textured_blend}else{$null}
  $overlayExisting=Exists $expectedOverlay
  $overlaySha=if($overlayExisting -and -not $NoHashLargeBlends){FileHash $expectedOverlay}else{$null}
  if(-not $overlayExisting){PushBlock $block 'SCENE_OVERLAY_BLENDER_MISSING'}
  $reconPath=if($null -ne $p){$p.reconstructed_blend}else{''}
  $reconPresent=Exists $reconPath
  $reconSha=if($reconPresent -and -not $NoHashLargeBlends){FileHash $reconPath}else{$null}
  if($null -ne $p -and $p.status -eq 'RECONSTRUCTED_BLENDER_INTERIOR' -and -not $reconPresent){PushBlock $fails 'RECONSTRUCTED_ROOM_BLEND_MISSING'}
  if($null -ne $p -and $p.status -eq 'INTERIOR_RECONSTRUCTION_PENDING'){PushBlock $block 'INDOOR_RECONSTRUCTION_PENDING'}
  if($null -ne $p -and $p.status -eq 'LOCAL_GEOMETRY_REPAIR_ONLY_NOT_FULL_ROOM'){PushBlock $block 'LOCAL_REPAIR_NOT_COMPLETE_ROOM'}
  if($null -ne $p -and $p.status -eq 'RECONSTRUCTED_BLENDER_INTERIOR'){PushBlock $block 'RECONSTRUCTED_BLENDER_NOT_NATIVE_SHADER_OR_GAMEPLAY_VERIFIED'}
  if($null -eq $entry.indoor){PushBlock $block 'INDOOR_FLAG_UNKNOWN'}
  if($null -ne $roofData -and $roofData.status -eq 'REVIEW_REQUIRED'){PushBlock $block 'ROOF_GEOMETRY_REVIEW_REQUIRED_NOT_APPROVED'}
  if($null -ne $roofData -and $roofData.status -eq 'SCANNED_NO_SAFE_RIM'){PushBlock $block 'NO_VERIFIED_SAFE_SOURCE_CEILING_RIM'}
  if($null -ne $roofData -and $roofData.status -eq 'SKIPPED_INDOOR_UNCONFIRMED'){PushBlock $block 'ROOF_SKIPPED_INDOOR_UNCONFIRMED'}
  $pre=$preflightByScene[$scene]
  if($null -ne $pre -and $pre.floor_opacity_unverified -gt 0){PushBlock $block 'ORIGINAL_FLOOR_NATIVE_OPACITY_UNVERIFIED'}
  $mencPath=$null
  if($null -ne $pre){$mencPath=Join-Path $rebuild ('enclosures/generated_v3/'+$model+'_'+$xnbHash.Substring(0,12)+'_shell.bin')}
  $menc=if($null -ne $mencPath){CheckMenc $mencPath $xnbHash ('Content/Levels/'+$folder+'/'+$model+'.xnb')}else{[ordered]@{present=$false;header_verified=$false;triangles=0;groups=0;sha256=$null;why='NO_PREFLIGHT_NOT_EXPECTED'}}
  if($null -ne $pre){
    if(-not $menc.header_verified){PushBlock $fails ('PREFLIGHT_MENC_HEADER_INVALID_'+$menc.why)}
    if(-not (SameSha $pre.original_xnb_sha256 $xnbHash)){PushBlock $fails 'PREFLIGHT_ORIGINAL_XNB_SHA_MISMATCH'}
    if(-not (SameSha $pre.original_r16_menc_sha256 $menc.sha256)){PushBlock $fails 'PREFLIGHT_MENC_BINARY_SHA_MISMATCH'}
    if($menc.header_verified -and $pre.r16_triangles -ne $menc.triangles){PushBlock $fails 'PREFLIGHT_MENC_TRIANGLE_COUNT_MISMATCH'}
    PushBlock $block 'MENC_RENDER_DEPTH_OPACITY_AND_COLLISION_UNVERIFIED'
  }
  PushBlock $block 'NATIVE_LEVEL_COLLISION_NOT_INDEPENDENTLY_VALIDATED'
  PushBlock $block 'NATIVE_SHADER_DEPTH_GBUFFER_NOT_VERIFIED'
  PushBlock $block 'NO_GAMEPLAY_QA_BY_DESIGN'
  if($model -eq 'hl_s2'){PushBlock $block 'HL_S2_ANIMATED_SOURCE_T0_ONLY_NOT_RUNTIME_ANIMATION'}
  $xmlTypeOk=if($null -eq $xmlIndoor){$null -eq $entry.indoor}else{ ($xmlIndoor -eq 'true' -and $entry.indoor -eq $true) -or ($xmlIndoor -eq 'false' -and $entry.indoor -eq $false) }
  if(-not $xmlTypeOk){PushBlock $fails 'XML_VS_MANIFEST_INDOOR_MISMATCH'}
  if($null -ne $p -and $p.indoor -cne $entry.indoor){PushBlock $fails 'PROGRESS_VS_MANIFEST_INDOOR_MISMATCH'}
  if($null -ne $o -and $o.model -cne $model){PushBlock $fails 'OVERVIEW_VS_MANIFEST_MODEL_MISMATCH'}
  $rows.Add([ordered]@{
    scene_index=$index;scene_xml=$scene;scene_xml_sha256=$xmlHash;source_model=$model;source_model_xnb=Rel $xnbPath;source_model_xnb_sha256=$xnbHash
    indoor=$entry.indoor;source_xml_indoor_raw=$xmlIndoor;source_xml_model=$xmlDeclaredModel;source_xml_collision_elements=$xmlCollisionTags
    source_status=$entry.status;source_original_obj=Rel $obj;source_original_obj_sha256=$objHash;source_export_metadata=Rel $export;source_export_metadata_sha256=$exportHash
    native_root_count=$rootCount;native_visible_root_count=$visibleRoots;native_hidden_root_count=$hiddenRoots;native_additive_root_count=$additiveRoots;native_shadow_casting_root_count=$shadowRoots;native_static_triangles=$nativeTris;native_animated_t0_meshes=$animatedMeshes;native_animated_t0_triangles=$animatedTris;native_texture_role_references=$sourceTextureRoles;native_collision_status=$sourceCollisionSerializedProof
    source_blender=Rel $baseBlend;source_blender_sha256=$baseBlendHash;source_blender_faces=if($null -ne $qa){$qa.imported_scene.mesh_faces}else{$null};source_blender_meshes=if($null -ne $qa){$qa.imported_scene.mesh_object_count}else{$null};source_blender_report_sha256=$baseReportHash;source_blender_degenerate_faces=if($null -ne $qa){$qa.imported_scene.degenerate_face_count}else{$null};source_blender_nonmanifold_edges=if($null -ne $qa){$qa.imported_scene.mesh_nonmanifold_edges_per_object_total}else{$null}
    textured_blender=Rel $texBlend;textured_blender_sha256=$texBlendHash;textured_report_sha256=$materialReportHash;textured_diffuse0_linked=$materialLinked;textured_diffuse0_unlinked=$materialMissing;textured_material_no_diffuse0=$materialNoDiffuse;textured_broken_source_assets=$materialInvalid;conservative_textures_other_roles_not_native_material=$true
    source_overlay_blender=if($overlayExisting){Rel $expectedOverlay}else{$null};source_overlay_sha256=$overlaySha
    existing_reconstruction_status=if($null -ne $p){$p.status}else{$null};reconstructed_blender=if($reconPresent){Rel $reconPath}else{$null};reconstructed_blender_sha256=$reconSha;reconstruction_engine_installed=if($null -ne $p){$p.engine_installed}else{$null};reconstruction_gameplay_qa_passed=if($null -ne $p){$p.fps_gameplay_qa_passed}else{$null}
    roof_review_status=if($null -ne $roofData){$roofData.status}else{$null};roof_safe_candidate_count=if($null -ne $roofData){@($roofData.candidates).Count}else{0};roof_rim_cycles=if($null -ne $roofData -and $roofData.PSObject.Properties.Name -contains 'geometry_diagnostics'){$roofData.geometry_diagnostics.closed_rim_cycles}else{$null}
    r16_menc=if($menc.present){Rel $mencPath}else{$null};r16_menc_sha256=$menc.sha256;r16_menc_header_verified=$menc.header_verified;r16_menc_groups=$menc.groups;r16_menc_triangles=$menc.triangles;r16_menc_exclusion_reason=$menc.why
    native_affine_marker_count=if($null -ne $pre){$pre.source_locators}else{$null};native_floor_opacity_unverified_eyes=if($null -ne $pre){$pre.floor_opacity_unverified}else{$null};native_shader_pass_binding_proven=$false;native_collision_proven=$false;new_roof_installed=$false;source_file_integrity_pass=($fails.Count -eq 0)
    audit_failures=@($fails.ToArray());release_blockers=@($block.ToArray())
  })|Out-Null
  if(($index%20) -eq 0){Write-Output ('BUILD_COVERAGE '+$index+'/142')}
}
if($rows.Count -ne 142){throw 'FAIL_CLOSED incomplete scene set'}
$unique=@($rows|ForEach-Object {$_.source_model_xnb}|Sort-Object -Unique)
if($unique.Count -ne 131){throw ('FAIL_CLOSED expected 131 distinct XNB, got '+$unique.Count)}
$output=[ordered]@{
 schema='magicka.r7_all_locations_blender.coverage.v1';source_manifest_sha256=FileHash $manifestPath;scene_progress_sha256=FileHash $progressPath;source_overview_sha256=FileHash $overviewPath;roof_manifest_sha256=FileHash $roofPath;preflight_sha256=FileHash $preflightPath;native_opacity_validation_sha256=FileHash $nativeOpacityPath
 source_game_exe_sha256=FileHash (Join-Path $game 'Magicka.exe');source_polygonhead_dll_sha256=FileHash (Join-Path $game 'PolygonHead.dll')
 game_not_launched=$true;native_collision_not_proven_for_any_scene=$true;native_shader_pass_not_proven_for_any_generated_MENC=$true;blender_projects_originals_unmodified=$true;stage_untouched=$true
 summaries=[ordered]@{
   scenes=$rows.Count;unique_source_xnb_models=$unique.Count;native_indoor_true=@($rows|Where-Object {$_.indoor -eq $true}).Count;native_indoor_false=@($rows|Where-Object {$_.indoor -eq $false -and $null -ne $_.indoor}).Count;native_indoor_unknown=@($rows|Where-Object {$null -eq $_.indoor}).Count
   source_file_integrity_pass=@($rows|Where-Object {$_.source_file_integrity_pass}).Count;source_file_integrity_fail=@($rows|Where-Object {-not $_.source_file_integrity_pass}).Count
   original_blend_present=@($rows|Where-Object {$null -ne $_.source_blender_sha256}).Count;textured_blend_present=@($rows|Where-Object {$null -ne $_.textured_blender_sha256}).Count;reconstructed_blend_present=@($rows|Where-Object {$null -ne $_.reconstructed_blender_sha256}).Count
   status_counts=@($rows|ForEach-Object {[pscustomobject]$_}|Group-Object existing_reconstruction_status|ForEach-Object {[ordered]@{status=$_.Name;count=$_.Count}})
   r16_enclosures_headers_source_pinned=@($rows|Where-Object {$_.r16_menc_header_verified}).Count;roof_review_only=@($rows|Where-Object {$_.roof_review_status -eq 'REVIEW_REQUIRED'}).Count
   fps_shader_depth_proven=0;fps_collision_proven=0;fps_gameplay_qa_passed=0
 }
 scenes=$rows.ToArray()
}
$outJson=Join-Path $here 'coverage_142.json'
$outCsv=Join-Path $here 'coverage_142.csv'
[IO.File]::WriteAllText($outJson,($output|ConvertTo-Json -Depth 20),$utf8)
$rows|ForEach-Object {
  [pscustomobject]@{scene=$_.scene_xml;model=$_.source_model;xnb_sha256=$_.source_model_xnb_sha256;xml_sha256=$_.scene_xml_sha256;indoor=$_.indoor;static_roots=$_.native_root_count;visible_roots=$_.native_visible_root_count;hidden_roots=$_.native_hidden_root_count;native_static_tris=$_.native_static_triangles;source_blender_sha256=$_.source_blender_sha256;textured_blender_sha256=$_.textured_blender_sha256;textured_blender_faces=$_.source_blender_faces;diffuse0_linked=$_.textured_diffuse0_linked;diffuse0_unlinked=$_.textured_diffuse0_unlinked;geometry_status=$_.existing_reconstruction_status;reconstructed_blender_sha256=$_.reconstructed_blender_sha256;roof_status=$_.roof_review_status;roof_candidates=$_.roof_safe_candidate_count;source_affine_markers=$_.native_affine_marker_count;floor_opacity_unverified=$_.native_floor_opacity_unverified_eyes;menc_sha256=$_.r16_menc_sha256;menc_source_header_pass=$_.r16_menc_header_verified;collision_proven=$_.native_collision_proven;shader_depth_proven=$_.native_shader_pass_binding_proven;gameplay_verified=$_.reconstruction_gameplay_qa_passed;source_integrity_pass=$_.source_file_integrity_pass;failures=($_.audit_failures -join '|');blockers=($_.release_blockers -join '|')}
}|Export-Csv -LiteralPath $outCsv -NoTypeInformation -Encoding UTF8
Write-Output ('COVERAGE_BUILT scenes='+$rows.Count+' xnb='+$unique.Count+' source_integrity_pass='+$output.summaries.source_file_integrity_pass+' fail='+$output.summaries.source_file_integrity_fail+' reconstructed='+$output.summaries.reconstructed_blend_present)
