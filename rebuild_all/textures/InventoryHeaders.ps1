# Lightweight, non-decoding preflight for the original Content/Levels/Textures tree.
# Reads 14-byte XNB headers per source, optionally hashes each source, NEVER writes to Content.
param(
    [switch]$WriteSidecars,
    [switch]$SkipHashes
)
$ErrorActionPreference = 'Stop'
$folder = [System.IO.Path]::GetFullPath($PSScriptRoot)
$game = [System.IO.Path]::GetFullPath((Join-Path $folder '..\..\..'))
$sourceRoot = Join-Path $game 'Content\Levels\Textures'
if (!(Test-Path -LiteralPath $sourceRoot -PathType Container)) { throw "Missing $sourceRoot" }
$rows = New-Object 'System.Collections.Generic.List[object]'
$files = @(Get-ChildItem -LiteralPath $sourceRoot -Recurse -File -Filter '*.xnb' | Sort-Object FullName)
foreach ($f in $files) {
    # Deliberately never open a decoder or read beyond the header here.
    $header = New-Object byte[] 14
    $s = [System.IO.File]::OpenRead($f.FullName)
    try {
        $n = $s.Read($header, 0, 14)
    } finally { $s.Dispose() }
    $magic = if ($n -ge 3) { [System.Text.Encoding]::ASCII.GetString($header,0,3) } else { '<short>' }
    $platform = if ($n -ge 4) { [char]$header[3] } else { '' }
    $version = if ($n -ge 5) { [int]$header[4] } else { -1 }
    $flags = if ($n -ge 6) { [int]$header[5] } else { -1 }
    $declared = if ($n -ge 10) { [BitConverter]::ToInt32($header,6) } else { -1 }
    $compressed = $flags -ge 0 -and ($flags -band 0x80) -ne 0
    $expanded = if ($compressed -and $n -ge 14) { [BitConverter]::ToInt32($header,10) }
                elseif (-not $compressed -and $n -ge 10) { $declared - 10 }
                else { -1 }
    $valid = $n -ge 10 -and $magic -ceq 'XNB' -and $platform -ceq 'w' -and
             $version -eq 4 -and (($flags -band 0x7f) -eq 0) -and
             $declared -eq $f.Length -and $expanded -gt 0 -and
             ((-not $compressed) -or $n -ge 14)
    $relative = $f.FullName.Substring($sourceRoot.TrimEnd('\').Length).TrimStart('\').Replace('\', '/')
    $sha = if ($SkipHashes) { '' } else {
        (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    $rows.Add([PSCustomObject]@{
        relative_xnb=$relative; bytes=[long]$f.Length; sha256=$sha;
        header_bytes=$n; magic=$magic; platform=$platform; version=$version;
        flags=$flags; compressed=[bool]$compressed; declared_length=$declared; expanded_length=$expanded;
        valid_windows_xnb4_header=[bool]$valid
    })
}
$bad = @($rows | Where-Object { -not $_.valid_windows_xnb4_header })
$totalBytes = ($rows | Measure-Object bytes -Sum).Sum
$types = @(
    $rows | Group-Object { "$($_.magic)/$($_.platform)/$($_.version)/0x$('{0:X2}' -f $_.flags)" } |
        Sort-Object Name | ForEach-Object {
            [PSCustomObject]@{header_kind=$_.Name; count=$_.Count}
        }
)
$summary = [PSCustomObject]@{
    schema='magicka-xnb-headers-preflight-v1'
    source_folder='Content/Levels/Textures'
    files=$rows.Count
    compressed_bytes=[long]$totalBytes
    max_input_bytes=[long](($rows | Measure-Object bytes -Maximum).Maximum)
    bad_headers=$bad.Count
    headers=$types
    texture2d_surfaceformat_counts='NOT DETERMINABLE FROM XNB HEADER: require native decompression of reader manifest and Texture2D payload'
    native_decompression_performed=$false
    png_conversion_performed=$false
}
Write-Host ("XNB HEADERS: files={0}; bytes={1}; invalid={2}; distinct_header_types={3}; no decompression" -f
    $summary.files,$summary.compressed_bytes,$summary.bad_headers,$types.Count)
$types | Format-Table -AutoSize
if ($WriteSidecars) {
    $rows | Export-Csv -LiteralPath (Join-Path $folder 'HEADER_PREFLIGHT.csv') -Encoding UTF8 -NoTypeInformation
    $summary | ConvertTo-Json -Depth 7 |
        Set-Content -LiteralPath (Join-Path $folder 'HEADER_PREFLIGHT.json') -Encoding UTF8
    Write-Host "Wrote HEADER_PREFLIGHT.csv and HEADER_PREFLIGHT.json inside isolated textures folder."
}
