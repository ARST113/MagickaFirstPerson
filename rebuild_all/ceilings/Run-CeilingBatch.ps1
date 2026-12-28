# Research-only sequential Blender 4.5 batch over ALL 142 original XML scenes.
# Existing files are never overwritten; the run name must be unique.
param(
    [Parameter(Mandatory=$true)][string]$RunName,
    [string[]]$Only = @()
)
$ErrorActionPreference = 'Stop'
if ($RunName -notmatch '^[A-Za-z0-9_-]{1,64}$') {
    throw 'RunName must be a short folder name [A-Za-z0-9_-], no path separators.'
}
$dir = [IO.Path]::GetFullPath($PSScriptRoot)
$parent = [IO.Path]::GetFullPath((Join-Path $dir '..'))
$manifest = Join-Path $parent 'output\scene_manifest.json'
$exports = Join-Path $parent 'output\geometry_obj'
$pilot = Join-Path $parent 'exports'
$blenderReports = Join-Path $parent 'output\blender_reports'
$script = Join-Path $dir 'roof_candidates.py'
$destination = Join-Path $dir $RunName
$blenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
foreach ($required in @($manifest,$exports,$pilot,$blenderReports,$script,$blenderExe)) {
    if (!(Test-Path -LiteralPath $required)) { throw ('Missing input: '+$required) }
}
if (Test-Path -LiteralPath $destination) {
    throw ('Refusing to overwrite existing run: '+$destination)
}
$arguments = @('-b','-t','1','--factory-startup','--python',$script,'--',
    '--manifest',$manifest,'--exports',$exports,'--fallback-exports',$pilot,
    '--blender-reports',$blenderReports,'--output',$destination)
if ($Only.Count) {
    # powershell.exe -File may pass -Only wc_s1,wc_s2 as ONE literal string;
    # normalize comma and whitespace separators before invoking Python.
    $models = @($Only | ForEach-Object { $_ -split '[,\s]+' } | Where-Object { $_ })
    foreach($model in $models){
        if($model -notmatch '^[A-Za-z0-9_-]{1,120}$'){throw 'Invalid -Only model name'}
    }
    if ($models.Count) { $arguments += '--only'; $arguments += $models }
}
& $blenderExe @arguments
if ($LASTEXITCODE -ne 0) { throw ('Ceiling candidate scan failed: exit '+$LASTEXITCODE) }
$reportPath=Join-Path $destination 'roof_candidate_manifest.json'
if (!(Test-Path -LiteralPath $reportPath)) {throw 'Expected candidate manifest missing'}
$report=Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
Write-Output ('SCANNED_SCENES='+$report.selected_scene_rows+' DISTINCT_MODELS='+$report.selected_model_count)
$report.status_counts | Format-List
Write-Output ('REPORT='+$reportPath)
