<#
Sequential offline upgrade of Blender 4.5 schema-1 diagnostics to schema 2.
Uses existing OBJ + existing .blend; blender_reaudit.py never saves the .blend.
Original JSON is backed up as <report>.json.schema1.bak by blender_reaudit.py.

Examples (from Magicka root):
  powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\ReauditAll.ps1 -DryRun
  powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\ReauditAll.ps1 -MaxItems 1
  powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\ReauditAll.ps1
#>
[CmdletBinding()]
param(
    [string]$Root = '',
    [string]$BlenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe',
    [switch]$DryRun,
    [ValidateRange(0, 2147483647)][int]$MaxItems = 0
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Root)) {
    $Root = Split-Path -Parent $MyInvocation.MyCommand.Path
}
$Root = [System.IO.Path]::GetFullPath($Root)
$importer = Join-Path $Root 'blender_reaudit.py'
$reportRoot = Join-Path $Root 'output\blender_reports'
$blendRoot = Join-Path $Root 'output\blender_scenes'
$exportRoot = Join-Path $Root 'exports'
$geometryRoot = Join-Path $Root 'output\geometry_obj'
$statusRoot = Join-Path $Root 'output\blender_reaudit'
foreach ($required in @($Root, $reportRoot, $blendRoot, $geometryRoot, $BlenderExe, $importer)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw ('Missing required input: ' + $required)
    }
}

$utf8 = New-Object System.Text.UTF8Encoding($false)
function SafeWithin([string]$path, [string]$parent) {
    $full = [System.IO.Path]::GetFullPath($path)
    $prefix = [System.IO.Path]::GetFullPath($parent).TrimEnd('\', '/') +
        [System.IO.Path]::DirectorySeparatorChar
    return $full.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)
}

$candidates = @()
$counts = @{
    total_reports = 0
    schema1_ok = 0
    schema2_ok = 0
    failed_reports = 0
    other_or_invalid = 0
}
$reports = @(Get-ChildItem -LiteralPath $reportRoot -Recurse -Filter '*.json' -File |
    Sort-Object FullName)
foreach ($file in $reports) {
    $counts.total_reports++
    try {
        $metadata = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
        if ($metadata.status -eq 'ok' -and $metadata.schema_version -eq 1) {
            $counts.schema1_ok++
            $candidates += [PSCustomObject]@{ File = $file.FullName; Metadata = $metadata }
        }
        elseif ($metadata.status -eq 'ok' -and $metadata.schema_version -eq 2) {
            $counts.schema2_ok++
        }
        elseif ($metadata.status -eq 'failed') {
            $counts.failed_reports++
        }
        else {
            $counts.other_or_invalid++
        }
    }
    catch {
        $counts.other_or_invalid++
        Write-Warning ('Skipped invalid report: ' + $file.FullName)
    }
}

Write-Output (
    'REAUDIT_SCAN total={0} schema1_ok={1} schema2_ok={2} failed={3} invalid={4}' -f
    $counts.total_reports, $counts.schema1_ok, $counts.schema2_ok,
    $counts.failed_reports, $counts.other_or_invalid
)
if ($DryRun) {
    foreach ($candidate in $candidates) {
        Write-Output ('REAUDIT_DRYRUN ' + $candidate.File)
    }
    Write-Output ('REAUDIT_DRYRUN_DONE eligible=' + $candidates.Count)
    return
}

New-Item -ItemType Directory -Force -Path $statusRoot | Out-Null
$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssfffZ')
$logPath = Join-Path $statusRoot ('run_' + $stamp + '.jsonl')
$summaryPath = Join-Path $statusRoot ('summary_' + $stamp + '.json')
$stdoutRoot = Join-Path $statusRoot ('stdout_' + $stamp)
New-Item -ItemType Directory -Force -Path $stdoutRoot | Out-Null

function Write-Status([object]$record) {
    $line = ConvertTo-Json -InputObject $record -Compress -Depth 8
    [System.IO.File]::AppendAllText($logPath, $line + [Environment]::NewLine, $utf8)
}

$attempted = 0
$succeeded = 0
$failed = 0
$failureReason = $null
foreach ($entry in $candidates) {
    if ($MaxItems -gt 0 -and $attempted -ge $MaxItems) { break }
    $attempted++
    $reportPath = $entry.File
    $metadata = $entry.Metadata
    $sourcePath = [string]$metadata.source_path
    $blendPath = [string]$metadata.blend_path
    $start = (Get-Date).ToUniversalTime().ToString('o')
    $relativeLabel = [System.IO.Path]::GetFileName(
        [System.IO.Path]::GetDirectoryName($reportPath)
    ) + '__' + [System.IO.Path]::GetFileNameWithoutExtension($reportPath)
    $stdoutPath = Join-Path $stdoutRoot ($relativeLabel + '.stdout.log')
    $blendHashBefore = $null

    try {
        if ([string]::IsNullOrWhiteSpace($sourcePath) -or
            [string]::IsNullOrWhiteSpace($blendPath) -or
            (-not ((SafeWithin $sourcePath $exportRoot) -or
                (SafeWithin $sourcePath $geometryRoot))) -or
            -not (SafeWithin $blendPath $blendRoot) -or
            -not (SafeWithin $reportPath $reportRoot)) {
            throw ('Untrusted report paths: ' + $reportPath)
        }
        if (-not (Test-Path -LiteralPath $sourcePath) -or
            -not (Test-Path -LiteralPath $blendPath)) {
            throw ('Source OBJ or Blender scene missing for ' + $reportPath)
        }
        $blendHashBefore = (Get-FileHash -LiteralPath $blendPath -Algorithm SHA256).Hash
        $startRecord = [PSCustomObject]@{
            event = 'started'
            utc = $start
            report = $reportPath
            source = $sourcePath
            blend = $blendPath
            old_blend_sha256 = $blendHashBefore
            stdout_log = $stdoutPath
        }
        Write-Status $startRecord
        Write-Output ('REAUDIT_START ' + $reportPath)

        & $BlenderExe -b -t 1 --factory-startup --python $importer -- $sourcePath $blendPath $reportPath |
            Tee-Object -FilePath $stdoutPath
        $blenderExit = $LASTEXITCODE
        if ($blenderExit -ne 0) {
            throw ('Blender re-audit returned exit ' + $blenderExit)
        }

        $updated = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
        if ($updated.status -ne 'ok' -or $updated.schema_version -ne 2 -or
            $updated.imported_scene.boundary.up_axis -ne 'Y' -or
            -not (Test-Path -LiteralPath ($reportPath + '.schema1.bak'))) {
            throw 'New schema-2 report, Y-up QA, or schema-1 backup missing'
        }
        $blendHashAfter = (Get-FileHash -LiteralPath $blendPath -Algorithm SHA256).Hash
        if ($blendHashBefore -ne $blendHashAfter) {
            throw 'Existing .blend SHA-256 changed: refusing a passing result'
        }
        $succeeded++
        Write-Status ([PSCustomObject]@{
            event = 'ok'
            utc = (Get-Date).ToUniversalTime().ToString('o')
            report = $reportPath
            blend_sha256_unchanged = $blendHashAfter
            ceiling_candidate_count = $updated.imported_scene.boundary.candidate_count
            geometry_classification = $updated.geometry_preservation.classification
            original_report_backup = $reportPath + '.schema1.bak'
        })
        Write-Output ('REAUDIT_OK ' + $reportPath)
    }
    catch {
        $failed++
        $failureReason = [string]$_
        Write-Status ([PSCustomObject]@{
            event = 'failure'
            utc = (Get-Date).ToUniversalTime().ToString('o')
            report = $reportPath
            reason = $failureReason
            original_blend_sha256 = $blendHashBefore
        })
        Write-Error ('REAUDIT_FAIL ' + $reportPath + ': ' + $failureReason) -ErrorAction Continue
        break # strict fail-fast: the next level is not attempted
    }
}

$summary = [PSCustomObject]@{
    utc = (Get-Date).ToUniversalTime().ToString('o')
    source_schema = 1
    target_schema = 2
    scan = $counts
    attempted = $attempted
    succeeded = $succeeded
    failed = $failed
    remaining_from_initial_scan = $counts.schema1_ok - $succeeded
    dry_run = $false
    max_items = $MaxItems
    blender_exe = $BlenderExe
    detail_log = $logPath
    stdout_folder = $stdoutRoot
    failure_reason = $failureReason
}
$text = ConvertTo-Json -InputObject $summary -Depth 8
[System.IO.File]::WriteAllText($summaryPath, $text + [Environment]::NewLine, $utf8)
Write-Output ('REAUDIT_SUMMARY ' + $summaryPath)
Write-Output ('REAUDIT_RESULT attempted=' + $attempted +
    ' succeeded=' + $succeeded + ' failed=' + $failed)
if ($failed -gt 0) { exit 1 }
