[CmdletBinding()]
param([string]$OutputDir)

$ErrorActionPreference = 'Stop'
if (-not $OutputDir) { $OutputDir = Join-Path $PSScriptRoot 'output' }
$manifestPath = Join-Path $OutputDir 'scene_manifest.json'
$statusPath = Join-Path $OutputDir 'rebuild_status.csv'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw "Missing $manifestPath" }
if (-not (Test-Path -LiteralPath $statusPath)) { throw "Missing $statusPath" }

$manifestItems = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$manifest = @($manifestItems | ForEach-Object { $_ })
$latestStatus = @{}
foreach ($row in @(Import-Csv -LiteralPath $statusPath)) {
    $latestStatus[$row.scene.ToLowerInvariant()] = $row
}
$rows = New-Object 'System.Collections.Generic.List[object]'
$summaries = [ordered]@{
    schema_version = 1
    generated_at = (Get-Date -Format o)
    expected_scenes = $manifest.Count
    imported_blend_files = 0
    schema2_reports = 0
    older_schema1_reports = 0
    missing_reports = 0
    failed_scenes = 0
    indoor_scenes = 0
    outdoor_scenes = 0
    unknown_indoor = 0
    indoor_with_boundary_candidates = 0
    indoor_boundary_candidates = 0
    total_boundary_candidates = 0
    note = 'Boundary loops are only review candidates, not validated roof plans.'
}

foreach ($entry in $manifest) {
    $scene = [string]$entry.scene
    $relative = $scene -replace '\.xml$', ''
    $blend = Join-Path $OutputDir (Join-Path 'blender_scenes' ($relative + '.blend'))
    $report = Join-Path $OutputDir (Join-Path 'blender_reports' ($relative + '.json'))
    $export = Join-Path $OutputDir (Join-Path 'geometry_obj' ($relative + '.export.json'))
    $blendExists = Test-Path -LiteralPath $blend -PathType Leaf
    $reportExists = Test-Path -LiteralPath $report -PathType Leaf
    $schema = 0
    $faces = 0
    $bounds = ''
    $loops = -1
    $openEdges = -1
    $classification = ''
    $reportStatus = ''
    $reportError = ''
    if ($blendExists) { $summaries.imported_blend_files++ }
    if ($reportExists) {
        try {
            $j = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
            $schema = [int]$j.schema_version
            $reportStatus = [string]$j.status
            if ($schema -eq 2 -and $reportStatus -eq 'ok') { $summaries.schema2_reports++ }
            if ($schema -eq 1 -and $reportStatus -eq 'ok') { $summaries.older_schema1_reports++ }
            if ($null -ne $j.imported_scene) {
                $faces = [int]$j.imported_scene.mesh_faces
                $bounds = (($j.imported_scene.bbox_min -join ';') + '|' +
                    ($j.imported_scene.bbox_max -join ';'))
                if ($schema -eq 2) {
                    $boundary = $j.imported_scene.boundary
                    if ($null -ne $boundary -and -not $boundary.analysis_truncated) {
                        if ($null -ne $boundary.candidate_count) {
                            $loops = [int]$boundary.candidate_count
                        }
                        if ($null -ne $boundary.open_edge_count) {
                            $openEdges = [int]$boundary.open_edge_count
                        }
                    }
                }
            }
            if ($null -ne $j.geometry_preservation) {
                $classification = [string]$j.geometry_preservation.classification
            }
        } catch {
            $reportStatus = 'parse_error'
            $reportError = $_.Exception.Message
        }
    } else { $summaries.missing_reports++ }
    if ($entry.indoor -eq $true) { $summaries.indoor_scenes++ }
    elseif ($entry.indoor -eq $false) { $summaries.outdoor_scenes++ }
    else { $summaries.unknown_indoor++ }
    if ($loops -ge 0) {
        $summaries.total_boundary_candidates += $loops
        if ($entry.indoor -eq $true -and $loops -gt 0) {
            $summaries.indoor_with_boundary_candidates++
            $summaries.indoor_boundary_candidates += $loops
        }
    }
    $state = 'not_run'
    if ($latestStatus.ContainsKey($scene.ToLowerInvariant())) {
        $state = [string]$latestStatus[$scene.ToLowerInvariant()].status
    }
    if (-not $blendExists) { $summaries.failed_scenes++ }
    $rows.Add([pscustomobject]@{
        scene=$scene
        model=[string]$entry.model
        indoor=$entry.indoor
        status=$state
        blend_exists=$blendExists
        report_status=$reportStatus
        report_schema=$schema
        faces=$faces
        open_boundary_edges=$openEdges
        possible_ceiling_boundary_loops=$loops
        classification=$classification
        bounds_xyz=$bounds
        report_error=$reportError
        blend=$blend
        report=$report
        exporter_manifest=$export
    })
}

$csvOutput = Join-Path $OutputDir 'reconstruction_overview.csv'
$jsonOutput = Join-Path $OutputDir 'reconstruction_overview.json'
$rows | Export-Csv -LiteralPath $csvOutput -NoTypeInformation -Encoding UTF8
$bundle = [ordered]@{summary=$summaries; scenes=@($rows.ToArray())}
$bundle | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $jsonOutput -Encoding UTF8
$summaries.GetEnumerator() | ForEach-Object { Write-Output ($_.Key + '=' + $_.Value) }
Write-Output ('CSV=' + $csvOutput)
Write-Output ('JSON=' + $jsonOutput)
