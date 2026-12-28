param()
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    uv run --offline --no-project python -B "$r\dispatch.py"
    if ($LASTEXITCODE) {throw 'Cannot extract switch'}
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    & $compiler /nologo /nowarn:0414 /platform:x86 "/out:$r\Dispatch.exe" "$r\Dispatch.cs" 'FirstPersonMod\src\SceneEnclosureSource.cs'
    if ($LASTEXITCODE) {throw 'Cannot compile dispatch harness'}
    & "$r\Dispatch.exe" | Tee-Object "$r\dispatchResult.txt"
    if ($LASTEXITCODE) {throw 'Scene dispatch failed'}
} finally {
    Pop-Location
}

