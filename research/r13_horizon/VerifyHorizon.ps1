# Rebuild the isolated candidate from the diff. No Magicka entry point is called.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-HorizonCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    New-Item -ItemType Directory -Path "$work\src" | Out-Null
    Copy-Item -LiteralPath "$mod\src\SkyBackground.cs" -Destination "$work\src"
    $runtime = "$work\src\SkyBackground.cs"
    if (-not (Select-String -Quiet -SimpleMatch 'float3 farHill =' -LiteralPath $runtime)) {
        & git -C $work apply --check "$root\horizon.diff"
        Assert-HorizonCommand 'git apply --check'
        & git -C $work apply "$root\horizon.diff"
        Assert-HorizonCommand 'git apply'
    }
    $source = "$game\Magicka.exe.before_firstperson_v11042"
    if (-not (Test-Path -LiteralPath $source)) { $source = "$game\Magicka.exe" }
    $compiler2 = "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $compiler4 = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $gac = "$env:WINDIR\assembly\GAC_32"
    $xna = "$gac\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame = "$gac\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $systemCore = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    if (-not (Test-Path -LiteralPath $systemCore)) { $systemCore = "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\System.Core.dll" }
    $sources = @(Get-ChildItem -LiteralPath "$mod\src" -File -Filter '*.cs' |
        Where-Object { $_.Name -ne 'SkyBackground.cs' } | Select-Object -ExpandProperty FullName)
    $sources += $runtime
    $dll = "$work\MagickaFirstPerson.dll"
    $runtimeArgs = @('/nologo','/target:library','/platform:x86','/define:R7_NATIVE_RENDER_PROBE',
        "/out:$dll", "/reference:$source", "/reference:$game\PolygonHead.dll",
        "/reference:$game\JigLibX.dll", "/reference:$game\XNAnimation.dll",
        "/reference:$xna","/reference:$xnaGame","/reference:$systemCore",'/reference:System.Drawing.dll')
    & $compiler2 @runtimeArgs @sources
    Assert-HorizonCommand 'CLR2 runtime'
    $code = Get-Content -LiteralPath $runtime -Encoding UTF8 -Raw
    $shaderStart = $code.IndexOf('internal const string Shader')
    $shaderEnd = $code.IndexOf('private SkyBackground(')
    $methods = $code.IndexOf('internal static bool ShouldDraw(')
    $end = $code.IndexOf('// Injected at Scene.DrawAdditive')
    if ($shaderStart -lt 0 -or $shaderEnd -le $shaderStart -or $methods -lt 0 -or $end -le $methods) {throw 'Expected SkyBackground functions missing'}
    $isolated = 'using Microsoft.Xna.Framework; namespace MagickaFirstPerson { internal static class SkyBackground { ' +
        $code.Substring($shaderStart,$shaderEnd-$shaderStart) + $code.Substring($methods,$end-$methods) + ' } }'
    Set-Content -LiteralPath "$work\Sky.cs" -Encoding UTF8 -Value $isolated
    & $compiler2 /nologo /target:exe /platform:x86 "/reference:$xna" /reference:System.Drawing.dll /main:SkyProbe "/out:$work\SkyProbe.exe" "$root\SkyProbe.cs" "$work\Sky.cs" "$mod\research\runtime_mesh\SkyBackground.Tests.cs"
    Assert-HorizonCommand 'Sky probe compile'
    & "$work\SkyProbe.exe" "$game\Content\Levels\Textures\Sky\SkyCubeClouds_0.xnb" "$mod\research\r13_run\live-11256"
    Assert-HorizonCommand 'Offline sky checks'
}
finally {
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
    $env:TMPDIR = $oldTmpDir
    if (Test-Path -LiteralPath $work -PathType Container) {
        $resolved = (Resolve-Path -LiteralPath $work).ProviderPath
        if ($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
            [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
