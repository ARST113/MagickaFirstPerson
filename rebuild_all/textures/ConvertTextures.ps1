# Offline XNA3.1 Magicka texture conversion with strict output isolation.
# Defaults to List mode and a two-file budget. No game content is ever written.
param(
    [ValidateSet("List", "Probe", "Decode")]
    [string]$Mode = "List",
    [ValidateRange(1, 20000)]
    [int]$MaxFiles = 2,
    [string]$Pattern = "*.xnb"
)

$ErrorActionPreference = "Stop"
$toolRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$gameRoot = [System.IO.Path]::GetFullPath((Join-Path $toolRoot "..\..\.."))
$inputRoot = Join-Path $gameRoot "Content\Levels\Textures"
$outputRoot = Join-Path $toolRoot "png"
$converter = Join-Path $toolRoot "XnbTextureDecode.exe"
if (-not (Test-Path -LiteralPath $inputRoot -PathType Container)) {
    throw "Original Content/Levels/Textures folder not found at $inputRoot"
}
if (-not (Test-Path -LiteralPath $converter -PathType Leaf)) {
    throw "Missing converter EXE at $converter; compile it before invoking this script"
}
if ([System.IO.Path]::GetFullPath($outputRoot).StartsWith(
        $toolRoot.TrimEnd('\') + '\',
        [System.StringComparison]::OrdinalIgnoreCase) -eq $false) {
    throw "Output path escapes the isolated textures folder"
}
if ($Pattern -match '[\\/]' -or $Pattern -match '[<>:"|]') {
    throw "Pattern must be a filename wildcard without path separators"
}

$inputs = @(
    Get-ChildItem -LiteralPath $inputRoot -Recurse -File -Filter $Pattern |
        Sort-Object FullName |
        Select-Object -First $MaxFiles
)
Write-Host ("mode={0} matched={1} max={2} game_input={3} output={4}" -f
    $Mode, $inputs.Count, $MaxFiles, $inputRoot, $outputRoot)
if ($inputs.Count -eq 0) { throw "No files matched $Pattern" }

$done = 0
$skipped = 0
foreach ($file in $inputs) {
    # The relative output mirrors Content/Levels/Textures, retaining file stems.
    $relative = $file.FullName.Substring($inputRoot.TrimEnd('\').Length).TrimStart('\')
    $pngRelative = [System.IO.Path]::ChangeExtension($relative, ".png")
    $target = [System.IO.Path]::GetFullPath((Join-Path $outputRoot $pngRelative))
    if (-not $target.StartsWith($toolRoot.TrimEnd('\') + '\',
            [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Calculated output escaped the isolated folder: $target"
    }
    Write-Host ("source={0} output={1}" -f $file.FullName, $target)
    if ($Mode -eq "List") { continue }
    if ($Mode -eq "Decode" -and (Test-Path -LiteralPath $target)) {
        Write-Warning ("Already exists (not overwritten): {0}" -f $target)
        ++$skipped
        continue
    }
    if ($Mode -eq "Probe") {
        & $converter probe $file.FullName
    }
    else {
        & $converter decode $file.FullName $target
    }
    if ($LASTEXITCODE -ne 0) {
        throw ("Converter exited with code {0} for {1}; stopped safely" -f
            $LASTEXITCODE, $file.FullName)
    }
    ++$done
}
Write-Host ("completed={0} skipped_existing={1} mode={2}" -f $done, $skipped, $Mode)
