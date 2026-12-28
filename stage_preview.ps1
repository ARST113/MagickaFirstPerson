# Build + patch + stage an isolated preview copy. Never touches the original game files.
# Usage: .\stage_preview.ps1 -Name geometry_preview_20261108_r4 [-Enclosures <dir with .bin + enclosures.index>] [-FixSharedRefs]
# FixSharedRefs is opt-in: the default staged game retains its original content reference-count semantics.
param([Parameter(Mandatory=$true)][string]$Name, [string]$Enclosures, [switch]$FixSharedRefs)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools\FirstPersonMod.Infrastructure.ps1')
Initialize-ModTempDirectory
$stageLock = Enter-ModBuildLock
try {
    $m = $PSScriptRoot
    $g = (Resolve-Path (Join-Path $m '..')).Path
    $out = Join-Path $m "dist\$Name"
    # Reserve the output atomically. New-Item without -Force fails if another
    # creator won the race; there is no check-then-create window.
    try {
        New-Item -ItemType Directory -Path $out -ErrorAction Stop | Out-Null
    } catch {
        throw "Stage output already exists or cannot be reserved atomically: $out. $($_.Exception.Message)"
    }
    if (-not $Enclosures) { $Enclosures = Join-Path $m 'rebuild_all\enclosures\generated' }
    $origExe = (Get-FileHash "$g\Magicka.exe").Hash
    $origPoly = (Get-FileHash "$g\PolygonHead.dll").Hash
    & "$m\build.ps1" -OutputDir $out -BuildLockHeld
    Push-Location $out
    try {
        & .\PatchMagicka.exe "$g\Magicka.exe" "$out\MagickaFirstPerson.dll" "$out\Magicka.FPS.staged.exe"
        if ($LASTEXITCODE -ne 0) { throw 'PatchMagicka failed' }
        & .\PatchPolygonHead.exe "$g\PolygonHead.dll" "$out\MagickaFirstPerson.dll" "$out\PolygonHead.FPS.staged.dll"
        if ($LASTEXITCODE -ne 0) { throw 'PatchPolygonHead failed' }
    } finally { Pop-Location }
    & "$m\research\input_fix\VerifyInputIL.exe" "$g\Magicka.exe" "$out\Magicka.FPS.staged.exe"
    if ($LASTEXITCODE -ne 0) { throw 'VerifyInputIL failed' }
    if ($FixSharedRefs) {
        # This native SharedContentManager fix is deliberately opt-in until gameplay QA.
        # Mono.Cecil must run before the LAA PE-header patch and before game_test copy.
        $compiler4 = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
        $cecil = Join-Path $m 'tools\Mono.Cecil.dll'
        $patcher = Join-Path $out 'PatchSharedContentReferences.exe'
        $comparator = Join-Path $out 'CompareSharedRefIL.exe'
        $stagedExe = Join-Path $out 'Magicka.FPS.staged.exe'
        $beforeExe = Join-Path $out 'Magicka.FPS.refcount.before.exe'
        $candidateExe = Join-Path $out 'Magicka.FPS.refcount.candidate.exe'
        $diff = Join-Path $out 'sharedrefs_semantic_il_diff.txt'
        foreach ($path in @($compiler4, $cecil,
            (Join-Path $m 'research\r7_memory_crash\PatchSharedContentReferences.cs'),
            (Join-Path $m 'research\r3_integration\CompareRuntimeIL.cs'))) {
            if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Shared refs prerequisite missing: $path" }
        }
        foreach ($path in @($patcher, $comparator, $beforeExe, $candidateExe, $diff, ($diff + '.details.txt'))) {
            if (Test-Path -LiteralPath $path) { throw "Refusing existing shared refs artifact: $path" }
        }
        & $compiler4 /nologo /target:exe /platform:x86 "/out:$patcher" "/reference:$cecil" `
            (Join-Path $m 'research\r7_memory_crash\PatchSharedContentReferences.cs')
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $patcher)) { throw 'Shared refs Cecil patcher compilation failed' }
        & $compiler4 /nologo /target:exe /platform:x86 "/out:$comparator" "/reference:$cecil" `
            (Join-Path $m 'research\r3_integration\CompareRuntimeIL.cs')
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $comparator)) { throw 'Shared refs IL comparator compilation failed' }

        Copy-Item -LiteralPath $stagedExe -Destination $beforeExe
        $beforeSha = (Get-FileHash -LiteralPath $beforeExe -Algorithm SHA256).Hash
        & $patcher $stagedExe $candidateExe
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $candidateExe)) { throw 'Shared refs Cecil patch failed' }
        if ((Get-FileHash -LiteralPath $stagedExe -Algorithm SHA256).Hash -ne $beforeSha) {
            throw 'Shared refs patcher modified its input staged EXE'
        }
        & $comparator $beforeExe $candidateExe $diff
        $compareExit = $LASTEXITCODE
        if ($compareExit -ne 2 -or -not (Test-Path -LiteralPath $diff -PathType Leaf)) {
            throw "Shared refs IL comparator failed or found an unexpected number of changes: $compareExit"
        }
        $diffLines = @(Get-Content -LiteralPath $diff)
        $expectedMethod = 'method:T Magicka.SharedContentManager/CommonContentManager::Load(System.String)'
        if ($diffLines.Count -ne 5 -or $diffLines[2] -notmatch '^checked_items=[1-9][0-9]*$' -or
            $diffLines[3] -ne 'changed_items=1' -or $diffLines[4] -cne $expectedMethod) {
            throw 'Shared refs IL semantic diff must change exactly CommonContentManager.Load<T>'
        }
        & "$m\research\input_fix\VerifyInputIL.exe" "$g\Magicka.exe" $candidateExe
        if ($LASTEXITCODE -ne 0) { throw 'Shared refs candidate changed native input/action IL' }
        Move-Item -LiteralPath $candidateExe -Destination $stagedExe -Force
        Write-Host "SHARED_REFS_OPT_IN_PASS changed_methods=1 source_sha256=$beforeSha staged_sha256=$((Get-FileHash -LiteralPath $stagedExe -Algorithm SHA256).Hash)"
    }
    # A clean, 32-bit CLR2 build uses a 2 GiB user-mode VA ceiling unless the
    # IMAGE_FILE_LARGE_ADDRESS_AWARE bit (COFF 0x20) is SET. Change staged PE only.
    # Run after Mono.Cecil finishes writing IL, before copying into game_test.
    & "$m\research\r7_memory\Set-StagedLargeAddressAware.ps1" -StageDir $out
    $gt = Join-Path $out 'game_test'
    New-Item -ItemType Directory -Force $gt | Out-Null
    foreach ($f in Get-ChildItem $g -File) {
        if ($f.Extension -in '.dll', '.config', '.txt' -or $f.Name -eq 'steam_appid.txt') { Copy-Item $f.FullName $gt }
    }
    # Windowed 1280x720 settings live in the r3 test saves; never the original saves.
    Copy-Item "$m\dist\geometry_preview_20261108_r3\game_test\SaveData" "$gt\SaveData" -Recurse
    cmd /c mklink /J "$gt\Content" "$g\Content" | Out-Null
    cmd /c mklink /J "$gt\Cursors" "$g\Cursors" | Out-Null
    Copy-Item "$out\Magicka.FPS.staged.exe" "$gt\Magicka.exe" -Force
    & "$m\research\r7_memory\Verify-StagedLargeAddressAware.ps1" -StageDir $out | Out-Host
    Copy-Item "$out\PolygonHead.FPS.staged.dll" "$gt\PolygonHead.dll" -Force
    Copy-Item "$out\MagickaFirstPerson.dll" "$gt\MagickaFirstPerson.dll" -Force
    New-Item -ItemType Directory -Force "$gt\FirstPersonEnclosures" | Out-Null
    Copy-Item "$Enclosures\*.bin", "$Enclosures\enclosures.index" "$gt\FirstPersonEnclosures\" -Force
    # The original source config is deliberately fail-closed. The known wc_s1
    # enclosures rendered false walls in real r5 gameplay; do not enable them
    # implicitly for every new preview. Source approval is a separate runtime gate.
    Copy-Item "$m\MagickaFirstPerson.ini" "$gt\MagickaFirstPerson.ini" -Force
    if (@(Get-Content "$gt\MagickaFirstPerson.ini" | Where-Object { $_ -eq 'reconstructed_ceilings=false' }).Count -ne 1) {
        throw 'Staged enclosure render state must remain disabled by default'
    }
    Copy-Item "$m\tools\Launch-MagickaStaged.ps1" "$out\Launch-Preview.ps1"
    if ((Get-FileHash "$g\Magicka.exe").Hash -ne $origExe -or (Get-FileHash "$g\PolygonHead.dll").Hash -ne $origPoly) {
        throw 'Original game binaries changed!'
    }
    Write-Host "Staged: $gt"
} finally {
    Exit-ModBuildLock -Lock $stageLock
}
