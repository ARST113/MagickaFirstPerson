# Deterministic read-only verification of all scene, XNB, OBJ and Blender evidence.
# Only creates verify_all_shore.json inside this research folder's results.
[CmdletBinding()]
param([string]$Results = '')
$ErrorActionPreference = 'Stop'
$own = [IO.Path]::GetFullPath($PSScriptRoot)
$project = [IO.Path]::GetFullPath((Join-Path $own '..\..'))
$game = [IO.Path]::GetFullPath((Join-Path $project '..'))
if([string]::IsNullOrWhiteSpace($Results)) { $Results = Join-Path $own 'results\all142_final_20261110' }
$Results = [IO.Path]::GetFullPath($Results)
if(-not $Results.StartsWith($own + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Refusing outputs beyond owned research/r7_all_shore_geometry/'
}
function Assert([bool]$condition,[string]$message) { if(-not $condition){throw "FAIL_CLOSED: $message"} }
function Sha([string]$path) { Assert (Test-Path -LiteralPath $path -PathType Leaf) "Missing $path"; return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToUpperInvariant() }
function Json([string]$path){ return Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json }
$csv=Join-Path $Results 'scene_shore_matrix.csv'
$waterCsv=Join-Path $Results 'water_mesh_scene_instances.csv'
$xmlCsv=Join-Path $Results 'all_game_xml_inventory.csv'
$summary=Json (Join-Path $Results 'summary.json')
$scenes=@(Import-Csv -LiteralPath $csv -Encoding UTF8)
$water=@(Import-Csv -LiteralPath $waterCsv -Encoding UTF8)
$xml=@(Import-Csv -LiteralPath $xmlCsv -Encoding UTF8)
$xnbRows=@(Import-Csv -LiteralPath (Join-Path $own '_bin\sources_all.tsv') -Delimiter "`t" -Encoding UTF8)
$meshRows=@(Import-Csv -LiteralPath (Join-Path $own '_bin\meshes_all.tsv') -Delimiter "`t" -Encoding UTF8)
Assert ($scenes.Count -eq 142) "Expected 142 scenes, got $($scenes.Count)"
Assert ($xml.Count -eq 165) "Expected 165 XML, got $($xml.Count)"
Assert ($xnbRows.Count -eq 131) "Expected 131 unique source XNB, got $($xnbRows.Count)"
Assert ($meshRows.Count -eq 90) "Expected 90 unique native water meshes, got $($meshRows.Count)"
Assert (@($meshRows|Where-Object collision_enabled -eq 'true').Count -eq 82) 'Expected 82 native water collision-flag meshes'
Assert ($scenes.Count -eq [int]$summary.playable_scene_xml) 'Summary scene count mismatch'
Assert ($xml.Count -eq [int]$summary.total_xml) 'Summary XML count mismatch'
Assert (@($water).Count -eq [int]$summary.native_water_render_mesh_instances_scene_rows) 'Scene-water instance count mismatch'
Assert (@($water|Where-Object collision_enabled -eq 'true').Count -eq [int]$summary.native_water_collision_mesh_instances_scene_rows) 'Scene-water collision count mismatch'
Assert (@($scenes|Where-Object scene_evidence_status -ne 'VERIFIED_STATIC_AND_NATIVE_WATER').Count -eq 0) 'One or more scenes fail source validation'
Assert ([int]$summary.verified_scene_rows -eq 142 -and [int]$summary.fail_closed_scene_rows -eq 0) 'Blender failed-closed scene count'
Assert ([int]$summary.source_xnb_exporter_sha_match_scene_rows -eq 142) 'One or more XNB SHA does not match exporter'
Assert ([int]$summary.obj_prior_blender_sha_match_scene_rows -eq 142) 'One or more OBJ SHA does not match independent Blender report'
Assert ([int]$summary.obj_prior_blender_counts_match_scene_rows -eq 142) 'Blender prior OBJ vertex/face count mismatch'
Assert ([int]$summary.obj_exporter_counts_match_scene_rows -eq 142) 'Exporter OBJ vertex/face/root count mismatch'
Assert ([bool]$summary.native_levelmodel_collision_mesh_instance_counts_proven -eq $false) 'Unproven physics must stay unverified'
Assert ((Sha (Join-Path $game 'Magicka.exe')) -eq 'D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3') 'Original Magicka.exe has changed'
Assert ((Sha (Join-Path $game 'PolygonHead.dll')) -eq 'AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8') 'Original PolygonHead.dll has changed'
$distinctScenes=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$distinctModels=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$distinctObjects=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$sourceMap=@{}
foreach($src in $xnbRows) {
    $key=[string]$src.xnb_path
    Assert (-not $sourceMap.ContainsKey($key)) "Duplicate original XNB $key"
    $sourceMap[$key]=$src
    Assert ((Sha $key) -eq $src.xnb_sha256.ToUpperInvariant()) "Original XNB changed: $key"
    Assert ($src.water_parse_status -in @('NO_NATIVE_WATER_READER_IN_LEVEL_XNB','STRICT_WATER_RENDER_AND_COLLISION_FLAG_DECODED')) "Failed closed native water decode: $key"
}
foreach($scene in $scenes) {
    Assert ($distinctScenes.Add($scene.scene)) "Duplicate scene row $($scene.scene)"
    Assert ($sourceMap.ContainsKey($scene.source_xnb_path)) "Unknown model source $($scene.scene)"
    Assert ($sourceMap[$scene.source_xnb_path].xnb_sha256 -ieq $scene.source_xnb_sha256) "Source sha mismatch $($scene.scene)"
    Assert ((Sha $scene.obj_path) -eq $scene.obj_sha256) "OBJ changed: $($scene.scene)"
    $null=$distinctModels.Add($scene.source_xnb_path)
    $null=$distinctObjects.Add($scene.obj_path)
    Assert ($scene.native_levelmodel_collision_per_scene_decoded -eq 'False') "Physics LevelModel slot falsely declared proven: $($scene.scene)"
}
Assert ($distinctModels.Count -eq 131) 'Referenced XNB coverage not 131'
Assert ($distinctObjects.Count -eq 142) "Expected 142 per-scene OBJ files, got $($distinctObjects.Count)"
Assert (@($xml|Where-Object kind -eq 'PLAYABLE_LEVEL_SCENE').Count -eq 142) 'XML playable classification mismatch'
Assert (@($xml|Where-Object kind -eq 'NON_LEVEL_DIALOG_OR_CUTSCENE_XML').Count -eq 23) 'XML non-level classification mismatch'
$waterCount=@($scenes|Where-Object {[int]$_.native_water_render_meshes -gt 0}).Count
Assert ($waterCount -eq [int]$summary.native_water_render_scene_rows) 'Scenes-with-water summary mismatch'
$result=[ordered]@{
    schema_version=1
    mode='independent_read_only_crosscheck_after_headless_blender'
    verified_utc=(Get-Date).ToUniversalTime().ToString('o')
    summary_sha256=Sha (Join-Path $Results 'summary.json')
    source_scanner_sha256=Sha (Join-Path $own 'NativeWaterProbe.cs')
    blender_script_sha256=Sha (Join-Path $own 'blender_all_shore_audit.py')
    source_xnb_verified=$distinctModels.Count
    static_obj_verified=$distinctObjects.Count
    playable_scenes_verified=$distinctScenes.Count
    xml_total=$xml.Count
    water_model_xnb_count=@($xnbRows|Where-Object water_parse_status -eq 'STRICT_WATER_RENDER_AND_COLLISION_FLAG_DECODED').Count
    water_native_meshes_unique=$meshRows.Count
    water_native_collision_flag_true_unique=@($meshRows|Where-Object collision_enabled -eq 'true').Count
    water_scene_instances=$water.Count
    water_scene_collision_instances=@($water|Where-Object collision_enabled -eq 'true').Count
    levelmodel_collision_state='UNVERIFIED_NO_PER_SCENE_GEOMETRY_MUTATION'
    completed_without_errors=$true
}
$outFile=Join-Path $Results 'verify_all_shore.json'
if(Test-Path -LiteralPath $outFile){throw 'Verification output already exists; refusing overwrite'}
$utf8=New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText($outFile,(ConvertTo-Json $result -Depth 6)+[Environment]::NewLine,$utf8)
Write-Host ('PASS all source XNB SHA '+$distinctModels.Count+'; static OBJ SHA '+$distinctObjects.Count)
Write-Host ('PASS scene source and native water flags '+$scenes.Count+'; XML '+$xml.Count)
Write-Host ('PASS native Water '+$meshRows.Count+' unique, collision '+@($meshRows|Where-Object collision_enabled -eq 'true').Count)
Write-Host ('PASS all scene OBJ exporter/prior-Blender provenance; no physics mutation')
Write-Host ('VERIFIED_REPORT '+$outFile)
