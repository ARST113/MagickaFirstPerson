<#
Prepare/execute a sequential Blender 4.5 materialization from independently
verified 142 scenes. Default: DRY RUN. The full batch requires explicit
-Execute -MaxScenes 142 -ApproveFullBatch. Never starts parallel Blender.
#>
[CmdletBinding()]
param(
    [switch]$Execute,
    [ValidateRange(1,142)][int]$MaxScenes=142,
    [switch]$ApproveFullBatch,
    [string]$VerificationJson=''
)
$ErrorActionPreference='Stop'
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$root=[IO.Path]::GetFullPath((Join-Path $here '..'))
$game=[IO.Path]::GetFullPath((Join-Path $root '..\..'))
$blender='F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
$script=Join-Path $here 'materialize_blend.py'
$outputScenes=Join-Path $here 'scenes'
$outputReports=Join-Path $here 'reports'
$runLogs=Join-Path $here 'batch_logs'
$verificationFolder=Join-Path $root 'verification\results'
if(-not (Test-Path -LiteralPath $blender -PathType Leaf) -or -not (Test-Path -LiteralPath $script -PathType Leaf)){
    throw 'Blender 4.5 materializer prerequisites missing'
}
if($Execute -and $MaxScenes -eq 142 -and -not $ApproveFullBatch){
    throw 'Full 142-scene batch requires separate prime approval via -ApproveFullBatch'
}
if([string]::IsNullOrWhiteSpace($VerificationJson)){
    $latest=Get-ChildItem -LiteralPath $verificationFolder -Filter 'verify_all_scenes_*.json' -File | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    if($null -eq $latest){throw 'Independent 142-scene verification JSON missing'}
    $VerificationJson=$latest.FullName
}
$VerificationJson=[IO.Path]::GetFullPath($VerificationJson)
if(-not (Test-Path -LiteralPath $VerificationJson -PathType Leaf)){throw 'Verification JSON missing'}
$audit=Get-Content -LiteralPath $VerificationJson -Raw -Encoding UTF8 | ConvertFrom-Json
if([int]$audit.summary.observed_scene_rows -ne 142 -or @($audit.scenes).Count -ne 142 -or [int]$audit.summary.verified_scene_rows -ne 142 -or [int]$audit.summary.failed_closed_scene_rows -ne 0){
    throw 'Full batch requires all 142 source scenes independently SHA verified'
}
$inputs=@($audit.scenes | Where-Object {$_.status -eq 'verified'} | Sort-Object scene)
if($inputs.Count -ne 142){throw 'Inconsistent 142 scene scope'}
function Inside([string]$path,[string]$folder){
    $p=[IO.Path]::GetFullPath($path)
    $rootPath=[IO.Path]::GetFullPath($folder).TrimEnd('\','/')+'\'
    return $p.StartsWith($rootPath,[StringComparison]::OrdinalIgnoreCase)
}
$selected=@($inputs | Select-Object -First $MaxScenes)
$newCount=0
$existingCount=0
$events=New-Object 'System.Collections.Generic.List[object]'
$runId=(Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssfffZ')
$runFolder=Join-Path $runLogs ('run_'+$runId)
$statusLog=Join-Path $runFolder 'status.jsonl'
if($Execute) {
    New-Item -ItemType Directory -Force -Path $runFolder | Out-Null
}
function Write-Status([object]$event) {
    $line=$event | ConvertTo-Json -Depth 8 -Compress
    [IO.File]::AppendAllText($statusLog,$line+[Environment]::NewLine,(New-Object Text.UTF8Encoding($false)))
}
foreach($entry in $selected){
    $scene=[string]$entry.scene
    $relative=[IO.Path]::ChangeExtension($scene,'.blend')
    $destBlend=Join-Path $outputScenes $relative
    $destReport=Join-Path $outputReports ([IO.Path]::ChangeExtension($scene,'.materials.json'))
    $srcBlend=[string]$entry.artifacts.blend.path
    $srcXnb=[string]$entry.artifacts.xnb.path
    $srcExport=[string]$entry.artifacts.export_json.path
    $srcReport=[string]$entry.artifacts.blender_report.path
    if(-not (Inside $srcBlend (Join-Path $root 'output\blender_scenes')) -or
       -not (Inside $srcXnb (Join-Path $game 'Content\Levels')) -or
       (-not (Inside $srcExport (Join-Path $root 'output\geometry_obj')) -and -not (Inside $srcExport (Join-Path $root 'exports'))) -or
       -not (Inside $srcReport (Join-Path $root 'output\blender_reports')) -or
       -not (Inside $destBlend $here) -or -not (Inside $destReport $here)){
        throw ('Out-of-scope artifact path for '+$scene)
    }
    $isExisting=(Test-Path -LiteralPath $destBlend) -or (Test-Path -LiteralPath $destReport)
    if($isExisting){
        if(-not (Test-Path -LiteralPath $destBlend -PathType Leaf) -or -not (Test-Path -LiteralPath $destReport -PathType Leaf)){
            throw ('Partial output must be inspected manually: '+$scene)
        }
        $prior=Get-Content -LiteralPath $destReport -Raw -Encoding UTF8 | ConvertFrom-Json
        $actual=(Get-FileHash -LiteralPath $destBlend -Algorithm SHA256).Hash
        if($prior.status -ne 'ok' -or $prior.schema -ne 'magicka-materialized-diffuse0-v1' -or [string]$prior.output_blend.sha256 -ine $actual){
            throw ('Existing output lacks exact SHA proof: '+$scene)
        }
        $existingCount++
        if($Execute){
            Write-Status ([PSCustomObject]@{scene=$scene;status='EXISTING_VERIFIED';utc=(Get-Date).ToUniversalTime().ToString('o');sha256=$actual})
            Write-Output ('MATERIALIZE_EXISTING_VERIFIED '+$scene)
        }
        else{Write-Output ('MATERIALIZE_DRYRUN EXISTING_VERIFIED '+$scene)}
        continue
    }
    if(-not $Execute){
        Write-Output ('MATERIALIZE_DRYRUN PENDING '+$scene)
        continue
    }
    $other=@(Get-CimInstance Win32_Process -Filter "Name='blender.exe'" -ErrorAction SilentlyContinue)
    if($other.Count -gt 0){throw 'Parallel Blender process detected; refusing overlapping work'}
    $volume=[IO.Path]::GetPathRoot([IO.Path]::GetFullPath($destBlend))
    $drive=Get-PSDrive -Name ($volume.Substring(0,1))
    if($drive.Free -lt 10GB){
        Write-Status ([PSCustomObject]@{scene=$scene;status='BLOCKED_LOW_DISK';free_bytes=$drive.Free})
        throw ('Disk guard: less than 10 GiB available: '+$scene)
    }
    $shaBefore=(Get-FileHash -LiteralPath $srcBlend -Algorithm SHA256).Hash
    if($shaBefore -ine [string]$entry.artifacts.blend.sha256){throw ('Original .blend changed: '+$scene)}
    if((Get-FileHash -LiteralPath $srcXnb -Algorithm SHA256).Hash -ine [string]$entry.artifacts.xnb.sha256){
        throw ('Source XNB hash changed: '+$scene)
    }
    foreach($folder in @((Split-Path -Parent $destBlend),(Split-Path -Parent $destReport),$runLogs)){
        if(-not (Test-Path -LiteralPath $folder)){New-Item -ItemType Directory -Force -Path $folder | Out-Null}
    }
    $log=Join-Path $runFolder (('{0:D3}_{1}.log' -f ($newCount+1),([IO.Path]::GetFileNameWithoutExtension($scene))))
    Write-Status ([PSCustomObject]@{scene=$scene;status='STARTED';utc=(Get-Date).ToUniversalTime().ToString('o');source_sha256=$shaBefore})
    Write-Output ('MATERIALIZE_START '+$scene)
    & $blender -b -t 1 --factory-startup --python $script -- $srcBlend $srcReport $srcExport $srcXnb $destBlend $destReport 2>&1 | Tee-Object -FilePath $log
    $code=$LASTEXITCODE
    if($code -ne 0){
        Write-Status ([PSCustomObject]@{scene=$scene;status='FAILED';exit_code=$code;log=$log})
        throw ('Blender failed on '+$scene+' exit '+$code+' (fail-fast)')
    }
    $report=Get-Content -LiteralPath $destReport -Raw -Encoding UTF8|ConvertFrom-Json
    $after=(Get-FileHash -LiteralPath $srcBlend -Algorithm SHA256).Hash
    $newHash=(Get-FileHash -LiteralPath $destBlend -Algorithm SHA256).Hash
    if($after -ine $shaBefore -or $report.status -ne 'ok' -or $report.output_blend.sha256 -ine $newHash -or
      -not $report.readback_saved_blend_passed -or -not $report.all_linked_images_exist_and_uv_verified){
        Write-Status ([PSCustomObject]@{scene=$scene;status='FAILED_POST_VALIDATION';log=$log})
        throw ('Post-save SHA/UV verification failed on '+$scene)
    }
    $newCount++
    $events.Add([PSCustomObject]@{scene=$scene;status='OK';sha256=$newHash;linked=$report.materialized_diffuse0_count;log=$log})|Out-Null
    Write-Status ([PSCustomObject]@{scene=$scene;status='OK';sha256=$newHash;linked=$report.materialized_diffuse0_count;log=$log;utc=(Get-Date).ToUniversalTime().ToString('o')})
    Write-Output ('MATERIALIZE_OK '+$scene+' linked='+$report.materialized_diffuse0_count)
}
if(-not $Execute){
    Write-Output ('MATERIALIZE_DRYRUN_DONE selected='+$selected.Count+' existing_verified='+$existingCount+' possible_new='+($selected.Count-$existingCount))
    exit 0
}
$summaryPath=Join-Path $runFolder 'summary.json'
if(Test-Path -LiteralPath $summaryPath){throw 'Run summary already exists'}
$summary=[PSCustomObject]@{schema='materialized-batch-v1';verification_json=$VerificationJson;selected=$selected.Count;newly_materialized=$newCount;verified_existing=$existingCount;events=@($events.ToArray())}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $summaryPath -Encoding UTF8
Write-Output ('MATERIALIZE_BATCH_SUMMARY '+$summaryPath)
exit 0
