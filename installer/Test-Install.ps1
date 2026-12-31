# Read-only post-install check. Run before opening Magicka to compare migrated saves.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$GameDir,
    [ValidatePattern('^R[0-9]{2,4}[a-z]$')][string]$Version = 'R29e',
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
Assert-Digest "$game\Magicka.exe" 'D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3'
Assert-Digest "$game\PolygonHead.dll" 'AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8'
if ($StageDir) {
    Compare-InstallFile "$StageDir\Magicka.FPS.staged.exe" "$copy\Magicka.exe"
    Compare-InstallFile "$StageDir\PolygonHead.FPS.staged.dll" "$copy\PolygonHead.dll"
    Compare-InstallFile "$StageDir\MagickaFirstPerson.dll" "$copy\MagickaFirstPerson.dll"
} else {
    Assert-Digest "$copy\Magicka.exe" 'C3A4C4A41D457B02F110AF9E9BD41E5D782D0F02943A18EF662F143F99096D32'
    Assert-Digest "$copy\PolygonHead.dll" 'D1C6DCE40E16D7B0B45C2BA2A4B501C9220BF57D67AC5E1ED2BEBA375CF436C1'
    Assert-PlainPath "$copy\MagickaFirstPerson.dll" $false
}
$runtime = @(
    'BouncyCastle_GameSparks.dll','GameSparks.Api.dll','GameSparks.dll','Interop.UPNPLib.dll',
    'JigLibX.dll','PdxConnect.dll','pops_api.dll','PopsApiWrapper.dll','steam_api.dll',
    'SteamWrapper.dll','XInputHelper.dll','XNAnimation.dll','Magicka.exe.config'
)
foreach ($name in $runtime) { Compare-InstallFile "$game\$name" "$copy\$name" }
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
$reader = [IO.BinaryReader]::new([IO.File]::OpenRead("$copy\SaveData\Settings.sav"))
try {
    if ($reader.ReadString() -ne '1.10.4.2') { throw 'Unexpected Magicka settings version' }
    $null = $reader.ReadBytes(15)
    $width = $reader.ReadInt16()
    $height = $reader.ReadInt16()
    $hz = $reader.ReadInt16()
    $full = $reader.ReadBoolean()
    if ($width -le 0 -or $height -le 0 -or $hz -le 0) { throw 'Invalid video settings' }
    Write-Output "PASS display $($width)x$height@$hz fullscreen=$full"
} finally {
    $reader.Dispose()
}
Write-Output "INSTALL_CHECKS_PASSED $copy"
