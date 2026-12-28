# Rebuild the isolated candidate from the diff. No Magicka entry point is called.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-RideCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    New-Item -ItemType Directory -Path "$work\src" | Out-Null
    Copy-Item -LiteralPath "$mod\src\RuntimeHooks.cs" -Destination "$work\src"
    $runtime = "$work\src\RuntimeHooks.cs"
    if ((Get-Content -LiteralPath $runtime -Encoding UTF8 -Raw) -notmatch 'avatar\.UpdatePadDirection\(stick, inverted\)') {
        & git -C $work apply --check "$root\goblin-ride.diff"
        Assert-RideCommand 'git apply --check'
        & git -C $work apply "$root\goblin-ride.diff"
        Assert-RideCommand 'git apply'
    }
    $source = "$game\Magicka.exe.before_firstperson_v11042"
    if (-not (Test-Path -LiteralPath $source)) { $source = "$game\Magicka.exe" }
    $compiler2 = "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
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
    Assert-RideCommand 'CLR2 runtime'
    Write-Output 'OK - CLR2 x86 full runtime'
    $candidate = Get-Content -LiteralPath $runtime -Encoding UTF8 -Raw
    & git -C $work apply -R "$root\goblin-ride.diff"
    Assert-RideCommand 'git apply -R on disposable copy'
    $legacy = Get-Content -LiteralPath $runtime -Encoding UTF8 -Raw
    function Read-RideFragment([string]$text,[string]$first,[string]$last) {
        $start = $text.IndexOf($first)
        if ($start -lt 0) { throw "Missing $first" }
        $stop = $text.IndexOf($last,$start)
        if ($stop -le $start) { throw "Missing $last" }
        return $text.Substring($start,$stop-$start)
    }
    $new = Read-RideFragment $candidate 'public static void NativeMouseDirection(' 'public static void NativeMouseMove('
    $old = Read-RideFragment $legacy 'public static void NativeMouseDirection(' 'public static void NativeMouseMove('
    $ownership = Read-RideFragment $candidate 'private static bool NativeOwnsLocomotion(' 'private static void StopMovement('
    $av = Get-Content -LiteralPath "$root\..\Avatar.decompiled.cs" -Encoding UTF8 -Raw
    $body = Get-Content -LiteralPath "$root\..\CharacterBody.decompiled.cs" -Encoding UTF8 -Raw
    $direction = Read-RideFragment $av 'public void UpdateMouseDirection(' 'private bool InCharmDirection('
    # Downgrade the two ILSpy C#7 out-variable declarations to equivalent C#2 locals.
    $direction = $direction.Replace('out var oVector','out oVector') -replace '(?m)^(\s*)if \(base\.IsCharmed', '$1Vector3 oVector; if (base.IsCharmed'
    $movement = Read-RideFragment $body 'public Vector3 Movement' 'public Vector3 Direction'
    $header = 'using System; using Microsoft.Xna.Framework; using Microsoft.Xna.Framework.Input; using MagickaFirstPerson; '
    $generated = $header + 'partial class Avatar {' + $direction + '} partial class Body {' + $movement + '} static partial class RideTests {' +
                 $new + $old.Replace('void NativeMouseDirection(', 'void Baseline(') + $ownership + '}'
    Set-Content -LiteralPath "$work\Fragments.cs" -Encoding UTF8 -Value $generated
    & $compiler2 /target:exe /nologo /platform:x86 "/reference:$xna" "/out:$work\Ride.Tests.exe" "$root\Ride.Tests.cs" "$work\Fragments.cs" "$mod\src\LocomotionOwnership.cs"
    Assert-RideCommand 'Rider test compile'
    $frames = @()
    foreach ($path in @('live-27336\clearBridgeF', 'live-11256\banditClearing', 'live-11256\forestGate', 'live-11256\tryHealBoat')) {
        $state = Get-Content -LiteralPath "$root\..\r13_run\$path-state.json" -Raw -Encoding UTF8 | ConvertFrom-Json
        $move = $state.player.body.movement
        $velocity = $state.player.body.velocity
        $frames += $path
        foreach ($v in @($state.camera.yaw,$move.x,$move.z,$velocity.x,$velocity.z)) {
            $frames += ([double]$v).ToString('R',[CultureInfo]::InvariantCulture)
        }
    }
    & "$work\Ride.Tests.exe" @frames
    Assert-RideCommand 'Rider regression'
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
