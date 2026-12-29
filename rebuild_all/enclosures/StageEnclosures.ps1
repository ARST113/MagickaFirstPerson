[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$StageDir)
$ErrorActionPreference='Stop'
$source=Join-Path $PSScriptRoot 'generated_v3'
$manifest=Join-Path $PSScriptRoot 'coverage_manifest_v3.json'
# The public source tree omits the experimental generated overlays.
# Skip only a completely absent package with the feature disabled.
if (!(Test-Path -LiteralPath $manifest) -and !(Test-Path -LiteralPath $source)) {
    $ini = Join-Path $PSScriptRoot '..\..\MagickaFirstPerson.ini'
    $setting = @(Get-Content -LiteralPath $ini | Where-Object { $_ -match '^\s*reconstructed_ceilings\s*=' })
    if ($setting.Count -eq 1 -and $setting[0] -match '^\s*reconstructed_ceilings\s*=\s*(false|0)\s*$') {
        Write-Output 'STAGED_ENCLOSURES=0 (optional overlays disabled)'
        return
    }
}
if (!(Test-Path -LiteralPath $manifest)) { throw 'Verified enclosure catalog v3 missing' }
$catalog=Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
$rows=@($catalog.scenes | Where-Object {$_.binary})
if (@($catalog.scenes).Count -ne 142 -or $rows.Count -ne 47) { throw 'Expected 142 catalog rows and 47 indoor overlays' }
$target=Join-Path ([IO.Path]::GetFullPath($StageDir)) 'FirstPersonEnclosures'
New-Item -ItemType Directory -Force -Path $target | Out-Null
foreach($row in $rows) {
    $name=[string]$row.binary
    if ([IO.Path]::GetFileName($name) -ne $name) { throw 'Unsafe enclosure name' }
    $file=Join-Path $source $name
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ine $row.binary_sha256) { throw "Enclosure digest mismatch: $name" }
    $destination=Join-Path $target $name
    if (Test-Path -LiteralPath $destination) {
        if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ine $row.binary_sha256) { throw "Refusing changed package overwrite: $name" }
    } else { Copy-Item -LiteralPath $file -Destination $destination }
}
foreach($pair in @(@((Join-Path $source 'enclosures.index'),'enclosures.index'),@($manifest,'coverage_manifest.json'))) {
    $destination=Join-Path $target $pair[1]
    if (Test-Path -LiteralPath $destination) {
        if ((Get-FileHash -LiteralPath $pair[0]).Hash -ne (Get-FileHash -LiteralPath $destination).Hash) { throw 'Refusing changed catalog overwrite' }
    } else { Copy-Item -LiteralPath $pair[0] -Destination $destination }
}
Write-Output ('STAGED_ENCLOSURES='+$rows.Count+' destination='+$target)
