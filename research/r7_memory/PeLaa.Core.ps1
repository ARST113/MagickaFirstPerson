# Shared, side-effect-free PE32/CLR2 reader and PE checksum implementation.
# PowerShell 5.1, no game assemblies loaded, no process launched.
Set-StrictMode -Version 2.0

function Read-Pe32Clr([string] $Path) {
    $absolute = [IO.Path]::GetFullPath($Path)
    [byte[]] $bytes = [IO.File]::ReadAllBytes($absolute)
    if ($bytes.Length -lt 512) { throw "Truncated PE: $absolute" }
    if ([BitConverter]::ToUInt16($bytes, 0) -ne 0x5A4D) { throw 'Missing DOS MZ signature' }
    $pe = [BitConverter]::ToInt32($bytes, 60)
    if ($pe -lt 64 -or $pe -gt $bytes.Length - 256) { throw 'Invalid PE offset' }
    if ([BitConverter]::ToUInt32($bytes, $pe) -ne 0x4550) { throw 'Missing PE signature' }
    $machine = [BitConverter]::ToUInt16($bytes, $pe + 4)
    if ($machine -ne 0x14C) { throw ('Only native I386 PE accepted: 0x{0:X4}' -f $machine) }
    $sectionCount = [int][BitConverter]::ToUInt16($bytes, $pe + 6)
    $optLength = [int][BitConverter]::ToUInt16($bytes, $pe + 20)
    $characteristicOffset = $pe + 22
    $optional = $pe + 24
    if ($sectionCount -lt 1 -or $sectionCount -gt 96 -or $optLength -lt 224 -or
        $optional + $optLength + $sectionCount * 40 -gt $bytes.Length) { throw 'Invalid PE section or optional-header bounds' }
    if ([BitConverter]::ToUInt16($bytes, $optional) -ne 0x10B) { throw 'Expected PE32 optional header (not PE32+)' }
    $directoryCount = [BitConverter]::ToUInt32($bytes, $optional + 92)
    if ($directoryCount -lt 15) { throw 'Missing CLR data directory' }
    $clrRva = [BitConverter]::ToUInt32($bytes, $optional + 208)
    $clrSize = [BitConverter]::ToUInt32($bytes, $optional + 212)
    $importRva = [BitConverter]::ToUInt32($bytes, $optional + 104)
    $certificateSize = [BitConverter]::ToUInt32($bytes, $optional + 132)
    if ($clrRva -eq 0 -or $clrSize -lt 72 -or $importRva -eq 0) { throw 'Missing CLR2 header or native imports' }
    $sections = $optional + $optLength
    $clr = -1
    $import = -1
    for ($i = 0; $i -lt $sectionCount; ++$i) {
        $offset = $sections + $i * 40
        $virtualSize = [BitConverter]::ToUInt32($bytes, $offset + 8)
        $virtualAddress = [BitConverter]::ToUInt32($bytes, $offset + 12)
        $rawSize = [BitConverter]::ToUInt32($bytes, $offset + 16)
        $rawPointer = [BitConverter]::ToUInt32($bytes, $offset + 20)
        if ($rawPointer -gt $bytes.Length -or $rawSize -gt $bytes.Length - $rawPointer) { throw 'Section raw data outside PE file' }
        $range = [Math]::Max([long]$virtualSize, [long]$rawSize)
        if ($clrRva -ge $virtualAddress -and [long]$clrRva -lt [long]$virtualAddress + $range) {
            $clr = [long]$rawPointer + $clrRva - $virtualAddress
            if ($clr + 72 -gt $rawPointer + $rawSize) { throw 'CLR header crosses raw section bounds' }
        }
        if ($importRva -ge $virtualAddress -and [long]$importRva -lt [long]$virtualAddress + $range) {
            $import = [long]$rawPointer + $importRva - $virtualAddress
            if ($import + 20 -gt $rawPointer + $rawSize) { throw 'Import directory crosses raw section bounds' }
        }
    }
    if ($clr -lt 0 -or $import -lt 0) { throw 'Unmapped CLR header or native import directory' }
    $clrLength = [BitConverter]::ToUInt32($bytes, [int]$clr)
    $runtimeMajor = [BitConverter]::ToUInt16($bytes, [int]$clr + 4)
    $runtimeMinor = [BitConverter]::ToUInt16($bytes, [int]$clr + 6)
    $metadataRva = [BitConverter]::ToUInt32($bytes, [int]$clr + 8)
    if ($clrLength -lt 72 -or $runtimeMajor -ne 2 -or $metadataRva -eq 0) { throw 'Unexpected CLR runtime or absent managed metadata' }
    $flags = [BitConverter]::ToUInt16($bytes, $characteristicOffset)
    $checksumOffset = $optional + 64
    return [pscustomobject]@{
        Path = $absolute; Bytes = $bytes; PeOffset = $pe; CharacteristicsOffset = $characteristicOffset
        Characteristics = $flags; LargeAddressAware = (($flags -band 0x20) -ne 0)
        ChecksumOffset = $checksumOffset; Checksum = [BitConverter]::ToUInt32($bytes, $checksumOffset)
        ClrRva = $clrRva; ClrSize = $clrSize; ClrOffset = [int]$clr
        Runtime = "$runtimeMajor.$runtimeMinor"; MetadataRva = $metadataRva
        CertificateSize = $certificateSize
        ImportRva = $importRva; ImportOffset = [int]$import
        ClrFlags = [BitConverter]::ToUInt32($bytes, [int]$clr + 16)
        SectionCount = $sectionCount
    }
}

function Measure-PeChecksum([byte[]] $Bytes, [int] $ChecksumOffset) {
    [long] $sum = 0
    for ($i = 0; $i -lt $Bytes.Length; $i += 2) {
        if ($i -eq $ChecksumOffset -or $i -eq $ChecksumOffset + 2) { continue }
        [long] $word = [long]$Bytes[$i]
        if ($i + 1 -lt $Bytes.Length) { $word += ([long]$Bytes[$i + 1] -shl 8) }
        $sum += $word
        $sum = ($sum -band 65535) + ($sum -shr 16)
    }
    $sum = ($sum -band 65535) + ($sum -shr 16)
    $sum = ($sum -band 65535) + ($sum -shr 16)
    return [uint32]($sum + $Bytes.Length)
}

function Assert-StagePath([string] $StageDir, [string] $ModRoot) {
    $dist = [IO.Path]::GetFullPath((Join-Path $ModRoot 'dist')).TrimEnd([IO.Path]::DirectorySeparatorChar)
    $stage = [IO.Path]::GetFullPath($StageDir).TrimEnd([IO.Path]::DirectorySeparatorChar)
    if (-not [string]::Equals([IO.Path]::GetDirectoryName($stage), $dist,
        [StringComparison]::OrdinalIgnoreCase)) { throw 'Stage must be a direct child of FirstPersonMod/dist' }
    if (-not (Test-Path -LiteralPath $stage -PathType Container)) { throw 'Staging folder not found' }
    if (((Get-Item -LiteralPath $stage).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw 'Stage must not be a junction or symlink'
    }
    return $stage
}
