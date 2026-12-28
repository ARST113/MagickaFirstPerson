# Rebuild a copy containing the isolated queue method. No Magicka entry point is called.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-HudCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $card = Get-Content -LiteralPath "$mod\src\ControlCard.cs" -Encoding UTF8 -Raw
    & "$root\ReviewR13i.ps1"
    $fragment = Get-Content -LiteralPath "$root\SpellQueue.inc.cs" -Encoding UTF8 -Raw
    if ($card.Contains("private static void DrawSpellQueue(")) {
        # Test the integrated body. Do not silently run an older local copy.
        $begin = $card.IndexOf('private static readonly System.Reflection.FieldInfo QueueAtlasField')
        $end = $card.IndexOf('queuePrevious = packed;', $begin)
        $end = $card.IndexOf('}', $end)
        if ($begin -lt 0 -or $end -le $begin) { throw 'Cannot isolate the integrated queue method' }
        $fragment = $card.Substring($begin,$end-$begin+1)
    }
    if (-not $card.Contains("private static void DrawSpellQueue(")) {
        $at = $card.LastIndexOf("    }")
        if ($at -lt 0) { throw 'Missing ControlCard class terminator' }
        $card = $card.Insert($at, [Environment]::NewLine + $fragment + [Environment]::NewLine)
        if (-not $card.Contains("CombatHud.Draw(device, sprites, avatar);")) { throw 'Missing CombatHud call' }
        $card = $card.Replace('CombatHud.Draw(device, sprites, avatar);',
            '{ CombatHud.Draw(device, sprites, avatar); DrawSpellQueue(device, sprites, avatar); }')
    }
    $runtime = "$work\ControlCard.cs"
    Set-Content -LiteralPath $runtime -Value $card -Encoding UTF8
    $source = "$game\Magicka.exe.before_firstperson_v11042"
    if (-not (Test-Path -LiteralPath $source)) { $source = "$game\Magicka.exe" }
    $compiler2 = "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $gac = "$env:WINDIR\assembly\GAC_32"
    $xna = "$gac\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame = "$gac\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $systemCore = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    if (-not (Test-Path -LiteralPath $systemCore)) { $systemCore = "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\System.Core.dll" }
    $sources = @(Get-ChildItem -LiteralPath "$mod\src" -File -Filter '*.cs' |
        Where-Object { $_.Name -ne 'ControlCard.cs' } | Select-Object -ExpandProperty FullName)
    $sources += $runtime
    $dll = "$work\MagickaFirstPerson.dll"
    $runtimeArgs = @('/nologo','/target:library','/platform:x86','/define:R7_NATIVE_RENDER_PROBE',
        "/out:$dll", "/reference:$source", "/reference:$game\PolygonHead.dll",
        "/reference:$game\JigLibX.dll", "/reference:$game\XNAnimation.dll",
        "/reference:$xna","/reference:$xnaGame","/reference:$systemCore",'/reference:System.Drawing.dll')
    & $compiler2 @runtimeArgs @sources
    Assert-HudCommand 'CLR2 runtime'
    Write-Output 'OK - CLR2 x86 full runtime'
    # Swap only the device-facing and avatar types for non-rendering fixtures.
    $f = $fragment.Replace('Magicka.GameLogic.UI.IconRenderer', 'Icons').Replace('Magicka.GameLogic.Entities.Avatar', 'AvatarSample').Replace('Magicka.GameLogic.Player', 'PlayerSample').Replace('Texture2D', 'Texture').Replace('SpriteBatch', 'Batch').Replace('GraphicsDevice device', 'Device device')
    $head = 'using System; using Microsoft.Xna.Framework; using Microsoft.Xna.Framework.Graphics; namespace SpellHudTest { static partial class ControlCard {'
    Set-Content -LiteralPath "$work\Fragments.cs" -Encoding UTF8 -Value ($head + [Environment]::NewLine + $f + '}}')
    & $compiler2 /target:exe /nologo /platform:x86 "/reference:$source" "/reference:$xna" "/reference:$xnaGame" "/out:$work\SpellHud.Tests.exe" "$root\SpellHud.Tests.cs" "$work\Fragments.cs"
    Assert-HudCommand 'Queue probe compile'
    $sample = Get-Content -LiteralPath "$root\..\r13_run\live-28248\hudQueued-state.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    $elements = @($sample.player.spell_queue | Select-Object -ExpandProperty element)
    & "$work\SpellHud.Tests.exe" $source @elements
    Assert-HudCommand 'Queue probe'
    $compiler4 = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    & $compiler4 /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /main:AtlasProbe "/out:$work\AtlasProbe.exe" "$root\AtlasProbe.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs"
    Assert-HudCommand 'Atlas probe compile'
    Set-Content -LiteralPath "$work\AtlasProbe.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    & "$work\AtlasProbe.exe" "$game\Content\UI\Hud\hud.xnb"
    Assert-HudCommand 'Atlas probe'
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
