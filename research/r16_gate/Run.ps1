$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$game=(Resolve-Path "$root\..").Path
$qa=$PSScriptRoot
$ss="$root\research\r13_run\R15z-sources"
Push-Location -LiteralPath $qa
try {
 $env:TMP=$env:TEMP=$env:TMPDIR=$qa
 $py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
 & $py -B "$qa/Make.py"
 if ($LASTEXITCODE -ne 0) {throw 'diff check'}
 foreach ($f in 'Magicka.exe','JigLibX.dll','PolygonHead.dll','XNAnimation.dll') {
    $suffix=if($f -in 'Magicka.exe','PolygonHead.dll'){'.before_firstperson_v11042'}else{''}
    Copy-Item -LiteralPath "$game/$f$suffix" -Destination "$qa/$f" -Force
 }
 $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
 $refs=@("$qa\Magicka.exe","$qa\JigLibX.dll","$qa\PolygonHead.dll","$qa\XNAnimation.dll",
    "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll",
    "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll",
    "$env:WINDIR\assembly\GAC_MSIL\System.Core\3.5.0.0__b77a5c561934e089\System.Core.dll",'System.Drawing.dll')
 $flags=@('/nologo','/nowarn:0649,0219','/platform:x86','/define:R7_NATIVE_RENDER_PROBE')
 foreach ($ref in $refs) {$flags+=('/reference:'+$ref)}
 $source=@(Get-ChildItem "$ss\*.cs" | Where-Object Name -NotIn 'RuntimeHooks.cs','PatchMagicka.cs','PatchPolygonHead.cs' | ForEach-Object {$_.FullName})
 & $compiler @flags /define:BASELINE /target:exe "/out:$qa\Baseline.Tests.exe" @source "$ss\RuntimeHooks.cs" "$qa\Shot.Tests.cs"
 if ($LASTEXITCODE -ne 0) {throw 'baseline compile failed'}
 & .\Baseline.Tests.exe
 if ($LASTEXITCODE -ne 0) {throw 'baseline failed'}
 & $compiler @flags /target:exe "/out:$qa\Shot.Tests.exe" @source "$qa\FirstPersonMod\src\RuntimeHooks.cs" "$qa\Shot.Tests.cs"
 if ($LASTEXITCODE -ne 0) {throw 'shot compile failed'}
 & .\Shot.Tests.exe
 if ($LASTEXITCODE -ne 0) {throw 'shot check'}
} finally {Pop-Location}

