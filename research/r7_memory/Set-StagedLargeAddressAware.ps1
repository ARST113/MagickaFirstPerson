<#[CmdletBinding()] applies LAA only to a stage's Magicka.FPS.staged.exe.
 IMAGE_FILE_LARGE_ADDRESS_AWARE is bit 0x0020 and MUST BE SET, not cleared.
 The full file is otherwise byte-preserved except optional-header PE checksum.
 Never accepts a path outside a direct child of FirstPersonMod/dist.
#>
[CmdletBinding()]
param([Parameter(Mandatory = $true)][string] $StageDir)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PeLaa.Core.ps1')
$modRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$stage = Assert-StagePath -StageDir $StageDir -ModRoot $modRoot
$target = Join-Path $stage 'Magicka.FPS.staged.exe'
if (-not (Test-Path -LiteralPath $target -PathType Leaf)) { throw 'Missing staged Magicka.FPS.staged.exe' }
if (((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'Refusing to patch a linked file' }

$before = Read-Pe32Clr -Path $target
if (($before.ClrFlags -band 0x8) -ne 0 -or $before.CertificateSize -ne 0) {
    throw 'Refusing to invalidate existing CLR strong-name or PE Authenticode signature'
}
$beforeHash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
[byte[]]$updated = [byte[]]$before.Bytes.Clone()
$newFlags = [uint16]($before.Characteristics -bor 0x20)
[Array]::Copy([BitConverter]::GetBytes($newFlags), 0, $updated, $before.CharacteristicsOffset, 2)
[Array]::Clear($updated, $before.ChecksumOffset, 4)
$newChecksum = Measure-PeChecksum -Bytes $updated -ChecksumOffset $before.ChecksumOffset
[Array]::Copy([BitConverter]::GetBytes($newChecksum), 0, $updated, $before.ChecksumOffset, 4)
if ($before.LargeAddressAware -and $before.Checksum -eq $newChecksum) {
    Write-Output "LAA_ALREADY_SET $target; original_sha256=$beforeHash"
    return
}

# Byte-by-byte invariant before writing staged-only output.
for ($i = 0; $i -lt $updated.Length; ++$i) {
    if ($updated[$i] -ne $before.Bytes[$i] -and
        $i -ne $before.CharacteristicsOffset -and
        $i -ne ($before.CharacteristicsOffset + 1) -and
        ($i -lt $before.ChecksumOffset -or $i -ge $before.ChecksumOffset + 4)) {
        throw "Unexpected PE byte change at offset $i"
    }
}

# Write only the new staged executable. Never touch /magicka/Magicka.exe.
[IO.File]::WriteAllBytes($target, $updated)
$after = Read-Pe32Clr -Path $target
if (-not $after.LargeAddressAware -or $after.Checksum -ne $newChecksum -or
    $after.ClrRva -ne $before.ClrRva -or $after.ImportRva -ne $before.ImportRva -or
    $after.ClrFlags -ne $before.ClrFlags -or $after.Runtime -ne $before.Runtime) {
    throw 'LAA postcondition or CLR/import preservation failed'
}
$afterHash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
Write-Output "LAA_SET_AND_PE32_CLR_VERIFIED flags=0x$('{0:X4}' -f $after.Characteristics) checksum=0x$('{0:X8}' -f $after.Checksum) before_sha256=$beforeHash after_sha256=$afterHash"
