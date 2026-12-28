# Comparison renders with identical original/candidate orthographic camera.
[CmdletBinding()]
param([string]$BlenderExe='F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe',[switch]$FinalizeExisting)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
if(Get-Process -Name Magicka -ErrorAction SilentlyContinue){throw 'No offline render while game is running'}
$catalogRoot=Join-Path $PSScriptRoot 'assembled_142'
$gallery=Join-Path $catalogRoot 'OverviewGallery'
$experiment=Join-Path $catalogRoot 'ExperimentalOverview'
$out=Join-Path $catalogRoot 'ExperimentalMatched'
if($FinalizeExisting){
    if(!(Test-Path -LiteralPath (Join-Path $out 'results.jsonl'))){throw 'Cannot finalize: previously rendered results.jsonl absent'}
    if(Test-Path -LiteralPath (Join-Path $out 'summary.json')){throw 'Already finalized; refusing duplicate output'}
}elseif(Test-Path -LiteralPath $out){throw 'Existing matched preview cannot be overwritten; use -FinalizeExisting for unfinished previews'}
if(!(Test-Path -LiteralPath $BlenderExe)){throw 'Blender not found'}
$catalog=@(Import-Csv (Join-Path $catalogRoot 'scene_catalog_142.csv'))
$originals=@(Import-Csv (Join-Path $gallery 'scene_overview_142.csv'))
$a=@{}
foreach($r in $originals){$a[[string]$r.scene]=$r}
$full=@{}
foreach($batch in @(Get-ChildItem -LiteralPath $gallery -Directory -Filter 'batch_*')){
    foreach($raw in @(Get-Content -LiteralPath (Join-Path $batch.FullName 'results.jsonl') -Encoding UTF8)){
        $r=$raw|ConvertFrom-Json
        if($full.ContainsKey([string]$r.scene)){throw 'Duplicate original source overview'}
        $full[[string]$r.scene]=$r
    }
}
if($full.Count -ne 142 -or $originals.Count -ne 142){throw 'Expected 142 original source camera records'}
$tasks=New-Object 'System.Collections.Generic.List[object]'
foreach($row in $catalog){
    if([string]::IsNullOrEmpty([string]$row.addon_r3_catalog_path)){continue}
    $scene=[string]$row.scene
    if(!$a.ContainsKey($scene) -or !$full.ContainsKey($scene)){throw "Missing source preview for $scene"}
    $src=$full[$scene]
    if($src.status -ne 'rendered_needs_human_visual_review' -or $null -eq $src.bbox_min -or $null -eq $src.bbox_max){throw "Missing source camera for $scene"}
    $center=@(0..2|ForEach-Object {([double]$src.bbox_min[$_]+[double]$src.bbox_max[$_])/2.0})
    $tasks.Add([pscustomobject]@{
        scene=$scene
        name=(($scene -replace '\.xml$','') -replace '[^a-zA-Z0-9_]+','__')+'_matched'
        path=$row.addon_r3_catalog_path
        sha256=$row.addon_r3_sha256
        source_camera_center=$center
        source_camera_span=[double]$src.span
        source_image=$a[$scene].preview_path
        source_image_sha256=$a[$scene].preview_sha256
    })|Out-Null
}
if($tasks.Count -ne 6){throw "Expected 6 experiments, found $($tasks.Count)"}
$tasksFile=Join-Path $PSScriptRoot 'experimental_matched_tasks_6.json'
$tasks.ToArray()|ConvertTo-Json -Depth 7 |Set-Content -LiteralPath $tasksFile -Encoding UTF8
if(!$FinalizeExisting){
    $ErrorActionPreference='Continue' # PowerShell 5.1 treats native stderr as ErrorRecord under Stop.
    & $BlenderExe -b -t 2 --factory-startup --disable-autoexec --python-exit-code 2 --python (Join-Path $PSScriptRoot 'RenderExperimentalMatched.py') -- $tasksFile $out *>&1|
        Out-File -LiteralPath (Join-Path $PSScriptRoot 'experimental_matched.log') -Encoding UTF8
    $exit=$LASTEXITCODE
    $ErrorActionPreference='Stop'
}else{$exit=0}
if(!(Test-Path -LiteralPath (Join-Path $out 'results.jsonl'))){throw "Blender did not produce result records; exit=$exit; see experimental_matched.log"}
$results=@(Get-Content -LiteralPath (Join-Path $out 'results.jsonl') -Encoding UTF8 | ForEach-Object {$_|ConvertFrom-Json})
if($exit -ne 0 -or $results.Count -ne 6 -or @($results|Where-Object status -ne 'rendered_needs_human_visual_review').Count -gt 0){throw 'Matched render failed; see output/results.jsonl'}
$comparisonDir=Join-Path $out 'Comparisons'
if(!(Test-Path -LiteralPath $comparisonDir)){
    New-Item -ItemType Directory -Path $comparisonDir |Out-Null
}elseif(!$FinalizeExisting -or @((Get-ChildItem -LiteralPath $comparisonDir -File)).Count -gt 0){
    throw 'Existing nonempty comparison directory; refusing overwrite'
}
$font=New-Object Drawing.Font('Segoe UI',12)
$small=New-Object Drawing.Font('Segoe UI',10)
try {
    for($i=0;$i -lt $results.Count;$i++) {
        $r=$results[$i];$task=$tasks[$i]
        if($r.scene -ne $task.scene){throw 'Result order drift'}
        $imageSource=[IO.Path]::GetFullPath([string]$task.source_image)
        if((Get-FileHash -LiteralPath $imageSource -Algorithm SHA256).Hash -ne $task.source_image_sha256 -or
           (Get-FileHash -LiteralPath $r.preview_path -Algorithm SHA256).Hash -ne $r.preview_sha256){throw 'Comparison image SHA mismatch'}
        $canvas=New-Object Drawing.Bitmap 1280,404
        $gr=[Drawing.Graphics]::FromImage($canvas)
        $im1=$null;$im2=$null
        try {
            $gr.Clear([Drawing.Color]::FromArgb(17,20,24))
            $gr.DrawString(($task.scene+' : same source Y-up ortho camera'),$font,[Drawing.Brushes]::White,8,3)
            $gr.DrawString('ORIGINAL / diffuse0 emission, no native shader',$small,[Drawing.Brushes]::White,8,27)
            $gr.DrawString('EXPERIMENTAL / NOT APPROVED',$small,[Drawing.Brushes]::White,648,27)
            $im1=[Drawing.Image]::FromFile($imageSource)
            $im2=[Drawing.Image]::FromFile($r.preview_path)
            $gr.DrawImage($im1,0,44,640,360)
            $gr.DrawImage($im2,640,44,640,360)
            $outName=((($task.scene -replace '\.xml$','') -replace '[^a-zA-Z0-9_]+','__')+'.png')
            $outPath=Join-Path $comparisonDir $outName
            $canvas.Save($outPath,[Drawing.Imaging.ImageFormat]::Png)
        } finally {
            if($null -ne $im1){$im1.Dispose()}
            if($null -ne $im2){$im2.Dispose()}
            $gr.Dispose();$canvas.Dispose()
        }
    }
} finally {$font.Dispose();$small.Dispose()}
$result=[ordered]@{
    status='SIX_EXPERIMENTAL_SAME_SOURCE_CAMERA_COMPARISONS_OFFLINE_ONLY'
    scenes=6
    comparisons=6
    source_sha_verified=6
    candidate_sha_verified=6
    original_camera_matched=$true
    native_material_alpha_or_collision_approved=$false
    game_launched=$false
}
$result|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $out 'summary.json') -Encoding UTF8
Write-Output 'EXPERIMENTAL_MATCHED_PASS scenes=6 comparisons=6 source_camera=identical unapproved=true'
