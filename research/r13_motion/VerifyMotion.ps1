# Rebuild the isolated candidate from the diff. No Magicka entry point is called.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-MotionCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    New-Item -ItemType Directory -Path "$work\src" | Out-Null
    Copy-Item -LiteralPath "$mod\src\RuntimeHooks.cs" -Destination "$work\src"
    $runtime = "$work\src\RuntimeHooks.cs"
    if ((Get-Content -LiteralPath $runtime -Encoding UTF8 -Raw) -notmatch '(?s)void StopMovement\(Avatar avatar\).{0,700}if \(avatar\.IsInAEvent\)') {
        & git -C $work apply --check "$root\avatar-move.diff"
        Assert-MotionCommand 'git apply --check'
        & git -C $work apply "$root\avatar-move.diff"
        Assert-MotionCommand 'git apply'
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
    Assert-MotionCommand 'CLR2 runtime'
    Write-Output 'OK - CLR2 x86 full runtime'
    $candidate = Get-Content -LiteralPath $runtime -Encoding UTF8 -Raw
    $start = $candidate.IndexOf("private static void StopMovement(Avatar avatar)")
    $end = $candidate.IndexOf("// Original HUD caches",$start)
    if ($start -lt 0 -or $end -lt 0) { throw 'StopMovement not found' }
    $snippet = $candidate.Substring($start,$end-$start)
    $legacy = $snippet -replace '(?s)if \(avatar\.IsInAEvent\)\s*\{\s*sAuthorityBody = null;\s*return;\s*\}', ''
    if ($legacy -eq $snippet) { throw 'Event guard not found in StopMovement' }
    $legacy = $legacy.Replace("void StopMovement(","void BeforeFix(")
    $head = 'using System; using Microsoft.Xna.Framework; using System.Reflection; using Magicka.GameLogic.Entities; static partial class MotionTests {'
    Set-Content -LiteralPath "$work\Stop.cs" -Encoding UTF8 -Value ($head + $snippet + $legacy + '}')
    & $compiler2 /target:exe /nologo /platform:x86 "/reference:$xna" "/out:$work\Motion.Tests.exe" "$root\Motion.Tests.cs" "$work\Stop.cs"
    Assert-MotionCommand 'Motion compile'
    & "$work\Motion.Tests.exe"
    Assert-MotionCommand 'Motion regression'
    & $compiler2 /target:exe /nologo /platform:x86 "/out:$work\WizardCapsule.exe" "$root\WizardCapsule.cs"
    Assert-MotionCommand 'Read-only metadata check compile'
    & "$work\WizardCapsule.exe" "$game\Content\Data\Characters\Wizard.xnb"
    Assert-MotionCommand 'Read-only metadata check'
    & $compiler2 /target:exe /nologo /platform:x86 /unsafe "/out:$work\CartContact.exe" "/reference:$game\JigLibX.dll" "/reference:$xna" "$root\CartContact.cs"
    Assert-MotionCommand 'Cart probe compile'
    Copy-Item -LiteralPath "$game\JigLibX.dll" -Destination $work
    $frames = @()
    foreach ($frame in @('forestGang','forestGang2','millPath','checkFloor','cartTrouble')) {
        $state = Get-Content -LiteralPath "$root\..\r13_run\live-11256\$frame-state.json" -Raw -Encoding UTF8 | ConvertFrom-Json
        $pos = $state.player.position
        $velocity = $state.player.body.velocity
        $frames += $frame
        foreach ($v in @($pos.x,$pos.y,$pos.z,$velocity.x,$velocity.y,$velocity.z)) {
            $frames += ([double]$v).ToString('R',[CultureInfo]::InvariantCulture)
        }
    }
    & "$work\CartContact.exe" "$root\..\r8_native_collision_all\collider_obj_y_up\DD89CB4B3B172AAD_md_s1.obj" @frames
    Assert-MotionCommand 'Cart probe'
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
