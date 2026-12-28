$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$game=(Resolve-Path "$root\..").Path
$qa=Join-Path $PSScriptRoot 'qa'
New-Item $qa -ItemType Directory -Force | Out-Null
$env:TMP=$env:TEMP=$env:TMPDIR=$qa
foreach ($f in 'Magicka.exe','JigLibX.dll','PolygonHead.dll','XNAnimation.dll') {Copy-Item "$game\$f" "$qa\$f" -Force}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$refs=@("$qa\Magicka.exe","$qa\JigLibX.dll","$qa\PolygonHead.dll","$qa\XNAnimation.dll",
    "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll",
    "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll",
    (Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'),'System.Drawing.dll')
$flags=@('/nologo','/platform:x86','/define:R7_NATIVE_RENDER_PROBE')
foreach ($ref in $refs) {$flags+=('/reference:'+$ref)}
$source=@(Get-ChildItem "$root\src\*.cs" | Where-Object Name -ne 'RuntimeHooks.cs' | ForEach-Object {$_.FullName})
$source+="$PSScriptRoot\b\src\RuntimeHooks.cs"
& $compiler @flags /target:library "/out:$qa\MagickaFirstPerson.dll" @source
if ($LASTEXITCODE -ne 0) {throw 'compile failed'}
$baseline=@($source|Where-Object { $_ -notlike '*RuntimeHooks.cs' })
$baseline+="$PSScriptRoot\a\src\RuntimeHooks.cs"
& $compiler @flags /target:exe "/out:$qa\Before.exe" @baseline "$PSScriptRoot\Speaker.Tests.cs"
if ($LASTEXITCODE -ne 0) {throw 'baseline build failed'}
& "$qa\Before.exe" baseline
if ($LASTEXITCODE -ne 0) {throw 'baseline replay failed'}
foreach ($test in @("$root\research\input_fix\CutsceneOwnership.Tests.cs","$PSScriptRoot\Speaker.Tests.cs")) {
    if (!(Test-Path $test)) {continue}
    $name=[IO.Path]::GetFileNameWithoutExtension($test)
    $exe="$qa\$name.exe"
    & $compiler @flags /target:exe "/out:$exe" @source $test
    if ($LASTEXITCODE -ne 0) {throw "compile $name failed"}
    & $exe
    if ($LASTEXITCODE -ne 0) {throw "$name failed"}
}

