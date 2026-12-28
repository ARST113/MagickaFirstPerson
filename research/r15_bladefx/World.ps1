$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$game=(Resolve-Path "$root\..").Path
$qa=$PSScriptRoot
$env:TMP=$env:TEMP=$env:TMPDIR=$qa
$py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
& $py -B "$qa/Make.py"
if ($LASTEXITCODE) {throw "Blade.diff"}
& $py -B "$qa/World.py"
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
$source=@(Get-ChildItem "$qa\..\r13_run\R15s-sources\*.cs" | Where-Object { $_.Name -notlike 'Patch*.cs' -and $_.Name -notin 'NativeStaffTrial.cs', 'NativeHandsCandidate.cs', 'RuntimeHooks.cs' } | ForEach-Object {$_.FullName})
$source+="$qa\FirstPersonMod\src\NativeStaffTrial.cs","$qa\FirstPersonMod\src\NativeHandsCandidate.cs","$qa\FirstPersonMod\src\RuntimeHooks.cs"

Push-Location $qa
try {
 Copy-Item "$root/tools/cecil/lib/net40/Mono.Cecil.dll","$root/tools/cecil/lib/net40/Mono.Cecil.Rocks.dll" $qa -Force
 & $compiler @flags /target:library /out:MagickaFirstPerson.dll @source
 if($LASTEXITCODE){throw 'runtime compile'}
 $csc4="$env:WINDIR/Microsoft.NET/Framework/v4.0.30319/csc.exe"
 & $csc4 /nologo /target:exe /platform:x86 /reference:Mono.Cecil.dll /reference:Mono.Cecil.Rocks.dll /out:patch.exe "$qa\FirstPersonMod\tools\PatchMagicka.cs"
 if($LASTEXITCODE){throw 'compile patcher'}
 $bin="test-$([Guid]::NewGuid().ToString('N').Substring(0,8)).bin"
 & ./patch.exe "$qa/Magicka.exe" "$qa/MagickaFirstPerson.dll" "$qa/$bin" | Select-String 'error|exception|hooks|Updated' | Select-Object -Last 4
 if($LASTEXITCODE){throw 'patcher failed'}
 "PASS $bin"
} finally {Pop-Location}
