param([string]$GameDir, [string]$OutputDir, [switch]$BuildLockHeld, [switch]$LightingLab)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools\FirstPersonMod.Infrastructure.ps1')
Initialize-ModTempDirectory
# stage_preview.ps1 holds the same lock and passes this internal switch.
$buildLock = $null
if (-not $BuildLockHeld) { $buildLock = Enter-ModBuildLock }
try {
    if (-not $GameDir) { $GameDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }
    $root = $PSScriptRoot
    $compiler2 = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
    $compiler4 = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $xna = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
    $xnaGame = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll'
    # NamedPipeServerStream lives in the .NET 3.5 System.Core reference assembly.
    # The v2.0 csc still targets CLR2/mscorlib 2.0; never substitute the v4 assembly.
    $systemCoreCandidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'),
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\System.Core.dll')
    )
    $systemCore = $null
    foreach ($candidate in $systemCoreCandidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate -PathType Leaf)) {
            $systemCore = [IO.Path]::GetFullPath($candidate)
            break
        }
    }
    if (-not $systemCore) { throw "Build prerequisite missing: .NET 3.5 System.Core.dll" }
    $gameExe = Join-Path $GameDir 'Magicka.exe'
    $backup = Join-Path $GameDir 'Magicka.exe.before_firstperson_v11042'
    if (Test-Path $backup) { $gameExe = $backup }
    $required = @($compiler2, $compiler4, $xna, $xnaGame, $systemCore, $gameExe, (Join-Path $GameDir 'PolygonHead.dll'), (Join-Path $root 'tools\Mono.Cecil.dll'), (Join-Path $root 'tools\Mono.Cecil.Rocks.dll'), (Join-Path $root 'src\HandsOverlay.cs'))
    foreach ($path in $required) {
        if (-not (Test-Path $path)) { throw "Build prerequisite missing: $path" }
    }
    if (-not $OutputDir) { $OutputDir = Join-Path $root 'dist' }
    $OutputDir = [IO.Path]::GetFullPath($OutputDir)
    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    $patcherDir = if ($PSBoundParameters.ContainsKey('OutputDir')) { $OutputDir } else { Join-Path $root 'tools' }
    $dll = Join-Path $OutputDir 'MagickaFirstPerson.dll'
    $gameCompilerArgs = @('/nologo', '/target:library', '/platform:x86', '/define:R7_NATIVE_RENDER_PROBE', "/out:$dll",
        "/reference:$gameExe",
        "/reference:$(Join-Path $GameDir 'PolygonHead.dll')",
        "/reference:$(Join-Path $GameDir 'JigLibX.dll')",
        "/reference:$(Join-Path $GameDir 'XNAnimation.dll')",
        "/reference:$xna", "/reference:$xnaGame", "/reference:$systemCore", '/reference:System.Drawing.dll',
        (Join-Path $root 'src\ControlCard.cs'),
        (Join-Path $root 'src\CombatHud.cs'),
        (Join-Path $root 'src\RuntimeHooks.cs'),
        (Join-Path $root 'src\CoopView.cs'),
        (Join-Path $root 'src\CameraModes.cs'),
        (Join-Path $root 'src\FpsButtons.cs'),
        (Join-Path $root 'src\V2Control.cs'),
        (Join-Path $root 'src\V3Control.cs'),
        (Join-Path $root 'src\SpellChain.cs'),
        (Join-Path $root 'src\ChainControl.cs'),
        (Join-Path $root 'src\ChainView.cs'),
        (Join-Path $root 'src\V3HintKeys.cs'),
        (Join-Path $root 'src\SpellDial.cs'),
        (Join-Path $root 'src\SpellDialView.cs'),
        (Join-Path $root 'src\SpellSlots.cs'),
        (Join-Path $root 'src\SpellQueueView.cs'),
        (Join-Path $root 'src\SpellPreset.cs'),
        (Join-Path $root 'src\FavoriteKeys.cs'),
        (Join-Path $root 'src\FavoriteRuntime.cs'),
        (Join-Path $root 'src\FavoriteView.cs'),
        (Join-Path $root 'src\SemanticBridge.cs'),
        (Join-Path $root 'src\SemanticSceneCatalog.cs'),
        (Join-Path $root 'src\SemanticProtocol.cs'),
        (Join-Path $root 'src\SpaceJumpBridge.cs'),
        (Join-Path $root 'src\FirstPersonJumpState.cs'),
        (Join-Path $root 'src\RenderResourceSlot.cs'),
        (Join-Path $root 'src\LevelGeometryOverlay.cs'),
        (Join-Path $root 'src\RelativeMouseInput.cs'),
        (Join-Path $root 'src\SceneEnclosureGeometry.cs'),
        (Join-Path $root 'src\SceneEnclosureSource.cs'),
        (Join-Path $root 'src\CastleDungeon.cs'),
        (Join-Path $root 'src\CastleHallWalls.cs'),
        (Join-Path $root 'src\CastleMarsh.cs'),
        (Join-Path $root 'src\StairWall.cs'),
        (Join-Path $root 'src\CastleRuins.cs'),
        (Join-Path $root 'src\LocomotionOwnership.cs'),
        (Join-Path $root 'src\VertexLayout.cs'),
        (Join-Path $root 'src\SkyBackground.cs'),
        (Join-Path $root 'src\HandsOverlay.cs'),
        (Join-Path $root 'src\NativeHandsCandidate.cs'),
        (Join-Path $root 'src\SwordStroke.cs'),
        (Join-Path $root 'src\SwordSweep.cs'),
        (Join-Path $root 'src\ClosedGrip.cs'),
        (Join-Path $root 'src\RobeSleeve.cs'),
        (Join-Path $root 'src\NativeFirstPersonAnimation.cs'),
        (Join-Path $root 'src\NativeArmSubsetTrial.cs'),
        (Join-Path $root 'src\NativeStaffTrial.cs'),
        (Join-Path $root 'src\NativeGeometryProbe.cs'),
        (Join-Path $root 'src\NativePoseDiagnostics.cs'),
        (Join-Path $root 'src\NativeViewmodelAnchor.cs'))
    if ($LightingLab) {
        $gameCompilerArgs += '/define:LIGHTING_LAB'
        $gameCompilerArgs += (Join-Path $root 'tools\LightingLab.cs')
    }
    & $compiler2 @gameCompilerArgs
    if ($LASTEXITCODE -ne 0) { throw "Runtime DLL compile failed: exit $LASTEXITCODE" }
    $patchCompilerArgs = @('/nologo', '/target:exe', '/platform:x86',
        "/out:$(Join-Path $patcherDir 'PatchMagicka.exe')",
        "/reference:$(Join-Path $root 'tools\Mono.Cecil.dll')",
        "/reference:$(Join-Path $root 'tools\Mono.Cecil.Rocks.dll')",
        (Join-Path $root 'tools\PatchMagicka.cs'))
    & $compiler4 @patchCompilerArgs
    if ($LASTEXITCODE -ne 0) { throw "IL patcher compile failed: exit $LASTEXITCODE" }
    $polyCompilerArgs = @('/nologo', '/target:exe', '/platform:x86',
        "/out:$(Join-Path $patcherDir 'PatchPolygonHead.exe')",
        "/reference:$(Join-Path $root 'tools\Mono.Cecil.dll')",
        "/reference:$(Join-Path $root 'tools\Mono.Cecil.Rocks.dll')",
        (Join-Path $root 'tools\PatchPolygonHead.cs'))
    & $compiler4 @polyCompilerArgs
    if ($LASTEXITCODE -ne 0) { throw "Renderer geometry patcher compile failed: exit $LASTEXITCODE" }
    Write-Host "Compiled CLR2/XNA3.1 mod: $dll"
    if ($patcherDir -eq $OutputDir) {
        Copy-Item -LiteralPath (Join-Path $root 'tools\Mono.Cecil.dll') -Destination $OutputDir -Force
        Copy-Item -LiteralPath (Join-Path $root 'tools\Mono.Cecil.Rocks.dll') -Destination $OutputDir -Force
    }
    Write-Host "Compiled offline injector: $(Join-Path $patcherDir 'PatchMagicka.exe')"
    Write-Host "Compiled renderer patcher: $(Join-Path $patcherDir 'PatchPolygonHead.exe')"
    & (Join-Path $root 'rebuild_all\enclosures\StageEnclosures.ps1') -StageDir $OutputDir
} finally {
    Exit-ModBuildLock -Lock $buildLock
}
