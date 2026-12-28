<#
Independent all-142 original XNB diffuse0 material XNB/PNG SHA audit.
Do not interpret a source diffuse0 PNG as a complete native material; higher
texture roles, Color0 and real RenderDeferredEffect passes remain unverified.
#>
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$catalog=Get-Content -LiteralPath (Join-Path $here 'coverage_142.json') -Raw -Encoding UTF8|ConvertFrom-Json
if(@($catalog.scenes).Count -ne 142){throw 'FAIL_CLOSED incomplete coverage catalog'}
$cache=@{};$sourceAssets=@{};$pngAssets=@{};$failures=New-Object 'System.Collections.Generic.List[string]'
$rows=New-Object 'System.Collections.Generic.List[object]'
$linkedTotal=0;$decodedTotal=0;$noDiffuse=0;$unlinkedTotal=0;$notDecoded=0
function Hash([string]$path){
 if(-not (Test-Path -LiteralPath $path -PathType Leaf)){return $null}
 $full=[IO.Path]::GetFullPath($path)
 if(-not $cache.ContainsKey($full)){$cache[$full]=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()}
 return $cache[$full]
}
function AssertSha([string]$path,[string]$sha,[string]$tag){
 $h=Hash $path
 if([string]::IsNullOrWhiteSpace($h) -or -not $h.Equals($sha,[StringComparison]::OrdinalIgnoreCase)){throw ('FAIL_CLOSED '+$tag+' '+$path)}
 return $h
}
foreach($scene in $catalog.scenes){
  $sceneKey=$scene.scene_xml
  $reportPath=[IO.Path]::GetFullPath((Join-Path $game ($scene.scene_xml.Replace('.xml','.materials.json').Replace('Content/Levels/',''))))
  # Resolve the archived original material sidecar from its exact catalog path.
  $stem=$scene.scene_xml.Substring(0,$scene.scene_xml.Length-4)
  $reportPath=Join-Path $mod ('rebuild_all/materialized/reports/'+$stem+'.materials.json')
  $reportHash=AssertSha $reportPath $scene.textured_report_sha256 'material-report'
  $r=Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8|ConvertFrom-Json
  if($r.status -cne 'ok'){$failures.Add($sceneKey+': MATERIAL_STATUS_NOT_OK')|Out-Null}
  $row=[ordered]@{scene=$sceneKey;source_original_xnb_sha256=$scene.source_model_xnb_sha256;sidecar_sha256=$reportHash;root_materials=0;original_native_xnb_png_sha_verified=0;linked_diffuse0=0;unlinked_diffuse0=0;no_diffuse0=0;source_diffuse0_asset_missing_or_mismatched=0;other_shader_roles_unverified=$true}
  foreach($mat in $r.materials){
    $row.root_materials++
    if($null -eq $mat.diffuse0){$row.no_diffuse0++;$noDiffuse++;continue}
    $d=$mat.diffuse0
    if($mat.linked){$row.linked_diffuse0++;$linkedTotal++}else{$row.unlinked_diffuse0++;$unlinkedTotal++}
    if($d.status -ceq 'PROVEN_EXACT_SOURCE_AND_PNG'){
      if($null -eq $d.source_xnb -or $null -eq $d.decoded_png -or [string]::IsNullOrWhiteSpace($d.source_sha256) -or [string]::IsNullOrWhiteSpace($d.png_sha256)){
        $row.source_diffuse0_asset_missing_or_mismatched++
        $failures.Add($sceneKey+': MISSING_ORIGINAL_XNB_PNG_SOURCE')|Out-Null
        continue
      }
      try{
        $sourceSha=AssertSha $d.source_xnb $d.source_sha256 'original-texture-XNB'
        $pngSha=AssertSha $d.decoded_png $d.png_sha256 'materialized-PNG'
        $sourceAssets[[IO.Path]::GetFullPath($d.source_xnb)]=$sourceSha
        $pngAssets[[IO.Path]::GetFullPath($d.decoded_png)]=$pngSha
        $row.original_native_xnb_png_sha_verified++
        $decodedTotal++
      }catch{
        $row.source_diffuse0_asset_missing_or_mismatched++
        $failures.Add($sceneKey+': '+$_.Exception.Message)|Out-Null
      }
    }else{$notDecoded++}
  }
  if($row.linked_diffuse0 -ne $scene.textured_diffuse0_linked -or $row.unlinked_diffuse0 -ne $scene.textured_diffuse0_unlinked){
    $failures.Add($sceneKey+': DIFFUSE0_MATERIAL_COUNTS_CHANGED')|Out-Null
  }
  $rows.Add([pscustomobject]$row)|Out-Null
}
$out=[ordered]@{
  schema='magicka.r7_all_locations_blender.material_assets.v1'
  source_catalog_sha256=(Get-FileHash -LiteralPath (Join-Path $here 'coverage_142.json') -Algorithm SHA256).Hash.ToLowerInvariant()
  status=if($failures.Count -eq 0){'PASS_ORIGINAL_DIFFUSE0_XNB_AND_PNG_SHA_FOR_ALL_SCENES'}else{'FAIL_ORIGINAL_ASSET_SOURCE'}
  scene_count=$rows.Count
  linked_diffuse0=$linkedTotal
  unlinked_diffuse0=$unlinkedTotal
  no_diffuse0_roots=$noDiffuse
  proven_xnb_png_references=$decodedTotal
  source_diffuse0_without_pinned_png=$notDecoded
  unique_source_texture_xnb=$sourceAssets.Count
  unique_decoded_png=$pngAssets.Count
  native_material_shader_roles_fully_reconstructed=$false
  native_pixel_depth_pass_verified=$false
  errors=@($failures.ToArray())
  scenes=@($rows.ToArray())
  asset_xnb=@($sourceAssets.Keys|Sort-Object|ForEach-Object {[ordered]@{path=$_.Replace($game.TrimEnd('\','/')+'\','').Replace('\','/');sha256=$sourceAssets[$_]}})
  asset_png=@($pngAssets.Keys|Sort-Object|ForEach-Object {[ordered]@{path=$_.Replace($game.TrimEnd('\','/')+'\','').Replace('\','/');sha256=$pngAssets[$_]}})
}
[IO.File]::WriteAllText((Join-Path $here 'material_assets_142.json'),($out|ConvertTo-Json -Depth 18),(New-Object Text.UTF8Encoding($false)))
$rows|Export-Csv -LiteralPath (Join-Path $here 'material_assets_142.csv') -NoTypeInformation -Encoding UTF8
Write-Output ('MATERIAL_ASSET_AUDIT status='+$out.status+' scenes='+$rows.Count+' linked='+$linkedTotal+' decoded='+$decodedTotal+' unique_XNB='+$sourceAssets.Count+' unique_PNG='+$pngAssets.Count+' fail='+$failures.Count)
if($failures.Count -gt 0){exit 2}
