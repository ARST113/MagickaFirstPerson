# Independent R13e baseline. No game entry point or input APIs are invoked.
[CmdletBinding()]
param([string]$Stage='R13e')
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=[IO.Path]::GetFullPath((Join-Path $root '..\..'))
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$build=(Resolve-Path -LiteralPath (Join-Path $mod "research\r13_run\$Stage")).Path
$base=Join-Path $game 'Magicka.exe.before_firstperson_v11042'
$csc4="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$csc2="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
Push-Location -LiteralPath $root
try {
    Copy-Item -LiteralPath "$build\Mono.Cecil.dll","$build\Mono.Cecil.Rocks.dll" -Destination $root -Force
    & $csc4 /nologo /target:exe /platform:x86 /reference:Mono.Cecil.dll /reference:Mono.Cecil.Rocks.dll /out:Inspect.exe Inspect.cs
    if ($LASTEXITCODE) {throw 'Cannot compile IL inspection'}
    & .\Inspect.exe $build $base | Set-Content -Encoding utf8 -LiteralPath .\il.txt
    if ($LASTEXITCODE) {throw 'IL check failed'}
    Get-Content .\il.txt -Encoding utf8 | Select-String '^PASS '
    & $csc2 /nologo /target:exe /platform:x86 "/reference:$xna" /out:Functional.exe Functional.cs
    if ($LASTEXITCODE) {throw 'Cannot compile functional tests'}
    & .\Functional.exe $build $game | Set-Content -Encoding utf8 -LiteralPath .\functional.txt
    if ($LASTEXITCODE) {throw 'Functional check failed'}
    Get-Content .\functional.txt -Encoding utf8 | Select-Object -Last 10
    & $csc2 /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /out:PromptSize.exe PromptSize.cs
    if ($LASTEXITCODE) {throw 'Cannot compile font tests'}
    & .\PromptSize.exe | Set-Content -Encoding utf8 -LiteralPath .\font-check.txt
    if ($LASTEXITCODE) {throw 'Label check failed'}
    Get-Content .\font-check.txt -Encoding utf8 | Select-Object -Last 1
} finally {
    Pop-Location
}


