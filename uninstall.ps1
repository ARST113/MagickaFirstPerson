[CmdletBinding()]
param([string]$GameDir)

$ErrorActionPreference = 'Stop'
if (-not $GameDir) { $GameDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }
$originalSHA = 'D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3'
$originalEngineSHA = 'AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8'
$game = Join-Path $GameDir 'Magicka.exe'
$backup = Join-Path $GameDir 'Magicka.exe.before_firstperson_v11042'
$engine = Join-Path $GameDir 'PolygonHead.dll'
$engineBackup = Join-Path $GameDir 'PolygonHead.dll.before_firstperson_v11042'
$dll = Join-Path $GameDir 'MagickaFirstPerson.dll'
$record = Join-Path $PSScriptRoot 'installed.hash'
$engineRecord = Join-Path $PSScriptRoot 'installed_polygon.hash'

if (Get-Process -Name 'Magicka' -ErrorAction SilentlyContinue) {
    throw 'Close Magicka before restoring.'
}
if (-not (Test-Path $backup) -or -not (Test-Path $record)) {
    throw 'Original backup or installation record is missing.'
}
if ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash -ne $originalSHA) {
    throw 'Original backup hash mismatch.'
}
$current = (Get-FileHash -LiteralPath $game -Algorithm SHA256).Hash
$expectedCurrent = (Get-Content -LiteralPath $record -Raw).Trim()
if ($current -ne $expectedCurrent) {
    throw 'Game executable changed since installation; refusing to overwrite it.'
}
if (Test-Path $engineRecord) {
    if (-not (Test-Path $engineBackup)) { throw 'Renderer backup missing.' }
    if ((Get-FileHash -LiteralPath $engineBackup -Algorithm SHA256).Hash -ne $originalEngineSHA) {
        throw 'Original renderer backup hash mismatch.'
    }
    $expectedEngine = (Get-Content -LiteralPath $engineRecord -Raw).Trim()
    if ((Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash -ne $expectedEngine) {
        throw 'Renderer has changed since installation. Refusing to overwrite it.'
    }
}
Copy-Item -LiteralPath $backup -Destination $game -Force
if (Test-Path $engineRecord) { Copy-Item -LiteralPath $engineBackup -Destination $engine -Force }
if ((Get-FileHash -LiteralPath $game -Algorithm SHA256).Hash -ne $originalSHA) {
    throw 'Restored executable failed SHA256 verification.'
}
if ((Test-Path $engineRecord) -and
    ((Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash -ne $originalEngineSHA)) {
    throw 'Restored renderer failed SHA256 verification.'
}
if (Test-Path $dll) { Remove-Item -LiteralPath $dll -Force }
Remove-Item -LiteralPath $record -Force
if (Test-Path $engineRecord) { Remove-Item -LiteralPath $engineRecord -Force }
Write-Host 'Original Magicka restored; personal INI and pristine backup retained.'
