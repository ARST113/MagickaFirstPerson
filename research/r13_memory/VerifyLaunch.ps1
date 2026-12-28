# Compare the actual launch copy against the exact post-Cecil build.
# Only COFF.LAA and OptionalHeader.CheckSum may differ. Both paths are read-only.
param(
    [Parameter(Mandatory=$true)][string]$PostCecil,
    [Parameter(Mandatory=$true)][string]$LaunchCopy
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../r7_memory/PeLaa.Core.ps1"
$fresh=Read-Pe32Clr (Resolve-Path -LiteralPath $PostCecil).Path
$actual=Read-Pe32Clr (Resolve-Path -LiteralPath $LaunchCopy).Path
if (!$actual.LargeAddressAware -or $actual.ClrFlags -ne 3) {throw 'Expected x86 CLR with COFF.LAA'}
if ($actual.CharacteristicsOffset -ne $fresh.CharacteristicsOffset -or $actual.ChecksumOffset -ne $fresh.ChecksumOffset) {throw 'PE layouts differ'}
$expected=[byte[]]$fresh.Bytes.Clone()
$expected[$fresh.CharacteristicsOffset]=$expected[$fresh.CharacteristicsOffset] -bor 32
[Array]::Copy($actual.Bytes,$actual.ChecksumOffset,$expected,$fresh.ChecksumOffset,4)
$sha=[Security.Cryptography.SHA256]::Create()
try {
    if ([BitConverter]::ToString($sha.ComputeHash($expected)) -ne [BitConverter]::ToString($sha.ComputeHash($actual.Bytes))) {throw 'Launch copy contains a different build'}
} finally {$sha.Dispose()}
if ($actual.Checksum -ne (Measure-PeChecksum -Bytes $actual.Bytes -ChecksumOffset $actual.ChecksumOffset)) {throw 'Bad PE checksum'}
"PASS launch copy matches the expected post-Cecil payload, x86 CLR, LAA and PE checksum"
