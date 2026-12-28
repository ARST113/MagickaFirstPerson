$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot 'output'
$pidFile = Join-Path $output 'rebuild.pid'
$statusFile = Join-Path $output 'rebuild_status.csv'
$state = 'NOT_STARTED'
$pidValue = $null
if (Test-Path -LiteralPath $pidFile) {
    $pidValue = [int](Get-Content -LiteralPath $pidFile -Raw)
    if (Get-Process -Id $pidValue -ErrorAction SilentlyContinue) {
        $state = 'RUNNING'
    } else {
        $state = 'EXITED'
    }
}
$rows = @()
if (Test-Path -LiteralPath $statusFile) {
    $rows = @(Import-Csv -LiteralPath $statusFile)
}
$done = @($rows | Group-Object scene | ForEach-Object {
    $_.Group | Select-Object -Last 1
} | Sort-Object scene)
Write-Output ("STATUS=" + $state)
Write-Output ("PID=" + $pidValue)
Write-Output ("PROCESSED=" + $done.Count + "/142")
Write-Output ("STATUS_ROWS=" + $rows.Count)
$groups = @($done | Group-Object status | Sort-Object Name)
foreach ($group in $groups) {
    Write-Output ($group.Name.ToUpperInvariant() + "=" + $group.Count)
}
$stdout = Join-Path $output 'rebuild_run.stdout.log'
$stderr = Join-Path $output 'rebuild_run.stderr.log'
if (Test-Path $stdout) {
    Write-Output "LAST_PROGRESS:"
    Get-Content -LiteralPath $stdout -Tail 3
}
if ((Test-Path $stderr) -and (Get-Item -LiteralPath $stderr).Length -gt 0) {
    Write-Output "RECENT_STDERR:"
    Get-Content -LiteralPath $stderr -Tail 5
}
Write-Output ("BLEND_FILES=" + @(Get-ChildItem -LiteralPath (Join-Path $output 'blender_scenes') -Recurse -File -Filter '*.blend' -ErrorAction SilentlyContinue).Count)
$reportRoot = Join-Path $output 'blender_reports'
if (Test-Path -LiteralPath $reportRoot) {
    $schema1 = 0
    $schema2 = 0
    foreach ($report in @(Get-ChildItem -LiteralPath $reportRoot -Recurse -File -Filter '*.json')) {
        try {
            $obj = Get-Content -LiteralPath $report.FullName -Raw | ConvertFrom-Json
            if ($obj.status -ne 'ok') { continue }
            if ($obj.schema_version -eq 1) { $schema1++ }
            if ($obj.schema_version -eq 2) { $schema2++ }
        } catch { }
    }
    Write-Output ("REPORTS_SCHEMA1=" + $schema1)
    Write-Output ("REPORTS_SCHEMA2=" + $schema2)
}
