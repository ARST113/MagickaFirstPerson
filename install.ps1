[CmdletBinding()]
param([string]$GameDir)

$ErrorActionPreference = 'Stop'
if (-not $GameDir) { $GameDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }
$originalSHA = 'D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3'
$originalEngineSHA = 'AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8'
$root = $PSScriptRoot
$game = Join-Path $GameDir 'Magicka.exe'
$backup = Join-Path $GameDir 'Magicka.exe.before_firstperson_v11042'
$engine = Join-Path $GameDir 'PolygonHead.dll'
$engineBackup = Join-Path $GameDir 'PolygonHead.dll.before_firstperson_v11042'
$dll = Join-Path $GameDir 'MagickaFirstPerson.dll'
$ini = Join-Path $GameDir 'MagickaFirstPerson.ini'
$installRecord = Join-Path $root 'installed.hash'
$engineRecord = Join-Path $root 'installed_polygon.hash'
$staged = Join-Path $root 'dist\Magicka.FPS.staged.exe'
$engineStage = Join-Path $root 'dist\PolygonHead.FPS.staged.dll'

if (Get-Process -Name 'Magicka' -ErrorAction SilentlyContinue) {
    throw 'Close Magicka before installing.'
}
if (-not (Test-Path $game)) { throw "Magicka.exe missing: $game" }
if ((Test-Path $installRecord) -or (Test-Path $engineRecord)) {
    throw 'Already installed; run uninstall.ps1 first.'
}
if ((Get-FileHash -LiteralPath $game -Algorithm SHA256).Hash -ne $originalSHA) {
    throw 'Unknown Magicka.exe hash. This patch only supports pristine v1.10.4.2.'
}
if ((Test-Path $backup) -and ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash -ne $originalSHA)) {
    throw 'An existing first-person backup has an unexpected hash.'
}
if ((Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash -ne $originalEngineSHA) {
    throw 'Unknown PolygonHead.dll hash. Refusing to patch unsupported renderer.'
}
if ((Test-Path $engineBackup) -and ((Get-FileHash -LiteralPath $engineBackup -Algorithm SHA256).Hash -ne $originalEngineSHA)) {
    throw 'An existing renderer backup has an unexpected hash.'
}

powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'build.ps1') -GameDir $GameDir
if ($LASTEXITCODE -ne 0) { throw 'Build failed. Magicka.exe remains intact.' }
if (Test-Path $staged) { Remove-Item -LiteralPath $staged -Force }
& (Join-Path $root 'tools\PatchMagicka.exe') $game (Join-Path $root 'dist\MagickaFirstPerson.dll') $staged
if ($LASTEXITCODE -ne 0) { throw 'Patch validation failed. Magicka.exe remains intact.' }
if (Test-Path $engineStage) { Remove-Item -LiteralPath $engineStage -Force }
& (Join-Path $root 'tools\PatchPolygonHead.exe') $engine (Join-Path $root 'dist\MagickaFirstPerson.dll') $engineStage
if ($LASTEXITCODE -ne 0) { throw 'Renderer validation failed. Magicka.exe remains intact.' }

if (-not (Test-Path $backup)) { Copy-Item -LiteralPath $game -Destination $backup }
if ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash -ne $originalSHA) {
    throw 'Backup check failed. Magicka.exe remains intact.'
}
if (-not (Test-Path $engineBackup)) { Copy-Item -LiteralPath $engine -Destination $engineBackup }
if ((Get-FileHash -LiteralPath $engineBackup -Algorithm SHA256).Hash -ne $originalEngineSHA) {
    throw 'Renderer backup check failed. Magicka.exe remains intact.'
}
Copy-Item -LiteralPath (Join-Path $root 'dist\MagickaFirstPerson.dll') -Destination $dll -Force
if (-not (Test-Path $ini)) { Copy-Item -LiteralPath (Join-Path $root 'MagickaFirstPerson.ini') -Destination $ini }
try {
    Copy-Item -LiteralPath $engineStage -Destination $engine -Force
    Copy-Item -LiteralPath $staged -Destination $game -Force
    (Get-FileHash -LiteralPath $game -Algorithm SHA256).Hash | Set-Content -LiteralPath $installRecord -Encoding Ascii
    (Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash | Set-Content -LiteralPath $engineRecord -Encoding Ascii
} catch {
    Copy-Item -LiteralPath $backup -Destination $game -Force
    Copy-Item -LiteralPath $engineBackup -Destination $engine -Force
    Remove-Item -LiteralPath $installRecord,$engineRecord -ErrorAction SilentlyContinue
    throw
}
Write-Host 'Magicka First Person installed. F8 toggles FPS; F9 toggles viewmodel hands.'
Write-Host "Original backup preserved: $backup"
Write-Host "Original renderer backup preserved: $engineBackup"
