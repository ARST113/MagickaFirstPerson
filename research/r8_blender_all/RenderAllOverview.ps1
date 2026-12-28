# Read-only source-texture overview gallery for Blender projects, native Y-up.
# Output is automated visual reference, not FPS/alpha/collision validation.
[CmdletBinding()]
param(
    [ValidateRange(1,142)][int]$LimitScenes=142,
    [ValidateRange(1,24)][int]$BatchSize=12,
    [string]$OutputDir='',
    [string]$BlenderExe='F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
)
$ErrorActionPreference='Stop'
$here=(Resolve-Path -LiteralPath $PSScriptRoot).Path
$root=Join-Path $here 'assembled_142'
$catalog=Get-Content -LiteralPath (Join-Path $root 'scene_catalog_142.json') -Raw | ConvertFrom-Json
if(!$OutputDir) {$OutputDir=Join-Path $root 'OverviewGallery'}
$OutputDir=[IO.Path]::GetFullPath($OutputDir)
if(Test-Path -LiteralPath $OutputDir) {throw "Output already exists: $OutputDir"}
if(!(Test-Path -LiteralPath $BlenderExe)) {throw 'Blender 4.5.14 executable unavailable'}
$sourceTasks=New-Object 'System.Collections.Generic.List[object]'
$used=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($row in @($catalog.scene_records | Select-Object -First $LimitScenes)) {
    $scene=([string]$row.scene).Replace('\','/')
    $name=($scene -replace '\.xml$','') -replace '[^a-zA-Z0-9_]+','__'
    if(!$used.Add($name)){throw "Image basename collision: $scene"}
    $sourceTasks.Add([pscustomobject]@{
        name=$name
        scene=$scene
        path=$row.catalog_blend
        sha256=$row.catalog_blend_sha256
    })
}
if($sourceTasks.Count -ne $LimitScenes) {throw 'Source task count mismatch'}
New-Item -ItemType Directory -Path $OutputDir | Out-Null
$all=New-Object 'System.Collections.Generic.List[object]'
$errors=New-Object 'System.Collections.Generic.List[string]'
$batchCount=[int][Math]::Ceiling($sourceTasks.Count / [double]$BatchSize)
for($b=0;$b -lt $batchCount;$b++) {
    $batchTasks=@($sourceTasks | Select-Object -Skip ($b*$BatchSize) -First $BatchSize)
    $id=('{0:D3}' -f ($b+1))
    $tasksFile=Join-Path $OutputDir ('batch_'+$id+'.tasks.json')
    $subdir=Join-Path $OutputDir ('batch_'+$id)
    $log=Join-Path $OutputDir ('batch_'+$id+'.blender.log')
    ConvertTo-Json -InputObject $batchTasks -Depth 5 | Set-Content -LiteralPath $tasksFile -Encoding UTF8
    & $BlenderExe -b -t 2 --factory-startup --disable-autoexec --python (Join-Path $here 'RenderSourceOverview.py') -- $tasksFile $subdir *>&1 |
        Out-File -LiteralPath $log -Encoding UTF8
    $code=$LASTEXITCODE
    $results=Join-Path $subdir 'results.jsonl'
    if(!(Test-Path -LiteralPath $results -PathType Leaf)){
        $errors.Add(('batch_{0}_missing_results_exit_{1}' -f $id,$code))|Out-Null
        continue
    }
    $rows=@(Get-Content -LiteralPath $results -Encoding UTF8 | ForEach-Object {$_|ConvertFrom-Json})
    foreach($row in $rows) {$all.Add($row)}
    if($code -ne 0 -or $rows.Count -ne $batchTasks.Count){
        $errors.Add(('batch_{0}_exit_{1}_rows_{2}' -f $id,$code,$rows.Count))|Out-Null
    }
    Write-Output "OVERVIEW_GALLERY_BATCH $($b+1)/$batchCount images=$($all.Count)/$LimitScenes failures=$(@($all|Where-Object status -ne 'rendered_needs_human_visual_review').Count)"
}
$items=$all.ToArray()
$failed=@($items | Where-Object {$_.status -ne 'rendered_needs_human_visual_review'})
$summary=[ordered]@{
    created_at_utc=[DateTime]::UtcNow.ToString('o')
    source_blend_count=$LimitScenes
    rendered=$items.Count
    geometry_overview_previews=@($items|Where-Object status -eq 'rendered_needs_human_visual_review').Count
    failed=$failed.Count
    failures=$failed
    batch_issues=$errors.ToArray()
    rendering_policy='Cycles CPU 1 sample source diffuse0 emission, black void; native XNA shader/alpha/depth and gameplay not reproduced'
    camera_policy='automatic bounding box Y-up orthographic from oblique overhead view, not FPS eye'
    game_launched=$false
    no_original_blends_saved=$true
}
$items|Select-Object scene,name,status,preview_path,faces,mesh_objects,material_images,
    preview_sha256,seconds,error |
    Export-Csv -LiteralPath (Join-Path $OutputDir 'scene_overview_142.csv') -NoTypeInformation -Encoding UTF8
$summary|ConvertTo-Json -Depth 5 |Set-Content -LiteralPath (Join-Path $OutputDir 'summary.json') -Encoding UTF8
Write-Output "GALLERY_SUMMARY rendered=$($summary.rendered)/$LimitScenes failed=$($summary.failed) batches_failed=$($errors.Count)"
if($failed.Count -or $errors.Count -or $items.Count -ne $LimitScenes){exit 2}
