# Rebuild the isolated candidate from the diff. No Magicka entry point is called.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-AimCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    New-Item -ItemType Directory -Path "$work\src","$work\tools" | Out-Null
    Copy-Item -LiteralPath "$mod\src\RuntimeHooks.cs" -Destination "$work\src"
    Copy-Item -LiteralPath "$mod\tools\PatchMagicka.cs" -Destination "$work\tools"
    $runtime = "$work\src\RuntimeHooks.cs"
    $patcher = "$work\tools\PatchMagicka.cs"
    if (-not (Select-String -Quiet -SimpleMatch 'static void AimSpacePistol(' -LiteralPath $runtime)) {
        & git -C $work apply --check "$root\vertical-aim.diff"
        Assert-AimCommand 'git apply --check'
        & git -C $work apply "$root\vertical-aim.diff"
        Assert-AimCommand 'git apply'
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
        Where-Object { $_.Name -ne 'RuntimeHooks.cs' } | Select-Object -ExpandProperty FullName)
    $sources += $runtime
    $dll = "$work\MagickaFirstPerson.dll"
    $runtimeArgs = @('/nologo','/target:library','/platform:x86','/define:R7_NATIVE_RENDER_PROBE',
        "/out:$dll", "/reference:$source", "/reference:$game\PolygonHead.dll",
        "/reference:$game\JigLibX.dll", "/reference:$game\XNAnimation.dll",
        "/reference:$xna","/reference:$xnaGame","/reference:$systemCore",'/reference:System.Drawing.dll')
    & $compiler2 @runtimeArgs @sources
    Assert-AimCommand 'CLR2 runtime'
    Copy-Item -LiteralPath "$mod\tools\Mono.Cecil.dll","$mod\tools\Mono.Cecil.Rocks.dll" -Destination $work
    & $compiler4 /nologo /target:exe /platform:x86 "/out:$work\PatchMagicka.exe" "/reference:$work\Mono.Cecil.dll" "/reference:$work\Mono.Cecil.Rocks.dll" $patcher
    Assert-AimCommand 'Cecil patcher'
    & "$work\PatchMagicka.exe" $source $dll "$work\candidate.exe"
    Assert-AimCommand 'Offline apply'
    & $compiler2 /target:exe /nologo /platform:x86 "/out:$work\AimJit.exe" "$root\AimJit.cs"
    Assert-AimCommand 'JIT test compile'
    & "$work\AimJit.exe" "$work\candidate.exe" $game
    Assert-AimCommand 'JIT'
    $code = Get-Content -LiteralPath $runtime -Encoding UTF8 -Raw
    $start = $code.IndexOf('internal static class AimMath')
    $end = $code.IndexOf('private static bool sVerticalAim')
    if ($start -lt 0 -or $end -le $start) { throw 'AimMath not found' }
    Set-Content -LiteralPath "$work\AimMath.cs" -Encoding UTF8 -Value ('using System; using Microsoft.Xna.Framework; ' + $code.Substring($start,$end-$start))
    & $compiler2 /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\AimChecks.exe" "$root\AimMath.Tests.cs" "$work\AimMath.cs"
    Assert-AimCommand 'Aim math compile'
    & "$work\AimChecks.exe"
    Assert-AimCommand 'Aim math'
    & $compiler2 /nologo /target:exe /platform:x86 "/out:$work\InputChecks.exe" "$mod\src\FpsButtons.cs" "$root\..\r12_input\Interaction.Tests.cs"
    Assert-AimCommand 'Input compile'
    & "$work\InputChecks.exe"
    Assert-AimCommand 'Input'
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
