# Read-only post-install check. Run before opening Magicka to compare migrated saves.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$GameDir,
    [ValidatePattern('^R[0-9]{2,4}[a-z]$')][string]$Version = 'R29f',
    [string]$StageDir,
    [string]$CompareSavesWith,
    [switch]$SkipLauncher
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$game = (Resolve-Path -LiteralPath $GameDir).ProviderPath
$release = Join-Path $game ('FirstPersonMod\dist\fps_' + $Version.ToLowerInvariant())
$copy = Join-Path $release 'game_test'

function Assert-PlainPath([string]$Path, [bool]$Directory) {
    $item = Get-Item -LiteralPath $Path -Force
    if ($item.PSIsContainer -ne $Directory -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Expected a local, unlinked path at $Path"
    }
}
function Assert-Digest([string]$Path, [string]$Expected) {
    Assert-PlainPath $Path $false
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Expected) {
        throw "SHA256 mismatch for $Path"
    }
}
function Compare-InstallFile([string]$Source, [string]$Destination) {
    Assert-Digest $Destination (Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash
}

foreach ($dir in $release,$copy,"$copy\SaveData","$copy\cache") {
    Assert-PlainPath $dir $true
}
if (!$SkipLauncher) { Assert-PlainPath "$release\Magicka-FPS.exe" $false }
foreach ($file in 'Magicka.exe','PolygonHead.dll') {
    Assert-PlainPath "$game\$file" $false
    Assert-PlainPath "$copy\$file" $false
    if ((Get-FileHash "$game\$file").Hash -eq (Get-FileHash "$copy\$file").Hash) {
        throw "Unpatched copy of $file"
    }
}
if ($StageDir) {
    Compare-InstallFile "$StageDir\Magicka.FPS.staged.exe" "$copy\Magicka.exe"
    Compare-InstallFile "$StageDir\PolygonHead.FPS.staged.dll" "$copy\PolygonHead.dll"
    Compare-InstallFile "$StageDir\MagickaFirstPerson.dll" "$copy\MagickaFirstPerson.dll"
} else {
    Assert-PlainPath "$copy\MagickaFirstPerson.dll" $false
}
$runtime = @(
    'BouncyCastle_GameSparks.dll','GameSparks.Api.dll','GameSparks.dll','Interop.UPNPLib.dll',
    'JigLibX.dll','PdxConnect.dll','pops_api.dll','PopsApiWrapper.dll','steam_api.dll',
    'SteamWrapper.dll','XInputHelper.dll','XNAnimation.dll','Magicka.exe.config'
)
foreach ($name in $runtime) { Compare-InstallFile "$game\$name" "$copy\$name" }
if (Test-Path -LiteralPath "$game\Magicka.GcDiagnostics.dll") {
    Compare-InstallFile "$game\Magicka.GcDiagnostics.dll" "$copy\Magicka.GcDiagnostics.dll"
}
if ([IO.File]::ReadAllText("$copy\steam_appid.txt").Trim() -ne '42910') {
    throw 'Unexpected Steam AppID'
}
foreach ($name in 'Content','Cursors') {
    $item = Get-Item -LiteralPath "$copy\$name"
    $target = [IO.Path]::GetFullPath("$game\$name")
    if ($item.LinkType -ne 'Junction' -or @($item.Target).Count -ne 1 -or
        [IO.Path]::GetFullPath([string](@($item.Target)[0])) -ne $target -or ![IO.Directory]::Exists($target)) {
        throw "Expected $name junction to $target"
    }
}
Assert-PlainPath "$copy\MagickaFirstPerson.ini" $false
if (!(Select-String -Quiet -LiteralPath "$copy\MagickaFirstPerson.ini" -Pattern '^\s*spell_profile\s*=\s*fps_v3\s*$')) {
    throw 'Expected the fps_v3 profile in the installed copy'
}
if (!(Select-String -Quiet -LiteralPath "$copy\MagickaFirstPerson.ini" -Pattern '^\s*show_hands\s*=\s*true\s*$')) {
    throw 'Expected first-person hands to be enabled'
}
Write-Output "PASS $Version original game, patched binaries, local dependencies, Steam AppID, hands and junctions"

function Test-Overlays([string]$overlays) {
Assert-PlainPath $overlays $true
if ($StageDir) {
    foreach ($name in 'coverage_manifest.json','enclosures.index') {
        Compare-InstallFile "$StageDir\FirstPersonEnclosures\$name" "$overlays\$name"
    }
}
$manifest = Get-Content -LiteralPath "$overlays\coverage_manifest.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$rows = @($manifest.scenes | Where-Object { $_.PSObject.Properties['binary'] -and $_.binary })
$index = @(Get-Content -LiteralPath "$overlays\enclosures.index" -Encoding UTF8)
# Multiple in-game scene names can point at the same enclosure.
if ($rows.Count -ne 47 -or $index.Count -ne 68) { throw 'Unexpected enclosure count' }
foreach ($line in $index) {
    $parts = $line.Split([char]9)
    if ($parts.Length -ne 2 -or $parts[1] -notin $rows.binary) { throw "Invalid index entry $line" }
}
foreach ($row in $rows) {
    $name = [string]$row.binary
    if ($name -notmatch '^[\w.-]+\.bin$' -or $index -notcontains ($row.model + [char]9 + $name)) {
        throw "Missing or invalid enclosure reference $name"
    }
    Assert-Digest "$overlays\$name" $row.binary_sha256
}
Write-Output "PASS $($rows.Count) enclosure entries and SHA256 hashes"
}
if (Test-Path -LiteralPath "$copy\FirstPersonEnclosures") {
    Test-Overlays "$copy\FirstPersonEnclosures"
} elseif (!(Select-String -Quiet -LiteralPath "$copy\MagickaFirstPerson.ini" -Pattern '^\s*reconstructed_ceilings\s*=\s*false\s*$')) {
    throw 'Missing enclosure data for enabled overlays'
}

if ($CompareSavesWith) {
    $source = (Resolve-Path -LiteralPath $CompareSavesWith).ProviderPath
    if ($source.TrimEnd('\') -eq "$copy\SaveData") { throw 'Specify a different save folder for comparison' }
    $saves = @(Get-ChildItem -LiteralPath $source -Filter '*.sav' -File)
    if (!$saves.Count) { throw 'No reference saves to compare' }
    foreach ($save in $saves) {
        $dest = "$copy\SaveData\$($save.Name)"
        Compare-InstallFile $save.FullName $dest
        if ((Get-Item -LiteralPath $dest).LinkType) { throw "Linked save file $dest" }
    }
    Write-Output "PASS $($saves.Count) independent save files match $source"
}
if (Test-Path -LiteralPath "$copy\SaveData\Settings.sav") {
    Assert-PlainPath "$copy\SaveData\Settings.sav" $false
}
Write-Output "INSTALL_CHECKS_PASSED $copy"
