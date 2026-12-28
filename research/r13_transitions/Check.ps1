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
$compiler4=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $compiler4 /nologo /target:exe /platform:x86 "/reference:$qa\Mono.Cecil.dll" "/reference:$qa\Mono.Cecil.Rocks.dll" "/out:$qa\PatchMagicka.exe" "$PSScriptRoot\b\tools\PatchMagicka.cs"
if ($LASTEXITCODE -ne 0) {throw 'injector compile failed'}
$patched=Join-Path $qa ('village-'+(Get-Date -Format 'HHmmss')+'.exe')
& "$qa\PatchMagicka.exe" "$qa\Magicka.exe" "$qa\MagickaFirstPerson.dll" $patched
if ($LASTEXITCODE -ne 0) {throw 'injector failed'}
$replay=Join-Path $qa 'replay'
New-Item $replay -ItemType Directory -Force | Out-Null
Copy-Item $patched "$replay\Magicka.exe" -Force
Copy-Item "$game\steam_api.dll","$game\SteamWrapper.dll","$game\XInputHelper.dll" $replay -Force
foreach ($f in 'JigLibX.dll','PolygonHead.dll','XNAnimation.dll','MagickaFirstPerson.dll') {Copy-Item "$qa\$f" "$replay\$f" -Force}
$opts=$flags | ForEach-Object {$_.Replace("$qa\","$replay\")}
& $compiler @opts /target:exe "/reference:$replay\MagickaFirstPerson.dll" "/out:$replay\Village.Tests.exe" "$PSScriptRoot\Village.Tests.cs"
if ($LASTEXITCODE -ne 0) {throw 'test compile failed'}
Push-Location $replay
try {
    & ./Village.Tests.exe
    if ($LASTEXITCODE -ne 0) {throw 'replay failed'}
} finally {Pop-Location}


