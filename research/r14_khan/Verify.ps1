$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$game=(Resolve-Path "$root\..").Path
$qa=Join-Path $PSScriptRoot 'qa'
New-Item "$qa/src" -ItemType Directory -Force | Out-Null
$env:TMP=$env:TEMP=$env:TMPDIR=$qa
Copy-Item "$PSScriptRoot/Before.cs" "$qa/src/RuntimeHooks.cs" -Force
Push-Location $qa
try {
    git apply --no-index --check ../Khan.diff
    if ($LASTEXITCODE -ne 0) {throw 'diff check'}
    git apply --no-index ../Khan.diff
    if ($LASTEXITCODE -ne 0) {throw 'diff apply'}
} finally {Pop-Location}
foreach ($f in 'Magicka.exe','JigLibX.dll','PolygonHead.dll','XNAnimation.dll') {Copy-Item "$game\$f" "$qa\$f" -Force}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$refs=@("$qa\Magicka.exe","$qa\JigLibX.dll","$qa\PolygonHead.dll","$qa\XNAnimation.dll",
    "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll",
    "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll",
    (Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'),'System.Drawing.dll')
$flags=@('/nologo','/platform:x86','/define:R7_NATIVE_RENDER_PROBE')
foreach ($ref in $refs) {$flags+=('/reference:'+$ref)}
$source=@(Get-ChildItem "$root\src\*.cs" | Where-Object Name -ne 'RuntimeHooks.cs' | ForEach-Object {$_.FullName})
$source+="$qa\src\RuntimeHooks.cs"
& $compiler @flags /target:exe "/out:$qa\Khan.Tests.exe" @source "$PSScriptRoot\Khan.Tests.cs"
if ($LASTEXITCODE -ne 0) {throw 'compile failed'}
$py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
& $py -B "$PSScriptRoot/geometry.py" prepare 
if ($LASTEXITCODE -ne 0) {throw 'prepare'}
& "$qa/Khan.Tests.exe" "$PSScriptRoot"
if ($LASTEXITCODE -ne 0) {throw 'native check'}
& $py -B "$PSScriptRoot/geometry.py" check
if ($LASTEXITCODE -ne 0) {throw 'geometry'}

