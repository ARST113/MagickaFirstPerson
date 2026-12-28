param([switch]$Current)
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$mod=(Resolve-Path "$r\..\..").Path
$game=(Resolve-Path "$mod\..").Path
$csc4="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$csc2="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
Push-Location -LiteralPath $r
try {
    & "$r\compile.ps1" -Current:$Current
    $log=if($Current){"$r\result-dial.txt"}else{"$r\result.txt"}
    & $csc4 /nologo /target:exe /platform:x86 /reference:Mono.Cecil.dll /reference:Mono.Cecil.Rocks.dll /out:Inspect.exe Inspect.cs
    if ($LASTEXITCODE) {throw 'Cannot compile IL inspection'}
    & $csc2 /nologo /target:exe /platform:x86 "/reference:$xna" /out:Functional.exe Functional.cs
    if ($LASTEXITCODE) {throw 'Cannot compile JIT runner'}
    & .\Functional.exe "$mod\research\r13_run\R14i" $game |Tee-Object $log
    if ($LASTEXITCODE) {throw 'JIT runner failed'}
} finally {Pop-Location}

