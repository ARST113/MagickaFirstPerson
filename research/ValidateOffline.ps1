[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$StageDir, [string]$GameDir)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\tools\FirstPersonMod.Infrastructure.ps1')
Initialize-ModTempDirectory
$validationLock = Enter-ModBuildLock
try {
    $mod=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
    $game=if ($GameDir) { (Resolve-Path -LiteralPath $GameDir).Path } else { [IO.Path]::GetFullPath((Join-Path $mod '..')) }
    $stage=[IO.Path]::GetFullPath($StageDir)
    $qa=Join-Path $stage 'qa'
    New-Item -ItemType Directory -Force -Path $qa | Out-Null
    $csc2=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
    $csc4=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $xna=Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
    $xnaGame=Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll'
    function Check-Exit([string]$step) { if ($LASTEXITCODE -ne 0) { throw "$step failed: $LASTEXITCODE" } }
    function Compile-Run([string]$name,[string[]]$sources,[string[]]$refs=@()) {
        $exe=Join-Path $qa ($name+'.exe')
        $options=@('/nologo','/platform:x86',"/out:$exe")
        foreach($ref in $refs) { $options+=('/reference:'+$ref) }
        & $csc2 @options @sources
        Check-Exit ($name+' compile')
        & $exe
        Check-Exit $name
    }
    # Copy dependencies for test executables only. No game entry point is invoked.
    foreach($file in @('Magicka.exe','PolygonHead.dll','JigLibX.dll')) {
        Copy-Item -LiteralPath (Join-Path $game $file) -Destination $qa -Force
    }
    Copy-Item -LiteralPath (Join-Path $mod 'tools\Mono.Cecil.dll') -Destination $qa -Force
    Compile-Run 'InputPolicy.Tests' @((Join-Path $mod 'src\RelativeMouseInput.cs'),(Join-Path $PSScriptRoot 'input_fix\InputPolicy.Tests.cs'))
    Compile-Run 'FpsButtons.Tests' @((Join-Path $mod 'src\FpsButtons.cs'),(Join-Path $PSScriptRoot 'r11_controls\FpsButtons.Tests.cs'))
    Compile-Run 'Interaction.Tests' @((Join-Path $mod 'src\FpsButtons.cs'),(Join-Path $PSScriptRoot 'r12_input\Interaction.Tests.cs'))
    Compile-Run 'SpellDial.Tests' @((Join-Path $mod 'src\SpellDial.cs'),(Join-Path $mod 'src\FpsButtons.cs'),(Join-Path $PSScriptRoot 'r15_input\SpellDial.Tests.cs'))
    Compile-Run 'SpellSlots.Tests' @((Join-Path $mod 'src\SpellSlots.cs'),(Join-Path $PSScriptRoot 'r15_slots\SpellSlots.Tests.cs'))
    Compile-Run 'FavoriteTests' @((Join-Path $mod 'src\SpellPreset.cs'),(Join-Path $mod 'src\FavoriteKeys.cs'),(Join-Path $PSScriptRoot 'r15_steel\FavoriteTests.cs'))
    Compile-Run 'V3Hint.Tests' @((Join-Path $mod 'src\SpellPreset.cs'),(Join-Path $mod 'src\V3HintKeys.cs'),(Join-Path $PSScriptRoot 'r20_controls\V3Hint.Tests.cs'))
    Compile-Run 'SpellChain.Tests' @((Join-Path $mod 'src\SpellPreset.cs'),(Join-Path $mod 'src\SpellSlots.cs'),(Join-Path $mod 'src\V3HintKeys.cs'),(Join-Path $mod 'src\SpellChain.cs'),(Join-Path $PSScriptRoot 'r29_chain\SpellChain.Tests.cs'))
    Compile-Run 'SwordStroke.Tests' @((Join-Path $mod 'src\SwordStroke.cs'),(Join-Path $PSScriptRoot 'r12_sword\SwordStroke.Tests.cs')) @($xna)
    $gloves=@((Join-Path $mod 'src\ClosedGrip.cs'),(Join-Path $mod 'src\NativeFirstPersonAnimation.cs'))
    Compile-Run 'Grip.Tests' ($gloves+@((Join-Path $PSScriptRoot 'r25_grip\Grip.Tests.cs'))) @($xna)
    Compile-Run 'OpenHands.Tests' ($gloves+@((Join-Path $mod 'src\RobeSleeve.cs'),(Join-Path $PSScriptRoot 'r29_chain\OpenHands.Tests.cs'))) @($xna,'System.Drawing.dll')
    Compile-Run 'Viewmodel.Tests' ($gloves+@((Join-Path $mod 'src\RobeSleeve.cs'),(Join-Path $mod 'src\SwordStroke.cs'),(Join-Path $mod 'src\SwordSweep.cs'),(Join-Path $PSScriptRoot 'r26_blade\Viewmodel.Tests.cs'))) @($xna)
    & $csc4 /nologo /platform:x86 ("/out:"+(Join-Path $qa 'SpaceJumpLanding.Tests.exe')) (Join-Path $mod 'src\SpaceJumpBridge.cs') (Join-Path $mod 'src\FirstPersonJumpState.cs') (Join-Path $PSScriptRoot 'input_fix\SpaceJumpLanding.Tests.cs')
    Check-Exit 'SpaceJumpLanding regression compile'
    & (Join-Path $qa 'SpaceJumpLanding.Tests.exe')
    Check-Exit 'SpaceJumpLanding regression'
    Compile-Run 'GeometryLifecycle.Tests' @((Join-Path $mod 'src\RenderResourceSlot.cs'),(Join-Path $PSScriptRoot 'runtime_mesh\GeometryLifecycle.Tests.cs'))
    Compile-Run 'OwnershipAndSource.Tests' @((Join-Path $mod 'src\LocomotionOwnership.cs'),(Join-Path $mod 'src\SceneEnclosureSource.cs'),(Join-Path $PSScriptRoot 'input_fix\OwnershipAndSource.Tests.cs'))
    Compile-Run 'VertexLayout.Tests' @((Join-Path $mod 'src\VertexLayout.cs'),(Join-Path $PSScriptRoot 'runtime_mesh\VertexLayout.Tests.cs')) @($xna)
    $references=@($xna,$xnaGame,(Join-Path $game 'Magicka.exe'),(Join-Path $game 'PolygonHead.dll'),(Join-Path $game 'JigLibX.dll'),(Join-Path $game 'XNAnimation.dll'))
    # Match the CLR2 + .NET 3.5 reference used by build.ps1 for SemanticBridge.
    $core = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    if (!(Test-Path -LiteralPath $core)) { $core = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\System.Core.dll' }
    $references += $core
    $references += 'System.Drawing.dll'
    $runtimeSources=@(Get-ChildItem -LiteralPath (Join-Path $mod 'src') -Filter '*.cs' -File | ForEach-Object {$_.FullName})
    Compile-Run 'SkyBackground.Tests' ($runtimeSources+@((Join-Path $PSScriptRoot 'runtime_mesh\SkyBackground.Tests.cs'))) $references
    Compile-Run 'HintPlacement.Tests' ($runtimeSources+@((Join-Path $PSScriptRoot 'runtime_mesh\HintPlacement.Tests.cs'))) $references
    Compile-Run 'ArmMaterial.Tests' ($runtimeSources+@((Join-Path $PSScriptRoot 'r12_sword\ArmMaterial.Tests.cs'))) $references
    Compile-Run 'CastleReturn.Tests' ($runtimeSources+@((Join-Path $PSScriptRoot 'r12_sword\CastleReturn.Tests.cs'))) $references
    Compile-Run 'ReleaseCommand.Tests' ($runtimeSources+@((Join-Path $PSScriptRoot 'input_fix\ReleaseCommand.Tests.cs'))) $references
    Compile-Run 'CutsceneOwnership.Tests' ($runtimeSources+@((Join-Path $PSScriptRoot 'input_fix\CutsceneOwnership.Tests.cs'))) $references
    Compile-Run 'CoopView.Tests' ($runtimeSources+@((Join-Path $PSScriptRoot 'r26_coop\CoopView.Tests.cs'))) $references
    Compile-Run 'CameraModes.Tests' ($runtimeSources+@((Join-Path $PSScriptRoot 'r27_camera\CameraModes.Tests.cs'))) $references
    foreach($tool in @(@('VerifyInputIL','input_fix\VerifyInputIL.cs'),@('VerifyGeometryHook','runtime_mesh\VerifyGeometryHook.cs'),@('VerifyMouseOwnership','input_fix\VerifyMouseOwnership.cs'))) {
        & $csc4 /nologo /platform:x86 ("/out:"+(Join-Path $qa ($tool[0]+'.exe'))) ("/reference:"+(Join-Path $mod 'tools\Mono.Cecil.dll')) /reference:System.Core.dll (Join-Path $PSScriptRoot $tool[1])
        Check-Exit ($tool[0]+' compile')
    }
    $stagedExe=Join-Path $stage 'Magicka.FPS.staged.exe'
    $stagedEngine=Join-Path $stage 'PolygonHead.FPS.staged.dll'
    if (!(Test-Path -LiteralPath $stagedExe)) {
        & (Join-Path $stage 'PatchMagicka.exe') (Join-Path $game 'Magicka.exe') (Join-Path $stage 'MagickaFirstPerson.dll') $stagedExe
        Check-Exit 'PatchMagicka'
    }
    . (Join-Path $PSScriptRoot 'r7_memory\PeLaa.Core.ps1')
    $pe = Read-Pe32Clr -Path $stagedExe
    if (!$pe.LargeAddressAware -or $pe.Checksum -ne (Measure-PeChecksum -Bytes $pe.Bytes -ChecksumOffset $pe.ChecksumOffset)) {
        throw 'Staged EXE lacks LAA or has a bad PE checksum. Rebuild in a fresh OutputDir.'
    }
    Write-Output 'STAGED_LAA_CHECKSUM_PASS'
    if (!(Test-Path -LiteralPath $stagedEngine)) {
        & (Join-Path $stage 'PatchPolygonHead.exe') (Join-Path $game 'PolygonHead.dll') (Join-Path $stage 'MagickaFirstPerson.dll') $stagedEngine
        Check-Exit 'PatchPolygonHead'
    }
    & (Join-Path $qa 'VerifyInputIL.exe') (Join-Path $game 'Magicka.exe') $stagedExe
    Check-Exit 'VerifyInputIL'
    & (Join-Path $qa 'VerifyGeometryHook.exe') $stagedExe
    Check-Exit 'VerifyGeometryHook'
    & (Join-Path $qa 'VerifyMouseOwnership.exe') (Join-Path $stage 'MagickaFirstPerson.dll')
    Check-Exit 'VerifyMouseOwnership'
    & $csc2 /nologo /platform:x86 ("/out:"+(Join-Path $qa 'JitGeometryHook.exe')) (Join-Path $PSScriptRoot 'runtime_mesh\JitGeometryHook.cs')
    Check-Exit 'JIT verifier compile'
    & (Join-Path $qa 'JitGeometryHook.exe') $stagedExe $game
    Check-Exit 'JIT geometry hooks'
    Write-Output 'OFFLINE_CHECKS_PASSED; game was not started'
} finally {
    Exit-ModBuildLock -Lock $validationLock
}
