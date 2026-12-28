# Recovery of exactly three verified source-XNB static scenes (NOT animated hl_s2).
# Never modifies installed Magicka, original Content, or pre-existing artifacts.
[CmdletBinding()]
param(
    [string]$BlenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe',
    [switch]$PreflightOnly
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$out = Join-Path $project 'output'
$recovery = Join-Path $out 'recovery_test'
$manifest = @(Get-Content -LiteralPath (Join-Path $out 'scene_manifest.json') -Raw | ConvertFrom-Json | ForEach-Object { $_ })
$importer = Join-Path $project 'blender_import.py'
$statusCsv = Join-Path $out 'rebuild_status.csv'
$allowed = @('chs_dungeons_ch2_s1','chs_dungeons_ch2_s2','chs_dungeons_ch2_s7')

function Sha([string]$path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
function Need([bool]$condition, [string]$why) { if (-not $condition) { throw $why } }
function CopyIfAbsentOrSame([string]$src, [string]$dest) {
    Need (Test-Path -LiteralPath $src -PathType Leaf) ('Missing source: '+$src)
    $srcHash = Sha $src
    if (Test-Path -LiteralPath $dest -PathType Leaf) {
        Need ((Sha $dest) -eq $srcHash) ('Existing target differs; refusing overwrite: '+$dest)
        return
    }
    Copy-Item -LiteralPath $src -Destination $dest -ErrorAction Stop
    Need ((Sha $dest) -eq $srcHash) ('Copy failed integrity check: '+$dest)
}

foreach ($required in @($BlenderExe,$importer,$statusCsv)) {
    Need (Test-Path -LiteralPath $required -PathType Leaf) ('Missing '+$required)
}
foreach ($stem in $allowed) {
    $scene = 'Challenges\'+$stem+'.xml'
    $row = @($manifest | Where-Object { $_.scene -eq $scene })
    Need ($row.Count -eq 1) ('Not exactly one manifest row for '+$scene)
    $entry = $row[0]
    Need (Test-Path -LiteralPath $entry.model_path -PathType Leaf) ('Original XNB missing '+$entry.model_path)
    $srcStem = Join-Path $recovery $stem
    $metaPath = $srcStem+'.export.json'
    Need (Test-Path -LiteralPath $metaPath -PathType Leaf) ('Missing source exporter metadata '+$metaPath)
    $meta = Get-Content -LiteralPath $metaPath -Raw | ConvertFrom-Json
    Need ([int]$meta.exported_triangles -gt 0 -and [int]$meta.exported_roots -gt 0) ('Empty recovered model '+$scene)
    Need (($meta.source_sha256 -eq (Sha $entry.model_path))) ('Source XNB digest mismatch '+$scene)
    Need ($meta.source_file -eq [IO.Path]::GetFileName($entry.model_path)) ('Wrong XNB basename '+$scene)
    foreach ($ext in @('.obj','.mtl','.export.json')) {
        Need (Test-Path -LiteralPath ($srcStem+$ext) -PathType Leaf) ('Missing recovery source '+$srcStem+$ext)
    }
    if ($PreflightOnly) {
        Write-Output ('PREFLIGHT_OK '+$scene+' source_sha256='+$meta.source_sha256+' triangles='+$meta.exported_triangles)
        continue
    }

    $objStem = Join-Path $out ('geometry_obj\Challenges\'+$stem)
    $objDir = Split-Path $objStem -Parent
    if (-not (Test-Path -LiteralPath $objDir -PathType Container)) {
        New-Item -ItemType Directory -Path $objDir -Force | Out-Null
    }
    foreach ($ext in @('.obj','.mtl','.export.json')) {
        CopyIfAbsentOrSame ($srcStem+$ext) ($objStem+$ext)
    }
    $blend = Join-Path $out ('blender_scenes\Challenges\'+$stem+'.blend')
    $report = Join-Path $out ('blender_reports\Challenges\'+$stem+'.json')
    $log = Join-Path $PSScriptRoot ($stem+'.blender.log')
    if (-not (Test-Path -LiteralPath $blend)) {
        Need (-not (Test-Path -LiteralPath $report)) ('Report exists but blend missing '+$scene)
        $prior = $ErrorActionPreference
        try {
            $ErrorActionPreference = 'Continue'
            & $BlenderExe -b -t 1 --factory-startup --python $importer -- ($objStem+'.obj') $blend $report 2>&1 | Out-File -LiteralPath $log -Encoding UTF8
            $code = $LASTEXITCODE
        } finally {
            $ErrorActionPreference = $prior
        }
        Need ($code -eq 0) ('Blender importer failed '+$scene+' exit='+$code)
    }
    Need ((Test-Path -LiteralPath $blend) -and (Test-Path -LiteralPath $report)) ('Incomplete Blender output '+$scene)
    $importReport = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    Need ($importReport.schema_version -eq 2 -and $importReport.status -eq 'ok') ('Bad Blender report '+$scene)
    Need ($importReport.source_obj.sha256 -eq (Sha ($objStem+'.obj')).ToLowerInvariant()) ('OBJ SHA mismatch '+$scene)
    Need ($importReport.geometry_preservation.classification -like 'lossless_original*') ('Geometry not lossless '+$scene)
    Need ([int]$importReport.geometry_preservation.source_face_count -eq [int]$meta.exported_triangles) ('Original face count mismatch '+$scene)

    $progressRow = [pscustomobject]@{time=(Get-Date -Format o);scene=$scene;status='ok_recovered';detail='Validated selective static OBJ + Blender import';blend_path=$blend}
    $line = $progressRow | ConvertTo-Csv -NoTypeInformation | Select-Object -Last 1
    Add-Content -LiteralPath $statusCsv -Encoding UTF8 -Value $line
    Write-Output ('RECOVERED '+$scene+' roots='+$meta.exported_roots+' triangles='+$meta.exported_triangles+' blender_faces='+$importReport.imported_scene.mesh_faces)
}
if ($PreflightOnly) { Write-Output 'PREFLIGHT_STATIC=3/3' }
else { Write-Output 'RECOVERED_STATIC=3/3; animated Highlands hl_s2 intentionally not fabricated' }
