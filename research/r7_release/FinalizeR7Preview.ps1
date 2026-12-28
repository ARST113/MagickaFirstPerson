# Only for a newly staged r7 directory. Reuses source-pinned six-room
# fail-closed packaging and then advances its isolated campaign saves to the
# latest played r6b state. Never reads/writes the real Magicka SaveData.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$StageDir, [switch]$FromR6Packaged)
$ErrorActionPreference='Stop'
$mod=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$game=(Resolve-Path (Join-Path $mod '..')).Path
$dist=(Resolve-Path (Join-Path $mod 'dist')).Path
$stage=(Resolve-Path -LiteralPath $StageDir).Path
$baseline=Join-Path $dist 'rooms_integration_20261110_qoder_r6b_cutscene\game_test'
if (!$stage.StartsWith($dist + [IO.Path]::DirectorySeparatorChar,
    [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Stage must be a child of FirstPersonMod/dist'
}
if ($stage -eq (Join-Path $dist 'rooms_integration_20261110_qoder_r6b_cutscene')) {
    throw 'Refusing to change the known r6b comparison baseline'
}
foreach($path in @((Join-Path $baseline 'SaveData'),
    (Join-Path $baseline 'MagickaFirstPerson.ini'),
    (Join-Path $stage 'game_test'),
    (Join-Path $stage 'Magicka.FPS.staged.exe'))) {
    if (!(Test-Path -LiteralPath $path)) { throw "Missing: $path" }
}
$r6Report = Join-Path $stage 'r6_packaging_report.json'
if (Test-Path -LiteralPath (Join-Path $stage 'r7_packaging_report.json')) {
    throw 'Stage already finalized by R7; never replay the packaging operation'
}
if ((Test-Path -LiteralPath $r6Report) -and -not $FromR6Packaged) {
    throw 'Stage already R6-packaged; specify -FromR6Packaged only for a new, unplayed R7 candidate'
}
if (Test-Path -LiteralPath (Join-Path $stage 'game_test\MagickaFirstPerson.log')) {
    throw 'Game has been started in the stage; refusing to overwrite saves'
}
if (-not $FromR6Packaged) {
    & (Join-Path $mod 'research\r3_integration\FinalizeR6Preview.ps1') -StageDir $stage
    if (!$?) { throw 'Baseline fail-closed packaging failed' }
} elseif (!(Test-Path -LiteralPath $r6Report)) {
    throw '-FromR6Packaged requires a prior r6_packaging_report.json'
}

$source=Join-Path $baseline 'SaveData'
$dest=Join-Path $stage 'game_test\SaveData'
$before=Join-Path $stage 'SaveData.before_r6b_resume'
if (Test-Path -LiteralPath $before) { throw 'Snapshot already exists' }
Copy-Item -LiteralPath $dest -Destination $before -Recurse
$files=@(Get-ChildItem -LiteralPath $source -Recurse -File)
if ($files.Count -lt 3) { throw 'r6b saves unavailable' }
foreach($file in $files) {
    $relative=$file.FullName.Substring($source.Length+1)
    $target=Join-Path $dest $relative
    $parent=Split-Path -Parent $target
    if (!(Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
    Copy-Item -LiteralPath $file.FullName -Destination $target -Force
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne
        (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash) {
        throw "r6b save hash mismatch: $relative"
    }
}
$stagedFiles=@(Get-ChildItem -LiteralPath $dest -Recurse -File)
if ($stagedFiles.Count -ne $files.Count) {
    throw "Unexpected stale save files after r6b resume: source=$($files.Count), staged=$($stagedFiles.Count)"
}
Copy-Item -LiteralPath (Join-Path $baseline 'MagickaFirstPerson.ini') -Destination (Join-Path $stage 'game_test\MagickaFirstPerson.ini') -Force
$config=Get-Content -LiteralPath (Join-Path $stage 'game_test\MagickaFirstPerson.ini')
if (@($config | Where-Object {$_ -eq 'enabled=true'}).Count -ne 1 -or
    @($config | Where-Object {$_ -eq 'reconstructed_ceilings=false'}).Count -ne 1) {
    throw 'Unsafe config after r6b resume'
}
$existing=Get-Content -LiteralPath (Join-Path $stage 'r6_packaging_report.json') -Raw | ConvertFrom-Json
$report=[ordered]@{
    stage=$stage
    built_at_utc=[DateTime]::UtcNow.ToString('o')
    original_game_binaries_unchanged=$true
    staged_save_source='r6b_cutscene/game_test/SaveData'
    staged_save_files_verified=$files.Count
    staged_campaign_sha256=(Get-FileHash (Join-Path $dest 'campaign.sav')).Hash
    room_files=@($existing.verified_rooms)
    reconstructed_ceilings=$false
    staged_exe_sha256=(Get-FileHash (Join-Path $stage 'Magicka.FPS.staged.exe')).Hash
    test_exe_sha256=(Get-FileHash (Join-Path $stage 'game_test\Magicka.exe')).Hash
    runtime_sha256=(Get-FileHash (Join-Path $stage 'MagickaFirstPerson.dll')).Hash
    game_started=$false
}
if ($report.staged_exe_sha256 -ne $report.test_exe_sha256) { throw 'Stage/test executable mismatch' }
foreach($stem in @('Magicka.exe','PolygonHead.dll')) {
    if ((Get-FileHash (Join-Path $game $stem)).Hash -ne
        (Get-FileHash (Join-Path $game ($stem+'.before_firstperson_v11042'))).Hash) {
        throw "Original changed: $stem"
    }
}
$report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $stage 'r7_packaging_report.json') -Encoding UTF8
Write-Output ('R7_STAGE_READY six_room_failclosed=True, r6b_saves='+$files.Count+', originals_unchanged=True')
