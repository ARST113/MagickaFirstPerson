[CmdletBinding()]
param([Parameter(Mandatory = $true)][string] $StageDir)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PeLaa.Core.ps1')
$modRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$stage = Assert-StagePath -StageDir $StageDir -ModRoot $modRoot
$gameDir = [IO.Path]::GetFullPath((Join-Path $modRoot '..'))
$original = Join-Path $gameDir 'Magicka.exe'
$backup = Join-Path $gameDir 'Magicka.exe.before_firstperson_v11042'
$staged = Join-Path $stage 'Magicka.FPS.staged.exe'
$test = Join-Path $stage 'game_test\Magicka.exe'
foreach ($f in @($original, $backup, $staged, $test)) {
    if (-not (Test-Path -LiteralPath $f -PathType Leaf)) { throw "Missing: $f" }
}
$origInfo = Read-Pe32Clr -Path $original
$stageInfo = Read-Pe32Clr -Path $staged
$testInfo = Read-Pe32Clr -Path $test
$origSha = (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash
$backupSha = (Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash
$stageSha = (Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash
$testSha = (Get-FileHash -LiteralPath $test -Algorithm SHA256).Hash
if ($origSha -ne 'D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3' -or $origSha -ne $backupSha) {
    throw 'Original Magicka.exe SHA256 differs from expected original and/or backup'
}
if ($origInfo.LargeAddressAware) { throw 'Original Magicka.exe unexpectedly changed to LAA' }
if (-not $stageInfo.LargeAddressAware -or -not $testInfo.LargeAddressAware -or $stageSha -ne $testSha) {
    throw 'Stage or game_test Magicka.exe not LAA or their SHA256 digests differ'
}
if ($stageInfo.Runtime -ne $origInfo.Runtime -or $stageInfo.ClrFlags -ne $origInfo.ClrFlags -or
    $stageInfo.ImportRva -eq 0 -or $testInfo.ImportRva -ne $stageInfo.ImportRva) {
    throw 'CLR runtime/flags or native import directory do not match expected managed executable'
}
if ($stageInfo.Checksum -ne (Measure-PeChecksum -Bytes $stageInfo.Bytes -ChecksumOffset $stageInfo.ChecksumOffset)) {
    throw 'PE optional-header checksum invalid'
}
# Independent checksum implementation supplied by Windows ImageHlp.
# It validates the completed on-disk PE image rather than trusting the patcher's calculation.
if (-not ('R7ImageHlpChecksum' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class R7ImageHlpChecksum {
    [DllImport("imagehlp.dll", CharSet=CharSet.Unicode, EntryPoint="MapFileAndCheckSumW")]
    public static extern int Check(string file, out uint headerSum, out uint calculatedSum);
}
'@ -ErrorAction Stop
}
[uint32]$headerSum = 0
[uint32]$calculatedSum = 0
$nativeStatus = [R7ImageHlpChecksum]::Check($staged, [ref]$headerSum, [ref]$calculatedSum)
if ($nativeStatus -ne 0 -or $headerSum -ne $calculatedSum -or $headerSum -ne $stageInfo.Checksum) {
    throw ('Windows ImageHlp checksum mismatch (status={0}, header=0x{1:X8}, computed=0x{2:X8})' -f $nativeStatus, $headerSum, $calculatedSum)
}

[pscustomobject]@{
    result = 'STAGED_LAA_PE32_CLR2_PASS'
    stage_path = $stage
    staged_laa = $stageInfo.LargeAddressAware
    game_test_laa = $testInfo.LargeAddressAware
    original_laa = $origInfo.LargeAddressAware
    clr_runtime = $stageInfo.Runtime
    clr_flags = ('0x{0:X8}' -f $stageInfo.ClrFlags)
    import_rva = ('0x{0:X8}' -f $stageInfo.ImportRva)
    pe_checksum = ('0x{0:X8}' -f $stageInfo.Checksum)
    checksum_imagehlp_confirmed = $true
    original_sha256 = $origSha
    staged_sha256 = $stageSha
    game_test_sha256 = $testSha
} | ConvertTo-Json -Depth 3
