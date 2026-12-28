[CmdletBinding()]
param(
    [string]$GameDir,
    [string]$OutputDir,
    [string]$BlenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe',
    [ValidateRange(1,142)][int]$Limit = 142,
    [ValidateRange(1,2048)][int]$MaxAssetMB = 150
)

$ErrorActionPreference = 'Stop'
if (-not $GameDir) { $GameDir = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
if (-not $OutputDir) { $OutputDir = Join-Path $PSScriptRoot 'output' }
$manifest = Join-Path $OutputDir 'scene_manifest.json'
$exporter = Join-Path $PSScriptRoot 'exports\XnbExport.exe'
$exporterConfig = Join-Path $PSScriptRoot 'exports\XnbExport.exe.config'
$blenderScript = Join-Path $PSScriptRoot 'blender_import.py'
$progressFile = Join-Path $OutputDir 'rebuild_status.csv'
$logFolder = Join-Path $OutputDir 'rebuild_logs'
$objRoot = Join-Path $OutputDir 'geometry_obj'
$blendRoot = Join-Path $OutputDir 'blender_scenes'
$reportRoot = Join-Path $OutputDir 'blender_reports'

foreach ($required in @($manifest, $exporter, $exporterConfig, $BlenderExe, $blenderScript)) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Required tool/input missing: $required"
    }
}
New-Item -ItemType Directory -Force -Path $logFolder,$objRoot,$blendRoot,$reportRoot | Out-Null
if (-not (Test-Path -LiteralPath $progressFile)) {
    Set-Content -LiteralPath $progressFile -Encoding UTF8 -Value 'time,scene,status,detail,blend_path'
}

function Add-Result([string]$scene, [string]$status, [string]$detail,
    [string]$blend) {
    $row = [pscustomobject]@{
        time=(Get-Date -Format o)
        scene=$scene
        status=$status
        detail=$detail
        blend_path=$blend
    }
    $line = $row | ConvertTo-Csv -NoTypeInformation | Select-Object -Last 1
    Add-Content -LiteralPath $progressFile -Value $line -Encoding UTF8
}

$records = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
$models = @($records | Where-Object { $_.status -like 'ready*' -and $_.model_path } |
    Sort-Object scene | Select-Object -First $Limit)
$n = 0
$success = 0
$failure = 0
foreach ($record in $models) {
    $n++
    $rel = ($record.scene -replace '\.xml$', '')
    $obj = Join-Path $objRoot ($rel + '.obj')
    $blend = Join-Path $blendRoot ($rel + '.blend')
    $report = Join-Path $reportRoot ($rel + '.json')
    $log = Join-Path $logFolder ($rel + '.log')
    New-Item -ItemType Directory -Path (Split-Path -Parent $obj),
        (Split-Path -Parent $blend),(Split-Path -Parent $report),
        (Split-Path -Parent $log) -Force | Out-Null

    if ((Test-Path -LiteralPath $blend) -and (Test-Path -LiteralPath $report)) {
        $success++
        Add-Result $record.scene 'already_done' '' $blend
        continue
    }
    $disk = Get-PSDrive -Name ([IO.Path]::GetPathRoot($OutputDir).Substring(0,1))
    if ($disk.Free -lt 10GB) {
        Add-Result $record.scene 'disk_limit' 'Free space below 10 GB' ''
        throw 'Rebuild stopped: output volume has less than 10 GiB free'
    }
    if (-not (Test-Path -LiteralPath $record.model_path)) {
        $failure++
        Add-Result $record.scene 'missing_model' '' ''
        continue
    }
    $sourceLength = (Get-Item -LiteralPath $record.model_path).Length
    if ($sourceLength -gt $MaxAssetMB * 1MB) {
        $failure++
        Add-Result $record.scene 'oversized_model' "$sourceLength bytes" ''
        continue
    }

    $phase = 'obj'
    try {
        if (-not (Test-Path -LiteralPath $obj)) {
            $prior = $ErrorActionPreference
            try {
                $ErrorActionPreference = 'Continue'
                & $exporter $record.model_path $obj --visible-only 2>&1 | Out-File -LiteralPath $log -Append -Encoding UTF8
                $result = $LASTEXITCODE
            } finally { $ErrorActionPreference = $prior }
            if ($result -ne 0 -or -not (Test-Path -LiteralPath $obj)) {
                throw "OBJ exporter failed with exit $result"
            }
        }
        # An XNB can have zero static BiTree meshes and contain only animated
        # LevelParts (e.g. Highlands/hl_s2). A zero-triangle OBJ is NOT a
        # reconstructed scene; refuse to publish an empty Blender success.
        $exportJson = [System.IO.Path]::ChangeExtension($obj, '.export.json')
        if (-not (Test-Path -LiteralPath $exportJson -PathType Leaf)) {
            throw "OBJ export manifest missing: $exportJson"
        }
        $exportMeta = Get-Content -LiteralPath $exportJson -Raw | ConvertFrom-Json
        if ([int]$exportMeta.exported_triangles -le 0) {
            $failure++
            $animatedCount = [int]$exportMeta.source_animated_level_parts_declared
            Add-Result $record.scene 'animated_only_requires_export' "No static triangles; animated parts=$animatedCount" ''
            Add-Content -LiteralPath $log -Encoding UTF8 -Value "SKIPPED Blender: zero static triangles, animated parts=$animatedCount; not a recovered scene."
            continue
        }
        $phase = 'blender'
        $prior = $ErrorActionPreference
        try {
            $ErrorActionPreference = 'Continue'
            & $BlenderExe -b -t 1 --factory-startup --python $blenderScript -- $obj $blend $report 2>&1 | Out-File -LiteralPath $log -Append -Encoding UTF8
            $result = $LASTEXITCODE
        } finally { $ErrorActionPreference = $prior }
        if ($result -ne 0 -or -not (Test-Path -LiteralPath $blend) -or
            -not (Test-Path -LiteralPath $report)) {
            throw "Blender failed with exit $result or did not create artifacts"
        }
        $success++
        Add-Result $record.scene 'ok' '' $blend
    } catch {
        $failure++
        Add-Result $record.scene ('failed_' + $phase) $_.Exception.Message ''
        Add-Content -LiteralPath $log -Encoding UTF8 -Value $_.Exception.ToString()
    }
    if ($n % 5 -eq 0) {
        Write-Output "Rebuild $n/$($models.Count): ok=$success failed=$failure"
    }
}
Write-Output "Rebuild finished: $success successful; $failure failures"
if ($failure -gt 0) { exit 2 }
