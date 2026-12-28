# Real functional test on an isolated copy of the previously validated r6b staged EXE.
# No game launch; no original changes; cleans only the newly created scratch directory.
[CmdletBinding()]
param([string] $ReferenceStage)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PeLaa.Core.ps1')
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$dist = Join-Path $root 'dist'
if (-not $ReferenceStage) { $ReferenceStage = Join-Path $dist 'rooms_integration_20261110_qoder_r6b_cutscene' }
$reference = Join-Path ([IO.Path]::GetFullPath($ReferenceStage)) 'Magicka.FPS.staged.exe'
if (-not (Test-Path -LiteralPath $reference -PathType Leaf)) { throw "Missing reference staged EXE: $reference" }
$beforeOriginalHash = (Get-FileHash -LiteralPath (Join-Path $root '..\Magicka.exe') -Algorithm SHA256).Hash
$scratch = Join-Path $dist ('r7_memory_selftest_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch -ErrorAction Stop | Out-Null
try {
    Copy-Item -LiteralPath $reference -Destination (Join-Path $scratch 'Magicka.FPS.staged.exe')
    $source = Read-Pe32Clr -Path (Join-Path $scratch 'Magicka.FPS.staged.exe')
    if ($source.LargeAddressAware) { throw 'Reference EXE already LAA: cannot test the flag transition' }
    & (Join-Path $PSScriptRoot 'Set-StagedLargeAddressAware.ps1') -StageDir $scratch | Out-Host
    $patched = Read-Pe32Clr -Path (Join-Path $scratch 'Magicka.FPS.staged.exe')
    if (-not $patched.LargeAddressAware) { throw 'Flag not set' }
    if ($patched.Bytes.Length -ne $source.Bytes.Length) { throw 'PE binary length changed' }
    $different = 0
    for ($i = 0; $i -lt $source.Bytes.Length; ++$i) {
        if ($source.Bytes[$i] -eq $patched.Bytes[$i]) { continue }
        ++$different
        if ($i -ne $source.CharacteristicsOffset -and $i -ne $source.CharacteristicsOffset + 1 -and
            ($i -lt $source.ChecksumOffset -or $i -ge $source.ChecksumOffset + 4)) {
            throw "Illegal non-header patch at $i"
        }
    }
    if ($different -lt 1 -or $different -gt 6) { throw "Unexpected PE change count: $different" }

    $managedName = [Reflection.AssemblyName]::GetAssemblyName($patched.Path)
    if ($managedName.Name -ne 'Magicka') { throw "CLR metadata assembly name changed: $($managedName.Name)" }
    if ($patched.ClrRva -ne $source.ClrRva -or $patched.ClrFlags -ne $source.ClrFlags -or
        $patched.ImportRva -ne $source.ImportRva -or $patched.MetadataRva -ne $source.MetadataRva) {
        throw 'CLR2/import invariants changed'
    }
    $firstHash = (Get-FileHash -LiteralPath $patched.Path -Algorithm SHA256).Hash
    & (Join-Path $PSScriptRoot 'Set-StagedLargeAddressAware.ps1') -StageDir $scratch | Out-Host
    $secondHash = (Get-FileHash -LiteralPath $patched.Path -Algorithm SHA256).Hash
    if ($firstHash -ne $secondHash) { throw 'LAA patch was not idempotent' }
    New-Item -ItemType Directory -Path (Join-Path $scratch 'game_test') | Out-Null
    Copy-Item -LiteralPath $patched.Path -Destination (Join-Path $scratch 'game_test\Magicka.exe')
    & (Join-Path $PSScriptRoot 'Verify-StagedLargeAddressAware.ps1') -StageDir $scratch | Out-Host

    $outsideWasRejected = $false
    try {
        & (Join-Path $PSScriptRoot 'Set-StagedLargeAddressAware.ps1') -StageDir (Join-Path $root '..') | Out-Null
    } catch { $outsideWasRejected = $true }
    if (-not $outsideWasRejected) { throw 'Original game directory was not rejected' }
    $afterOriginalHash = (Get-FileHash -LiteralPath (Join-Path $root '..\Magicka.exe') -Algorithm SHA256).Hash
    if ($beforeOriginalHash -ne $afterOriginalHash) { throw 'Original game was modified' }
    Write-Output "LAA_FUNCTIONAL_OFFLINE_PASS; changed_PE_bytes=$different; CLR_metadata=$($managedName.FullName); repeat_patch_idempotent=true; originals_unchanged=true"
}
finally {
    # This is the exact newly created, single-purpose scratch path from above.
    if (Test-Path -LiteralPath $scratch) { Remove-Item -LiteralPath $scratch -Force -Recurse }
}
