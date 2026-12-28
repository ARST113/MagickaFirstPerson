param(
    [string]$GameRoot = '',
    [string]$BatchManifest = '',
    [switch]$WriteReport
)

# Read-only outside this directory. PowerShell 5.1 / .NET Framework only.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

function Require([bool]$ok, [string]$message) {
    if (-not $ok) { throw ('FAIL_CLOSED: ' + $message) }
}
function Json([string]$path) {
    Require (Test-Path -LiteralPath $path -PathType Leaf) ('Missing JSON ' + $path)
    return (Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json)
}
function HashEquals([string]$path, [string]$expected) {
    Require (Test-Path -LiteralPath $path -PathType Leaf) ('Missing file ' + $path)
    $found = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    Require ($found -ceq $expected.ToLowerInvariant()) ('SHA mismatch ' + $path + ' expected=' + $expected + ' found=' + $found)
    return $found
}
function One($items, [string]$label) {
    $a = @($items)
    Require ($a.Count -eq 1) ($label + ' count=' + $a.Count)
    return $a[0]
}
function Read-Menc([string]$path, [string]$source, [string]$sourceHash, [int]$expectGroups, [int]$expectTriangles) {
    $fs = [System.IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
    try {
        $br = New-Object System.IO.BinaryReader($fs)
        $magic = [Text.Encoding]::ASCII.GetString($br.ReadBytes(4))
        $version = $br.ReadInt32()
        $length = $br.ReadInt32()
        $groups = $br.ReadInt32()
        Require ($magic -ceq 'MENC' -and $version -eq 1) ('Invalid MENC magic/version ' + $path)
        Require ($length -gt 0 -and $length -lt 512 -and $groups -eq $expectGroups) ('Invalid MENC path/group count ' + $path)
        $embedded = [Text.Encoding]::UTF8.GetString($br.ReadBytes($length)).Replace('\','/')
        Require ($embedded -ceq $source) ('MENC source path differs ' + $embedded + ' expected=' + $source)
        $xnbHash = ([BitConverter]::ToString($br.ReadBytes(32))).Replace('-','').ToLowerInvariant()
        Require ($xnbHash -ceq $sourceHash) ('Embedded original XNB SHA differs ' + $path)
        [long]$triangles = 0
        $groupInventory = @()
        for ($i = 0; $i -lt $groups; $i++) {
            Require (($fs.Length - $fs.Position) -ge 8) ('Truncated MENC group header ' + $i)
            $donor = $br.ReadInt32()
            $vertices = $br.ReadInt32()
            Require ($donor -ge 0 -and $vertices -gt 0 -and ($vertices % 3) -eq 0 -and $vertices -le 10000000) ('Invalid group data at ' + $i)
            [long]$bytes = [long]$vertices * 60L
            Require (($fs.Length - $fs.Position) -ge $bytes) ('Truncated MENC vertex payload group ' + $i)
            [void]$fs.Seek($bytes, [IO.SeekOrigin]::Current)
            $triangles += [long]($vertices / 3)
            $groupInventory += [ordered]@{ group = $i; donor = $donor; triangles = [int]($vertices / 3) }
        }
        Require ($fs.Position -eq $fs.Length) ('MENC contains trailing bytes ' + $path)
        Require ($triangles -eq $expectTriangles) ('MENC triangle count differs ' + $path)
        Require ($groupInventory[-1].triangles -eq 12) ('Expected 12-triangle r16 outer shell missing: ' + $path)
        return [ordered]@{ source_xnb = $embedded; embedded_xnb_sha256 = $xnbHash; groups = $groups; triangles = $triangles; last_group_outer_shell = $groupInventory[-1] }
    } finally {
        if ($null -ne $fs) { $fs.Dispose() }
    }
}

if ([string]::IsNullOrWhiteSpace($GameRoot)) {
    $GameRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
}
$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path
$base = Join-Path $GameRoot 'FirstPersonMod/rebuild_all'
$enclosures = Join-Path $base 'enclosures'
if ([string]::IsNullOrWhiteSpace($BatchManifest)) { $BatchManifest = Join-Path $PSScriptRoot 'next_batch.json' }
$batch = Json $BatchManifest
$catalog = Json (Join-Path $enclosures 'rooms_20261109/scene_progress_142.json')
$csv = @(Import-Csv -LiteralPath (Join-Path $enclosures 'rooms_20261109/scene_progress_142.csv'))
$coverage = Json (Join-Path $enclosures 'coverage_manifest_v3.json')
$preflight = Json (Join-Path $enclosures 'auto_eye_clearance_preflight/results_final/summary.json')
$opacity = Json (Join-Path $enclosures 'native_floor_opacity_47/validation_report.json')

Require ($batch.schema -ceq 'magicka.r6_dungeons.source_pinned_batch.v1') 'Unexpected batch schema'
Require (@($batch.batch_order).Count -eq 3) 'Unexpected batch cardinality'
Require ($catalog.catalog_scenes -eq 142 -and @($catalog.scenes).Count -eq 142 -and $csv.Count -eq 142) 'Not exactly 142 scene rows'
Require (@($catalog.scenes | Select-Object -ExpandProperty scene -Unique).Count -eq 142) 'Duplicate scene names in JSON catalog'
$counts = @{ ORIGINAL_TEXTURED_OUTDOOR=95; INTERIOR_RECONSTRUCTION_PENDING=32; LOCAL_GEOMETRY_REPAIR_ONLY_NOT_FULL_ROOM=9; RECONSTRUCTED_BLENDER_INTERIOR=6 }
foreach ($status in $counts.Keys) {
    Require (@($catalog.scenes | Where-Object { $_.status -ceq $status }).Count -eq $counts[$status]) ('Catalog status count drift: ' + $status)
    Require ([int]$catalog.counts.$status -eq $counts[$status]) ('Catalog metadata count drift: ' + $status)
}
Require (@($catalog.scenes | Where-Object { $_.indoor -eq $true }).Count -eq 47) 'Expected 47 confirmed indoor rows'
foreach ($row in $csv) {
    $r = One @($catalog.scenes | Where-Object { $_.scene -ceq $row.scene }) ('scene ' + $row.scene)
    Require ($r.status -ceq $row.status -and $r.model -ceq $row.model) ('Catalog CSV drift: ' + $row.scene)
}
Require (@($coverage.scenes).Count -eq 142) 'Coverage manifest cardinality mismatch'
Require ($preflight.original_scene_count -eq 47 -and $preflight.source_proven_scenes -eq 47) 'All47 provenance coverage drift'
Require ($preflight.source_original_affine_locators_scanned -eq 284 -and $preflight.automatic_cut_volumes_approved -eq 0) 'All47 source locator / cut status drift'
Require ($preflight.source_geometry_clear_floor_native_opacity_unverified -eq 204) 'Expected 204 uncertain opacity eyes'
Require ($opacity.status -ceq 'PASS_SOURCE_VERIFIED_FAIL_CLOSED_OPACITY' -and $opacity.eyes -eq 204 -and $opacity.strict_opaque_promotions -eq 0 -and $opacity.shader_pass_direct_bindings_proven -eq 0) 'Native opacity status drift'
[void](HashEquals (Join-Path $enclosures 'native_floor_opacity_47/floor_opacity_eyes_204.csv') $opacity.eyes_csv_sha256)
[void](HashEquals (Join-Path $enclosures 'auto_eye_clearance_preflight/results_final/summary.json') $opacity.original_preflight_summary_sha256)

$verified = @()
foreach ($item in $batch.batch_order) {
    $scene = [string]$item.scene
    $stem = [IO.Path]::GetFileNameWithoutExtension($scene)
    Require ($scene -match '^Challenges/chs_dungeons_ch1_s[234]\.xml$') ('Scene out of batch: ' + $scene)
    $r = One @($catalog.scenes | Where-Object { $_.scene -ceq $scene }) ('catalog ' + $scene)
    $c = One @($coverage.scenes | Where-Object { $_.scene.Replace('\','/') -ceq $scene }) ('coverage ' + $scene)
    $p = One @($preflight.scene_reports | Where-Object { $_.scene -ceq $scene }) ('preflight ' + $scene)
    Require ($r.status -ceq 'INTERIOR_RECONSTRUCTION_PENDING' -and $r.indoor -eq $true) ('Scene no longer pending indoor: ' + $scene)
    Require ($r.model -ceq $item.model -and $c.model -ceq $item.model -and $p.model -ceq $item.model) ('Model mismatch ' + $scene)
    Require ($c.status -ceq 'generated_v3_outer_background_requires_game_review' -and $c.outer_shell_triangles -eq 12) ('r16 outer shell record drift ' + $scene)
    Require ($c.binary_sha256 -ceq $item.menc_sha256) ('coverage MENC SHA drift ' + $scene)
    Require ($p.original_xnb_sha256 -ceq $item.xnb_sha256 -and $p.original_obj_sha256 -ceq $item.obj_sha256 -and $p.original_r16_menc_sha256 -ceq $item.menc_sha256) ('all47 SHA record drift ' + $scene)
    Require ($p.original_triangles -eq $item.source_triangles -and $p.r16_triangles -eq $item.menc_triangles) ('all47 triangle record drift ' + $scene)
    Require ($p.source_locators -eq $item.source_locators -and $p.floor_opacity_unverified -eq $item.floor_opacity_unverified_eyes -and $p.rejected -eq $item.source_rejected_eyes) ('all47 camera summary drift ' + $scene)
    $perPath = Join-Path $enclosures ('auto_eye_clearance_preflight/results_final/Challenges/' + $stem + '.json')
    [void](HashEquals $perPath $p.scene_json_sha256)
    $detail = Json $perPath
    Require ($detail.status -ceq 'SOURCE_XNB_OBJ_MENC_FULLY_VERIFIED') ('Per-scene source proof drift ' + $scene)
    Require ($detail.source_locator_count -eq $item.source_locators -and $detail.menc_group_count -eq $item.menc_groups -and $detail.menc_triangle_count -eq $item.menc_triangles) ('Per-scene geometry inventory drift ' + $scene)
    Require ($detail.original_obj_export_manifest_sha256 -ceq $item.export_sha256 -and $detail.render_report_sha256 -ceq $item.render_sha256) ('Per-scene export/render SHA drift ' + $scene)
    Require ($detail.source_geometry_clear_floor_native_opacity_unverified -eq $item.floor_opacity_unverified_eyes) ('Opacity eye count drift ' + $scene)
    $source = 'Content/Levels/Challenges/' + $item.model + '.xnb'
    $xnb = Join-Path $GameRoot $source
    $obj = Join-Path $base ('output/geometry_obj/Challenges/' + $stem + '.obj')
    $export = Join-Path $base ('output/geometry_obj/Challenges/' + $stem + '.export.json')
    $menc = Join-Path $enclosures ('generated_v3/' + $c.binary)
    $render = Join-Path $enclosures ('blender_visual_r16_shader_checked/Challenges__' + $stem + '/render_report.json')
    $blend = Join-Path $base ('materialized/scenes/Challenges/' + $stem + '.blend')
    [void](HashEquals $xnb $item.xnb_sha256)
    [void](HashEquals $obj $item.obj_sha256)
    [void](HashEquals $export $item.export_sha256)
    [void](HashEquals $menc $item.menc_sha256)
    [void](HashEquals $render $item.render_sha256)
    Require (Test-Path -LiteralPath $blend -PathType Leaf) ('Missing original textured Blender scene ' + $blend)
    $mencProof = Read-Menc $menc $source $item.xnb_sha256 $item.menc_groups $item.menc_triangles
    $verified += [ordered]@{
        scene = $scene; model = $item.model; status = 'SOURCE_PINS_PASS_RECONSTRUCTION_PENDING'
        source_xnb_sha256 = $item.xnb_sha256; visible_only_obj_sha256 = $item.obj_sha256
        source_export_sha256 = $item.export_sha256; r16_menc_sha256 = $item.menc_sha256
        shader_checked_render_sha256 = $item.render_sha256
        source_triangles = $item.source_triangles; source_affine_locators = $item.source_locators
        unverified_native_floor_opacity_eyes = $item.floor_opacity_unverified_eyes
        reconstructed = $false; installed = $false; fps_qa = $false; menc = $mencProof
    }
}

$result = [ordered]@{
    schema = 'magicka.r6_dungeons.validation.v1'; status = 'PASS_SOURCE_PINS_REVIEW_REQUIRED'
    batch_scenes = @($verified).Count; catalog_scenes = 142; confirmed_indoor_scenes = 47
    pending_interiors = 32; partial_only_interiors = 9; completed_blender_interiors = 6
    native_shader_opacity_certified_for_204_eyes = 0; candidate_cut_volumes_approved = 0
    source_root = $GameRoot; scenes = $verified
    limitations = @('Native shader/depth pass, diffuse alpha and real collision remain unverified', 'MENC triangle/header/SHA validation is not a full pixel or BVH validation', 'No game process or Blender render was launched')
}
$output = $result | ConvertTo-Json -Depth 12
if ($WriteReport) {
    $outPath = Join-Path $PSScriptRoot 'validation_report.json'
    [IO.File]::WriteAllText($outPath, $output + [Environment]::NewLine, (New-Object Text.UTF8Encoding($false)))
}
Write-Output $output
