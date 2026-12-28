$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$mod=(Resolve-Path "$r\..\..").Path
$game=(Resolve-Path "$mod\..").Path
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
$xnaGame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
$csc2="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
$csc4="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$core= @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\System.Core.dll'),
    (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll')
) | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
if (!$core){throw 'Missing System.Core.dll for CLR2'}
$base="$mod\research\r13_run\R14h"
Push-Location -LiteralPath $r
try {
    uv run --offline --no-project python -B "$r\generate.py"
    if ($LASTEXITCODE){throw 'Failed to generate source variants'}
    $files = @(Get-ChildItem "$mod\src\*.cs" -File | Where-Object {$_.Name -ne 'RuntimeHooks.cs'} | ForEach-Object {$_.FullName})
    & $csc2 /nologo /target:library /platform:x86 /define:R7_NATIVE_RENDER_PROBE /out:MagickaFirstPerson.dll "/reference:$game\Magicka.exe.before_firstperson_v11042" "/reference:$game\PolygonHead.dll" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/reference:$xna" "/reference:$xnaGame" "/reference:$core" /reference:System.Drawing.dll CandidateRuntimeHooks.cs @files
    if ($LASTEXITCODE){throw 'Runtime candidate compilation failed'}
    Copy-Item -LiteralPath "$base\Mono.Cecil.dll","$base\Mono.Cecil.Rocks.dll" -Destination $r -Force
    & $csc4 /nologo /target:library /platform:x86 /out:PatchProbe.dll /reference:Mono.Cecil.dll /reference:Mono.Cecil.Rocks.dll CandidatePatchMagicka.cs
    if ($LASTEXITCODE){throw 'Patch harness compilation failed'}
} finally {Pop-Location}

