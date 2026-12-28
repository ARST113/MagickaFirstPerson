<# Independent Blender 4.5 reopening of ALL 142 packaged editable projects
and six separate experimental interior projects. Does not save .blend files. #>
[CmdletBinding()]
param(
    [string]$CatalogRoot='',
    [ValidateRange(1,24)][int]$BatchSize=16,
    [string]$BlenderExe='F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
)
$ErrorActionPreference='Stop'
$here=(Resolve-Path $PSScriptRoot).Path
if (!$CatalogRoot) {$CatalogRoot=Join-Path $here 'assembled_142'}
$CatalogRoot=(Resolve-Path -LiteralPath $CatalogRoot).Path
$manifest=Get-Content -LiteralPath (Join-Path $CatalogRoot 'scene_catalog_142.json') -Raw | ConvertFrom-Json
$base=(Resolve-Path (Join-Path $here '..\..')).Path
$rebuild=Join-Path $base 'rebuild_all'
$qa=Join-Path $CatalogRoot 'BlenderQA'
if (Test-Path -LiteralPath $qa) { throw 'BlenderQA already exists: refuse to replace prior measurements' }
if (!(Test-Path -LiteralPath $BlenderExe -PathType Leaf)) {throw 'Blender executable not found'}
New-Item -ItemType Directory -Path $qa | Out-Null
$tasks=New-Object 'System.Collections.Generic.List[object]'
foreach($r in $manifest.scene_records) {
    $rel=([string]$r.scene -replace '\.xml$','')
    $materialReport=Join-Path $rebuild ('materialized\reports\'+$rel+'.materials.json')
    $j=Get-Content -LiteralPath $materialReport -Raw | ConvertFrom-Json
    if($j.status -ne 'ok'){throw "Bad materials provenance for $rel"}
    $geometry=$j.source_geometry
    $expected=@{
        meshes=[int]$geometry.meshes
        faces=[int]$geometry.faces
        vertices=[int]$geometry.vertices
        loops=[int]$geometry.loops
        uv_layers=[int]$geometry.uv_layers
    }
    $tasks.Add([pscustomobject]@{
        scene=$r.scene
        kind='materialized'
        path=$r.catalog_blend
        expected=$expected
        expected_image_nodes_min=[int]$j.materialized_diffuse0_count
    })
    if($r.addon_r3_catalog_path){
        $tasks.Add([pscustomobject]@{
            scene=$r.scene
            kind='experimental'
            path=$r.addon_r3_catalog_path
            expected=@{}
            expected_image_nodes_min=0
        })
    }
}
if($tasks.Count -ne 148){throw "Expected 148 Blender paths: got $($tasks.Count)"}
$allResults=New-Object 'System.Collections.Generic.List[object]'
$batchCount=[int][Math]::Ceiling($tasks.Count/[double]$BatchSize)
$script=Join-Path $here 'AuditLoadedBlends.py'
$batchIssues=New-Object 'System.Collections.Generic.List[string]'
for($b=0;$b -lt $batchCount;$b++) {
    $entries=@($tasks|Select-Object -Skip ($b*$BatchSize) -First $BatchSize)
    $prefix=('{0:D3}' -f ($b+1))
    $input=Join-Path $qa ('batch_'+$prefix+'.tasks.json')
    $output=Join-Path $qa ('batch_'+$prefix+'.results.jsonl')
    $log=Join-Path $qa ('batch_'+$prefix+'.blender.log')
    ConvertTo-Json -InputObject $entries -Depth 7 | Set-Content -LiteralPath $input -Encoding UTF8
    & $BlenderExe -b -t 1 --factory-startup --disable-autoexec --python $script -- $input $output *>&1 |
        Out-File -LiteralPath $log -Encoding UTF8
    $exitCode=$LASTEXITCODE
    if (!(Test-Path -LiteralPath $output)) {
        $batchIssues.Add('no_results_batch_'+$prefix)|Out-Null
        continue
    }
    $batch=@(Get-Content -LiteralPath $output -Encoding UTF8 | ForEach-Object {$_|ConvertFrom-Json})
    foreach($row in $batch){$allResults.Add($row)}
    if($exitCode -ne 0 -or $batch.Count -ne $entries.Count) {
        $batchIssues.Add('batch_'+$prefix+'_exit_'+$exitCode+'_rows_'+$batch.Count)|Out-Null
    }
    Write-Output "CATALOG_BLENDER_OPEN $($b+1)/$batchCount checked=$($allResults.Count)/148"
}
$rows=$allResults.ToArray()
$failed=@($rows|Where-Object {$_.status -ne 'verified'})
$primary=@($rows|Where-Object kind -eq 'materialized')
$experimental=@($rows|Where-Object kind -eq 'experimental')
$missing=@($rows|Where-Object {$_.actual.missing_external_images -gt 0})
$allResults.ToArray()|ConvertTo-Json -Depth 7|Set-Content -LiteralPath (Join-Path $qa 'individual_results.json') -Encoding UTF8
$rows|Select-Object scene,kind,status,@{N='faces';E={$_.actual.faces}},
    @{N='image_nodes';E={$_.actual.image_nodes}},
    @{N='missing_external_images';E={$_.actual.missing_external_images}},
    @{N='errors';E={@($_.errors)-join '|'}}|
    Export-Csv -LiteralPath (Join-Path $qa 'all148.csv') -NoTypeInformation -Encoding UTF8
$summary=[ordered]@{
    schema='full-curated-blender-open-audit-v1'
    checked_at_utc=[DateTime]::UtcNow.ToString('o')
    original_blend_count=$primary.Count
    experimental_blend_count=$experimental.Count
    total=$rows.Count
    verified=@($rows|Where-Object status -eq 'verified').Count
    failed=$failed.Count
    missing_images=$missing.Count
    batch_errors=$batchIssues.ToArray()
    experimental_renders_approved=$false
    game_started=$false
}
$summary|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $qa 'summary.json') -Encoding UTF8
Write-Output "FULL_CATALOG_BLENDER_OPEN total=$($summary.total)/148 verified=$($summary.verified) failed=$($summary.failed) missing_images=$($summary.missing_images) batch_issues=$($batchIssues.Count)"
if($failed.Count -or $batchIssues.Count -or $rows.Count -ne 148 -or $primary.Count -ne 142 -or $experimental.Count -ne 6){exit 2}
