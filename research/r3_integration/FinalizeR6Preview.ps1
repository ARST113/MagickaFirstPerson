<#
Finalizes a new staged r6 preview after stage_preview.ps1 has compiled it.
The stage builder includes an obsolete generated_v3 package in its top level;
replace that package with the verified six-room set. The known defective room
geometry stays disabled by the tested r5 INI configuration.
#>
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$StageDir)
$ErrorActionPreference = 'Stop'
$mod = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$game = (Resolve-Path (Join-Path $mod '..')).Path
$dist = (Resolve-Path (Join-Path $mod 'dist')).Path
$stage = (Resolve-Path -LiteralPath $StageDir).Path
if (!$stage.StartsWith($dist + [IO.Path]::DirectorySeparatorChar,
    [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Stage must be an existing child of FirstPersonMod/dist'
}
$verified = Join-Path $dist 'rooms_blender_20261109_r3\FirstPersonEnclosures'
$baselineConfig = Join-Path $dist 'rooms_integration_20261110_qoder_r5_skywall\game_test\MagickaFirstPerson.ini'
$baselineSaves = Join-Path $dist 'rooms_integration_20261110_qoder_r5_skywall\game_test\SaveData'
$gameTest = Join-Path $stage 'game_test'
$pack = Join-Path $stage 'FirstPersonEnclosures'
$testPack = Join-Path $gameTest 'FirstPersonEnclosures'
foreach ($required in @($verified, $baselineConfig, $baselineSaves, $gameTest, $pack, $testPack,
    (Join-Path $stage 'MagickaFirstPerson.dll'))) {
    if (!(Test-Path -LiteralPath $required)) { throw "Missing: $required" }
}
$files = @(Get-ChildItem -LiteralPath $verified -File)
if ($files.Count -ne 7 -or @($files | Where-Object { $_.Extension -eq '.bin' }).Count -ne 6 -or
    @($files | Where-Object { $_.Name -eq 'enclosures.index' }).Count -ne 1) {
    throw 'Expected exactly six verified room binaries and one index'
}
foreach ($file in $files) {
    $sourceHash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    $testFile = Join-Path $testPack $file.Name
    if (!(Test-Path -LiteralPath $testFile) -or
        (Get-FileHash -LiteralPath $testFile -Algorithm SHA256).Hash -ne $sourceHash) {
        throw "Stage game_test enclosure mismatch: $($file.Name)"
    }
}

# Prepare and verify the replacement before retiring the rejected catalog.
$prepared = Join-Path $stage 'FirstPersonEnclosures.verified_prepared'
if (Test-Path -LiteralPath $prepared) { throw "Temporary target already exists: $prepared" }
Copy-Item -LiteralPath $verified -Destination $prepared -Recurse
foreach ($file in $files) {
    if ((Get-FileHash -LiteralPath (Join-Path $prepared $file.Name)).Hash -ne
        (Get-FileHash -LiteralPath $file.FullName).Hash) {
        throw "Prepared package digest mismatch: $($file.Name)"
    }
}
Remove-Item -LiteralPath $pack -Recurse -Force
Move-Item -LiteralPath $prepared -Destination $pack
Copy-Item -LiteralPath $baselineConfig -Destination (Join-Path $gameTest 'MagickaFirstPerson.ini') -Force

# Carry forward the latest isolated r5 campaign/profile, preserving the fresh
# stage builder's older save snapshot. Never read or write the real SaveData.
$stageSaves = Join-Path $gameTest 'SaveData'
$snapshot = Join-Path $stage 'SaveData.before_r5_resume'
if (!(Test-Path -LiteralPath $stageSaves -PathType Container)) { throw 'Stage save folder missing' }
if (Test-Path -LiteralPath (Join-Path $gameTest 'MagickaFirstPerson.log')) {
    throw 'The stage has gameplay logs; refusing to overwrite its active saves'
}
if (!(Test-Path -LiteralPath $snapshot)) {
    Copy-Item -LiteralPath $stageSaves -Destination $snapshot -Recurse
}
$saveFiles = @(Get-ChildItem -LiteralPath $baselineSaves -Recurse -File)
if ($saveFiles.Count -lt 3) { throw 'r5 save set is incomplete' }
foreach ($file in $saveFiles) {
    $relative = $file.FullName.Substring($baselineSaves.Length + 1)
    $destination = Join-Path $stageSaves $relative
    $parent = Split-Path -Parent $destination
    if (!(Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
    Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $destination).Hash) {
        throw "r5 save copy failed digest check: $relative"
    }
}
$config = Get-Content -LiteralPath (Join-Path $gameTest 'MagickaFirstPerson.ini')
if (@($config | Where-Object { $_ -eq 'reconstructed_ceilings=false' }).Count -ne 1 -or
    @($config | Where-Object { $_ -eq 'enabled=true' }).Count -ne 1) {
    throw 'Unsafe preview configuration'
}
foreach ($stem in @('Magicka.exe', 'PolygonHead.dll')) {
    if ((Get-FileHash (Join-Path $game $stem)).Hash -ne
        (Get-FileHash (Join-Path $game ($stem + '.before_firstperson_v11042'))).Hash) {
        throw "Original game binary hash mismatch: $stem"
    }
}
$report = [ordered]@{
    staged_at_utc = [DateTime]::UtcNow.ToString('o')
    stage = $stage
    game_started = $false
    original_game_binaries_unchanged = $true
    reconstructed_ceilings = $false
    staged_save_source = 'r5_skywall/game_test/SaveData'
    staged_save_files_verified = $saveFiles.Count
    staged_campaign_sha256 = (Get-FileHash (Join-Path $stageSaves 'campaign.sav')).Hash
    verified_rooms = @($files | Where-Object { $_.Extension -eq '.bin' } | ForEach-Object { $_.Name })
    runtime_sha256 = (Get-FileHash (Join-Path $stage 'MagickaFirstPerson.dll')).Hash
    staged_game_sha256 = (Get-FileHash (Join-Path $stage 'Magicka.FPS.staged.exe')).Hash
    staged_renderer_sha256 = (Get-FileHash (Join-Path $stage 'PolygonHead.FPS.staged.dll')).Hash
}
$report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $stage 'r6_packaging_report.json') -Encoding UTF8
Write-Output ('R6_PREVIEW_PACKAGED_SIX_ROOMS; reconstructed_ceilings=false; r5 saves=' + $saveFiles.Count + '; originals unchanged')
