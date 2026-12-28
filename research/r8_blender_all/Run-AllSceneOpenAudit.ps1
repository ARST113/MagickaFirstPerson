# Independently reopens existing Magicka Blender files in Blender 4.5 headless.
# Does not launch Magicka, import XNB again, rewrite existing .blend or game files.
[CmdletBinding()]
param(
    [ValidateRange(1,142)][int]$LimitScenes = 142,
    [ValidateRange(1,24)][int]$BatchSize = 12,
    [string]$BlenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe',
    [string]$ReportDir = ''
)
$ErrorActionPreference = 'Stop'
$here=(Resolve-Path -LiteralPath $PSScriptRoot).Path
$rebuild=(Resolve-Path -LiteralPath (Join-Path $here '..\..\rebuild_all')).Path
$sourceManifest=Join-Path $rebuild 'output\scene_manifest.json'
$script=Join-Path $here 'AuditLoadedBlends.py'
foreach($p in @($BlenderExe,$sourceManifest,$script)) {
    if(!(Test-Path -LiteralPath $p -PathType Leaf)) { throw "Missing required file: $p" }
}
if (!$ReportDir) { $ReportDir=Join-Path $here ('open_blend_audit_'+[DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')) }
if(Test-Path -LiteralPath $ReportDir) { throw 'Output directory already exists; use a new path' }
$ReportDir=[IO.Path]::GetFullPath($ReportDir)
New-Item -ItemType Directory -Path $ReportDir | Out-Null
$manifestAll=Get-Content -LiteralPath $sourceManifest -Raw -Encoding UTF8 | ConvertFrom-Json
$manifest=@($manifestAll | Select-Object -First $LimitScenes)
if($manifest.Count -ne $LimitScenes) { throw 'Unexpected source manifest count' }
$tasks=New-Object 'System.Collections.Generic.List[object]'
$sceneIds=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($item in $manifest) {
    $scene=[string]$item.scene
    if(!$sceneIds.Add($scene)){throw "Duplicate XML scene: $scene"}
    $rel=$scene -replace '\.xml$',''
    $report=Join-Path $rebuild ('output\blender_reports\'+$rel+'.json')
    $matReport=Join-Path $rebuild ('materialized\reports\'+$rel+'.materials.json')
    if(!(Test-Path -LiteralPath $report) -or !(Test-Path -LiteralPath $matReport)) {
        throw "Missing reports for $scene"
    }
    $src=Get-Content -LiteralPath $report -Raw -Encoding UTF8 | ConvertFrom-Json
    $mat=Get-Content -LiteralPath $matReport -Raw -Encoding UTF8 | ConvertFrom-Json
    if($src.status -ne 'ok' -or $mat.status -ne 'ok') {throw "Invalid report status $scene"}
    $e=$mat.source_geometry
    if([int]$e.faces -ne [int]$src.imported_scene.mesh_faces -or
       [int]$e.meshes -ne [int]$src.imported_scene.mesh_object_count) {
        throw "Inconsistent source/materialized geometry report: $scene"
    }
    $expected=@{meshes=[int]$e.meshes;faces=[int]$e.faces;vertices=[int]$e.vertices;
        loops=[int]$e.loops;uv_layers=[int]$e.uv_layers}
    foreach($kind in @('source','materialized')) {
        $path=if($kind -eq 'source') {
            Join-Path $rebuild ('output\blender_scenes\'+$rel+'.blend')
        }else{Join-Path $rebuild ('materialized\scenes\'+$rel+'.blend')}
        $tasks.Add([pscustomobject]@{
            scene=$scene; kind=$kind;path=$path;expected=$expected
            expected_image_nodes_min=if($kind -eq 'materialized'){[int]$mat.materialized_diffuse0_count}else{0}
        })
    }
}
$allResults=New-Object 'System.Collections.Generic.List[object]'
$errors=New-Object 'System.Collections.Generic.List[string]'
$batchCount=[int][Math]::Ceiling($tasks.Count / [double]$BatchSize)
for($batch=0;$batch -lt $batchCount;$batch++) {
    $part=@($tasks | Select-Object -Skip ($batch*$BatchSize) -First $BatchSize)
    $name=('{0:D3}' -f ($batch+1))
    $taskPath=Join-Path $ReportDir ('batch_'+$name+'.tasks.json')
    $resultPath=Join-Path $ReportDir ('batch_'+$name+'.results.jsonl')
    $logPath=Join-Path $ReportDir ('batch_'+$name+'.blender.log')
    ConvertTo-Json -InputObject $part -Depth 9 | Set-Content -LiteralPath $taskPath -Encoding UTF8
    # Blender writes a JSONL row after every file, even when reopening a scene fails.
    & $BlenderExe -b -t 1 --factory-startup --python $script -- $taskPath $resultPath *>&1 |
        Out-File -LiteralPath $logPath -Encoding UTF8
    $code=$LASTEXITCODE
    if(!(Test-Path -LiteralPath $resultPath -PathType Leaf)){
        $errors.Add("Blender batch $name exited=$code without result file") | Out-Null
        continue
    }
    $rows=@(Get-Content -LiteralPath $resultPath -Encoding UTF8 | ForEach-Object {$_|ConvertFrom-Json})
    foreach($row in $rows){$allResults.Add($row)}
    if($code -ne 0 -or $rows.Count -ne $part.Count){
        $errors.Add("Blender batch $name exited=$code rows=$($rows.Count)/$($part.Count)") | Out-Null
    }
    Write-Output "BLENDER_BATCH $($batch+1)/$batchCount completed=$($allResults.Count)/$($tasks.Count) failures=$(@($allResults|Where-Object status -ne 'verified').Count)"
}
$all=$allResults.ToArray()
$failed=@($all|Where-Object {$_.status -ne 'verified'})
if($all.Count -ne $tasks.Count){$errors.Add("Expected $($tasks.Count) rows, got $($all.Count)") | Out-Null}
$paired=New-Object 'System.Collections.Generic.List[object]'
foreach($scene in $manifest){
    $rows=@($all|Where-Object scene -eq $scene.scene)
    $source=@($rows|Where-Object kind -eq 'source')
    $textured=@($rows|Where-Object kind -eq 'materialized')
    $paired.Add([pscustomobject]@{
        scene=$scene.scene;source_status=if($source.Count -eq 1){$source[0].status}else{'missing'};
        materialized_status=if($textured.Count -eq 1){$textured[0].status}else{'missing'};
        faces=if($source.Count -eq 1){$source[0].actual.faces}else{$null};
        source_error=if($source.Count -eq 1){@($source[0].errors) -join '|'}else{'missing'};
        materialized_error=if($textured.Count -eq 1){@($textured[0].errors) -join '|'}else{'missing'};
        texture_nodes=if($textured.Count -eq 1){$textured[0].actual.image_nodes}else{$null};
        missing_texture_files=if($textured.Count -eq 1){$textured[0].actual.missing_external_images}else{$null}
    })
}
$paired|Export-Csv -LiteralPath (Join-Path $ReportDir 'all_scenes.csv') -NoTypeInformation -Encoding UTF8
$summary=[ordered]@{
    schema='magicka-blender-actual-open-audit-v1';
    source_manifest=$sourceManifest;
    blender_exe=$BlenderExe;
    blender_version_expected='4.5.14 LTS';
    checked_scenes=$manifest.Count;
    checked_blend_files=$all.Count;
    expected_blend_files=$tasks.Count;
    verified_blend_files=@($all|Where-Object status -eq 'verified').Count;
    failed_blend_files=$failed.Count;
    failures=@($failed|Select-Object scene,kind,errors);
    incomplete_batches=@($errors);
    source_blend_count=@($all|Where-Object kind -eq 'source').Count;
    textured_blend_count=@($all|Where-Object kind -eq 'materialized').Count;
    checked_at_utc=[DateTime]::UtcNow.ToString('o');
    game_launched=$false;
    source_files_modified=$false
}
$summary|ConvertTo-Json -Depth 7|Set-Content -LiteralPath (Join-Path $ReportDir 'summary.json') -Encoding UTF8
Write-Output "BLENDER_AUDIT_RESULT source=$($summary.source_blend_count) materialized=$($summary.textured_blend_count) verified=$($summary.verified_blend_files)/$($summary.expected_blend_files) failed=$($summary.failed_blend_files) batches_incomplete=$($errors.Count) path=$ReportDir"
if($failed.Count -or $errors.Count){exit 2}
