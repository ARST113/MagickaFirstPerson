param()
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    uv run --offline --no-project python -B "$r\candidate.py"
    if ($LASTEXITCODE) {throw 'Cannot produce candidate'}
    if (!(Select-String -Quiet -LiteralPath '.\FirstPersonMod\src\CastleDungeon.cs' -Pattern 'private sealed class WarlordHall')) {
        git apply --check --ignore-space-change "$r\Warlord.diff"
        if ($LASTEXITCODE) {throw 'Diff failed to validate'}
    }
    & "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe" /nologo /nowarn:0414 /platform:x86 "/out:$r\Dispatch.exe" "$r\Dispatch.cs" 'FirstPersonMod\src\SceneEnclosureSource.cs'
    if ($LASTEXITCODE) {throw 'Cannot compile dispatch harness'}
    & "$r\Dispatch.exe" | Tee-Object "$r\dispatchResult.txt"
    if ($LASTEXITCODE) {throw 'Scene dispatch failed'}
    & "$r\capture.ps1"
    if ($LASTEXITCODE) {throw 'Matrix check failed'}
    uv run --no-project --offline --with numpy python -B "$r\check.py" | Tee-Object "$r\result.txt"
    if ($LASTEXITCODE) {throw 'Geometry verification failed'}
} finally {
    Pop-Location
}

