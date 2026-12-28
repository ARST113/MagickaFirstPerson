$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$game=(Resolve-Path "$root\..").Path
$qa=$PSScriptRoot
$env:TMP=$env:TEMP=$env:TMPDIR=$qa
$py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
& $py -B "$qa/Make.py"
if ($LASTEXITCODE -ne 0) {throw 'diff check'}
foreach ($f in 'Magicka.exe','JigLibX.dll','PolygonHead.dll','XNAnimation.dll') {
 $suffix=if($f -in 'Magicka.exe','PolygonHead.dll'){'.before_firstperson_v11042'}else{''}
 Copy-Item "$game/$f$suffix" "$qa/$f" -Force
}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$refs=@("$qa\Magicka.exe","$qa\JigLibX.dll","$qa\PolygonHead.dll","$qa\XNAnimation.dll",
    "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll",
    "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll",
    (Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'),'System.Drawing.dll')
$flags=@('/nologo','/nowarn:0649','/platform:x86','/define:R7_NATIVE_RENDER_PROBE')
foreach ($ref in $refs) {$flags+=('/reference:'+$ref)}
$source=@(Get-ChildItem "$qa\..\r13_run\R15s-sources\*.cs" | Where-Object { $_.Name -notlike 'Patch*.cs' -and $_.Name -notin 'NativeStaffTrial.cs', 'NativeHandsCandidate.cs' } | ForEach-Object {$_.FullName})
$source+="$qa\FirstPersonMod\src\NativeStaffTrial.cs","$qa\FirstPersonMod\src\NativeHandsCandidate.cs"
& $compiler @flags /target:exe "/out:$qa\Blade.Tests.exe" @source "$PSScriptRoot\Blade.Tests.cs"
if ($LASTEXITCODE -ne 0) {throw 'compile failed'}

Push-Location $qa
try {
 & ./Blade.Tests.exe
 if ($LASTEXITCODE -ne 0) {throw 'shot check'}
} finally {Pop-Location}


