<#
Source-pinned complete role audit: 21,847 original native shader material roles
in 142 scene source reports, with 653 original XNB (651 PNG and 2 TextureCube),
12 cube faces. Does NOT claim original native G-buffer, normal/specular/reflection
techniques are functionally reproduced in Blender. No original edits.
#>
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$side=Join-Path $mod 'rebuild_all/textures/material_sidecars'
$native=Join-Path $side 'FINAL_unique_assets_sha256.csv'
$rolesPath=Join-Path $side 'FINAL_material_roles.csv'
$scenesPath=Join-Path $side 'FINAL_scene_sources.csv'
$final=Join-Path $side 'FINAL_AUDIT.json'
$nativeAssets=@(Import-Csv -LiteralPath $native)
$roles=@(Import-Csv -LiteralPath $rolesPath)
$scenes=@(Import-Csv -LiteralPath $scenesPath)
$source=Get-Content -LiteralPath (Join-Path $here 'coverage_142.json') -Raw -Encoding UTF8 |ConvertFrom-Json
$originalSummary=Get-Content -LiteralPath $final -Raw -Encoding UTF8|ConvertFrom-Json
if($nativeAssets.Count -ne 653 -or $roles.Count -ne 21847 -or $scenes.Count -ne 142 -or @($source.scenes).Count -ne 142){throw 'FAIL_CLOSED incomplete original material role source inventory'}
$cache=@{};$assetByKey=@{};$roleCounts=@{};$sceneByStem=@{}
$failures=New-Object 'System.Collections.Generic.List[string]'
$staleMetadata=New-Object 'System.Collections.Generic.List[object]'
$summaryByScene=@{};$verifiedPng=0;$verifiedCubes=0;$verifiedFaces=0
function Hash([string]$path){
 if(-not (Test-Path -LiteralPath $path -PathType Leaf)){return $null}
 $f=[IO.Path]::GetFullPath($path)
 if(-not $cache.ContainsKey($f)){$cache[$f]=(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant()}
 return $cache[$f]
}
function RequireHash([string]$file,[string]$expected,[string]$why){
 $got=Hash $file
 if($null -eq $got -or -not $got.Equals($expected,[StringComparison]::OrdinalIgnoreCase)){
    throw ('FAIL_CLOSED '+$why+' expected='+$expected+' path='+$file)
 }
}
foreach($s in $source.scenes){$sceneByStem[$s.scene_xml.Substring(0,$s.scene_xml.Length-4)]=$s}
foreach($record in $scenes){
   $key=$record.scene
   if(-not $sceneByStem.ContainsKey($key)){$failures.Add($key+': unknown native scene reference')|Out-Null;continue}
   if(-not $record.xnb_sha256.Equals($sceneByStem[$key].source_model_xnb_sha256,[StringComparison]::OrdinalIgnoreCase)){$failures.Add($key+': native original model XNB SHA mismatch')|Out-Null}
}
foreach($a in $nativeAssets){
   $key=$a.root+'|'+$a.relative_xnb
   if($assetByKey.ContainsKey($key)){throw ('FAIL_CLOSED duplicated source texture '+$key)}
   $assetByKey[$key]=$a
   $roleCounts[$key]=0
   $original=Join-Path $game ($a.root+'/'+$a.relative_xnb)
   RequireHash $original $a.source_sha256 ('original native texture source '+$key)
   if([long](Get-Item $original).Length -ne [long]$a.source_bytes){throw ('FAIL_CLOSED native texture bytes '+$key)}
   if($a.status -eq 'PNG_VERIFIED'){
     $png=Join-Path $mod ('rebuild_all/textures/'+$a.png)
     RequireHash $png $a.png_sha256 ('source decoded PNG '+$key)
     if([long](Get-Item $png).Length -ne [long]$a.png_bytes){throw ('FAIL_CLOSED decoded PNG bytes '+$key)}
     $verifiedPng++
   }elseif($a.status -eq 'CUBE_SIX_FACES_VERIFIED_REQUIRES_ENV_MATERIAL'){
     $metaFile=Join-Path $mod ('rebuild_all/textures/'+$a.cube_metadata)
     if(-not (Test-Path -LiteralPath $metaFile -PathType Leaf)){throw ('FAIL_CLOSED missing cubemap source metadata '+$key)}
     $meta=Get-Content -LiteralPath $metaFile -Raw -Encoding UTF8|ConvertFrom-Json
     if($meta.schema -cne 'magicka-xna31-native-cubemap-faces-v1' -or -not $meta.source_sha256.Equals($a.source_sha256,[StringComparison]::OrdinalIgnoreCase) -or @($meta.faces).Count -ne 6){throw ('FAIL_CLOSED invalid native cube source '+$key)}
     $seenFace=New-Object 'System.Collections.Generic.HashSet[string]'
     foreach($face in $meta.faces){
        if(-not $seenFace.Add($face.face)){throw ('FAIL_CLOSED repeated cube face '+$key)}
        $png=Join-Path ([IO.Path]::GetDirectoryName($metaFile)) $face.png
        RequireHash $png $face.png_sha256 ('original cube direction '+$face.face+' '+$key)
        if([long](Get-Item $png).Length -ne [long]$face.png_bytes){throw ('FAIL_CLOSED cube PNG bytes '+$key)}
        $verifiedFaces++
     }
     $verifiedCubes++
   }else{throw ('FAIL_CLOSED unknown native texture asset status '+$key)}
}
$readyLevels=0;$readyModels=0;$cubeRoleRefs=0;$roleStaleReady=0
foreach($record in $roles){
  $key=$record.mapped_source_root+'|'+$record.mapped_source_relative
  if(-not $assetByKey.ContainsKey($key)){
     $failures.Add($record.scene+': original role missing mapped asset '+$key)|Out-Null
     continue
  }
  $asset=$assetByKey[$key]
  $roleCounts[$key]++
  if(-not $sceneByStem.ContainsKey($record.scene)){$failures.Add('Original role scene unmapped '+$record.scene)|Out-Null;continue}
  $s=$sceneByStem[$record.scene]
  if(-not $record.scene_xnb_sha256.Equals($s.source_model_xnb_sha256,[StringComparison]::OrdinalIgnoreCase)){$failures.Add($record.scene+': native role and XNB SHA disagree')|Out-Null}
  if(-not $summaryByScene.ContainsKey($record.scene)){$summaryByScene[$record.scene]=[ordered]@{scene=$record.scene;roles=0;level_png=0;model_png=0;cube_faces_raw_only=0;historical_status_lag=0}}
  $summaryByScene[$record.scene].roles++
  if($asset.status -eq 'CUBE_SIX_FACES_VERIFIED_REQUIRES_ENV_MATERIAL'){
    $cubeRoleRefs++;$summaryByScene[$record.scene].cube_faces_raw_only++
    if($record.scope_status -ne 'PENDING_OR_UNSUPPORTED'){$failures.Add('Cube material falsely reported as ready PNG '+$key)|Out-Null}
  }else{
    if($record.mapped_source_root -eq 'Content/Models'){$readyModels++;$summaryByScene[$record.scene].model_png++}
    else{$readyLevels++;$summaryByScene[$record.scene].level_png++}
    if($record.scope_status -eq 'PENDING_OR_UNSUPPORTED'){
      # 2 native XNB assets were successfully recovered after the old roles
      # table was generated. It is stale metadata, NOT a missing PNG asset.
      $roleStaleReady++;$summaryByScene[$record.scene].historical_status_lag++
      $staleMetadata.Add([ordered]@{scene=$record.scene;role=$record.role;native_xnb=$key;old_scope_status=$record.scope_status;new_verified_asset_status=$asset.status})|Out-Null
    }elseif($record.scope_status -notin @('READY_PNG','READY_MODEL_PNG')){$failures.Add('Unexpected original PNG source status '+$record.scene)|Out-Null}
  }
}
foreach($a in $nativeAssets){
  $key=$a.root+'|'+$a.relative_xnb
  if($roleCounts[$key] -ne [int]$a.role_references){$failures.Add('Original role count mismatch '+$key+' '+$roleCounts[$key]+' vs '+$a.role_references)|Out-Null}
}
if($verifiedPng -ne 651 -or $verifiedCubes -ne 2 -or $verifiedFaces -ne 12){throw 'FAIL_CLOSED native source texture audit missing assets'}
$out=[ordered]@{
  schema='magicka.r7_all_locations_blender.native_roles.v1'
  status=if($failures.Count -eq 0){'PASS_ALL_NATIVE_TEXTURE_ROLE_REFERENCES_AND_ASSETS_OFFLINE'}else{'FAIL_NATIVE_TEXTURE_ROLE_SOURCE'}
  original_final_unique_assets_sha256=Hash $native
  original_final_material_roles_sha256=Hash $rolesPath
  original_final_scene_sources_sha256=Hash $scenesPath
  original_final_summary_sha256=Hash $final
  source_coverage_sha256=Hash (Join-Path $here 'coverage_142.json')
  original_scene_count=142
  native_material_role_references=$roles.Count
  original_texture_XNB_sha256_verified=$nativeAssets.Count
  decoded_original_texture_PNG_sha256_verified=$verifiedPng
  source_cubemaps_sha256_verified=$verifiedCubes
  original_cube_face_PNG_sha256_verified=$verifiedFaces
  level_PNG_role_references=$readyLevels
  content_models_PNG_role_references=$readyModels
  cube_environment_shader_role_references=$cubeRoleRefs
  historical_role_catalog_status_lag_count=$roleStaleReady
  historical_status_lag_examples=@($staleMetadata.ToArray())
  native_game_shader_reproduction_proven=$false
  native_collision_or_gameplay_proven=$false
  failures=@($failures.ToArray())
  scenes=@($source.scenes|ForEach-Object { $k=$_.scene_xml.Substring(0,$_.scene_xml.Length-4);if($summaryByScene.ContainsKey($k)){$summaryByScene[$k]}else{[ordered]@{scene=$k;roles=0;level_png=0;model_png=0;cube_faces_raw_only=0;historical_status_lag=0}} })
}
[IO.File]::WriteAllText((Join-Path $here 'native_texture_roles_21847.json'),($out|ConvertTo-Json -Depth 16),(New-Object Text.UTF8Encoding($false)))
Write-Output ('NATIVE_MATERIAL_ROLES status='+$out.status+' 21847 roles, 653 source XNB, '+$verifiedPng+' PNG, '+$verifiedCubes+' cubes/'+$verifiedFaces+' faces, stale='+$roleStaleReady+' fail='+$failures.Count)
if($failures.Count -gt 0){exit 2}
