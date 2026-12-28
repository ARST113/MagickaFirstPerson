<#
.SYNOPSIS
  Independent, offline, read-only Magicka 1 all-scene artifact verification.

.DESCRIPTION
  Inspects exactly 142 manifest rows (including reused XNB models); checks
  original game/renderer hashes, source XNB hash against exporter provenance,
  OBJ hash against Blender's recorded source digest, OBJ/MTL/export metadata,
  the existing .blend signature/length and schema-2 QA consistency.

  Does not start Blender, XnbExport, Magicka, or manipulate source artifacts.
  Creates NEW machine-readable reports only within verification/results.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\verification\VerifyAllScenes.ps1
#>
[CmdletBinding()]
param(
    [string]$GameRoot = '',
    [string]$RoofManifest = '',
    [switch]$SkipRoofManifest
)

$ErrorActionPreference = 'Stop'
$ExpectedSceneCount = 142
$ExpectedExeSha256 = 'D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3'
$ExpectedPolygonHeadSha256 = 'AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8'
$scriptDir = [System.IO.Path]::GetFullPath($PSScriptRoot)
$rebuildRoot = [System.IO.Path]::GetFullPath((Join-Path $scriptDir '..'))
if ([string]::IsNullOrWhiteSpace($GameRoot)) {
    $GameRoot = [System.IO.Path]::GetFullPath((Join-Path $rebuildRoot '..\..'))
} else {
    $GameRoot = [System.IO.Path]::GetFullPath($GameRoot)
}
$utf8 = New-Object System.Text.UTF8Encoding($false)
$manifestPath = Join-Path $rebuildRoot 'output\scene_manifest.json'
$statusPath = Join-Path $rebuildRoot 'output\rebuild_status.csv'
$geometryRoot = Join-Path $rebuildRoot 'output\geometry_obj'
$pilotRoot = Join-Path $rebuildRoot 'exports'
$sceneRoot = Join-Path $rebuildRoot 'output\blender_scenes'
$reportRoot = Join-Path $rebuildRoot 'output\blender_reports'
$resultsRoot = Join-Path $scriptDir 'results'
$contentRoot = Join-Path $GameRoot 'Content\Levels'
if ([string]::IsNullOrWhiteSpace($RoofManifest)) {
    $RoofManifest = Join-Path $rebuildRoot 'ceilings\all142_after_three_recovered\roof_candidate_manifest.json'
}

function Normalize-Path([string]$path) {
    if ([string]::IsNullOrWhiteSpace($path)) { return '' }
    return [System.IO.Path]::GetFullPath($path)
}
function Same-Path([string]$left, [string]$right) {
    if ([string]::IsNullOrWhiteSpace($left) -or [string]::IsNullOrWhiteSpace($right)) { return $false }
    return [string]::Equals((Normalize-Path $left), (Normalize-Path $right),
        [System.StringComparison]::OrdinalIgnoreCase)
}
function Within([string]$path, [string]$directory) {
    if ([string]::IsNullOrWhiteSpace($path)) { return $false }
    try {
        $parent = (Normalize-Path $directory).TrimEnd('\','/') + [System.IO.Path]::DirectorySeparatorChar
        return (Normalize-Path $path).StartsWith($parent, [System.StringComparison]::OrdinalIgnoreCase)
    } catch { return $false }
}
function Read-Json([string]$path) {
    return (Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json)
}
function Read-FileDigest([string]$path) {
    $file = Get-Item -LiteralPath $path -ErrorAction Stop
    if ($file.PSIsContainer) { throw "Not a file: $path" }
    $initialLength = $file.Length
    $initialStamp = $file.LastWriteTimeUtc.Ticks
    $digest = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256 -ErrorAction Stop).Hash.ToUpperInvariant()
    $after = Get-Item -LiteralPath $path -ErrorAction Stop
    if ($after.Length -ne $initialLength -or $after.LastWriteTimeUtc.Ticks -ne $initialStamp) {
        throw "Concurrent file modification detected while hashing: $path"
    }
    return [PSCustomObject]@{path=$file.FullName; sha256=$digest; bytes=[long]$initialLength}
}
$hashCache = @{}
function Cached-Digest([string]$path) {
    $full = Normalize-Path $path
    if ([string]::IsNullOrWhiteSpace($full) -or -not (Test-Path -LiteralPath $full -PathType Leaf)) {
        return $null
    }
    if (-not $hashCache.ContainsKey($full)) {
        $hashCache[$full] = Read-FileDigest $full
    }
    return $hashCache[$full]
}
function Bad([object]$scene, [string]$code, [string]$description) {
    $scene.errors.Add([PSCustomObject]@{code=$code; detail=$description}) | Out-Null
}
function Note([object]$scene, [string]$code, [string]$description) {
    $scene.warnings.Add([PSCustomObject]@{code=$code; detail=$description}) | Out-Null
}
function Expected-File([object]$scene, [string]$path, [string]$type) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        Bad $scene ('missing_'+$type) ('Required '+$type+' missing: '+$path)
        return $null
    }
    return Cached-Digest $path
}
function Test-BlendHeader([string]$path) {
    $stream = [System.IO.File]::Open($path, [System.IO.FileMode]::Open,
        [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
    try {
        if ($stream.Length -lt 32) { return $false }
        $bytes = New-Object byte[] 12
        if ($stream.Read($bytes,0,12) -ne 12) { return $false }
        $header = [System.Text.Encoding]::ASCII.GetString($bytes)
        return ($header.StartsWith('BLENDER') -and $header.Substring(9,3) -match '^\d{3}$')
    } finally { $stream.Dispose() }
}
function Parse-Mtl([string]$path) {
    $defined = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    $duplicateDefinitions = 0
    $textureFileRefs = New-Object 'System.Collections.Generic.List[string]'
    $sourceXnbTextureRefs = 0
    $placeholders = $false
    $materialNames = New-Object 'System.Collections.Generic.List[string]'
    foreach($line in [System.IO.File]::ReadLines($path)) {
        $s = $line.Trim()
        if ($s -match '^#\s*All materials are NON-TEXTURED PLACEHOLDERS' -or
            $s -match '^#\s*Placeholder neutral color') { $placeholders = $true }
        if ($s -match '^#\s*xnb_ref_(diffuse|normal|material|reflection_cube)\S*\s+(.+)$') {
            $sourceRef = $Matches[2].Trim()
            if ($sourceRef -ne '<none>' -and $sourceRef.Length -gt 0) { $sourceXnbTextureRefs++ }
        }
        if ($s -match '^#\s*native_xnb_(reflection|bottom|normal|ice_diffuse|ice_normal)\s+(.+)$') {
            $sourceRef = $Matches[2].Trim()
            if ($sourceRef -ne '<none>' -and $sourceRef.Length -gt 0) { $sourceXnbTextureRefs++ }
        }
        if ($s -match '^newmtl\s+(.+)$') {
            $name=$Matches[1].Trim()
            if (-not $defined.Add($name)) { $duplicateDefinitions++ }
            else { $materialNames.Add($name) | Out-Null }
        }
        if ($s -match '^(map_Ka|map_Kd|map_Ks|map_Bump|bump|norm|disp|decal)\s+(.+)$') {
            $reference = $Matches[2].Trim()
            # Map-file options allow parameters before the final filename.
            # Ambiguous options/whitespace are NOT interpreted as verified paths.
            $textureFileRefs.Add($reference) | Out-Null
        }
    }
    return [PSCustomObject]@{
        defined_names=@($materialNames.ToArray())
        material_count=$materialNames.Count
        duplicate_material_names=$duplicateDefinitions
        placeholder_materials=$placeholders
        source_xnb_texture_reference_count=$sourceXnbTextureRefs
        map_declarations=@($textureFileRefs.ToArray())
        map_declaration_count=$textureFileRefs.Count
    }
}
function Validate-TextureMapFiles([string]$mtlPath, [object]$mapDeclarations) {
    $missing = 0
    $ambiguous = 0
    $mtlDir=Split-Path -Parent $mtlPath
    foreach ($entry in $mapDeclarations) {
        $map = [string]$entry
        if ($map -match '^-' -or $map -match '\s') {
            $ambiguous++
            continue
        }
        $map = $map.Replace('/', [IO.Path]::DirectorySeparatorChar).Replace('\', [IO.Path]::DirectorySeparatorChar)
        try {
            $resolved = if ([IO.Path]::IsPathRooted($map)) {$map} else {Join-Path $mtlDir $map}
            if (-not (Test-Path -LiteralPath $resolved -PathType Leaf)) {$missing++}
        } catch { $ambiguous++ }
    }
    return [PSCustomObject]@{missing=$missing; ambiguous=$ambiguous}
}

# Read-only global provenance verification.
$globalIssues = New-Object 'System.Collections.Generic.List[object]'
function Global-Issue([string]$code,[string]$detail) {
    $globalIssues.Add([PSCustomObject]@{code=$code;detail=$detail}) | Out-Null
}
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    throw "Scene manifest missing; refusing a partial ungrounded audit: $manifestPath"
}
$manifestDigest = Cached-Digest $manifestPath
$manifest = @(Read-Json $manifestPath)
if ($manifest.Count -eq 1 -and $manifest[0] -is [array]) {
    $manifest=@($manifest[0])   # Windows PowerShell's array pipeline behavior
}
if ($manifest.Count -ne $ExpectedSceneCount) {
    Global-Issue 'manifest_count' "Expected 142 manifest rows, found $($manifest.Count)"
}
$gameArtifacts = @()
foreach($binary in @(
    @{name='Magicka.exe';expected=$ExpectedExeSha256},
    @{name='PolygonHead.dll';expected=$ExpectedPolygonHeadSha256}
)) {
    $live=Join-Path $GameRoot $binary.name
    $backup=$live+'.before_firstperson_v11042'
    $liveDigest=Cached-Digest $live
    $backupDigest=Cached-Digest $backup
    $ok=($null -ne $liveDigest -and $null -ne $backupDigest -and
        $liveDigest.sha256 -eq $binary.expected -and $backupDigest.sha256 -eq $binary.expected)
    if (-not $ok) {
        Global-Issue 'game_binary_hash_mismatch' ('Missing or changed original '+$binary.name)
    }
    $gameArtifacts+= [PSCustomObject]@{
        file=$binary.name;expected_original_sha256=$binary.expected;
        installed=$liveDigest;pristine_backup=$backupDigest;verified=$ok
    }
}

$statusRows=@()
$statusByScene=@{}
if(Test-Path -LiteralPath $statusPath -PathType Leaf) {
    $statusRows=@(Import-Csv -LiteralPath $statusPath -Encoding UTF8)
    foreach($row in $statusRows) {
        $statusByScene[[string]$row.scene] = [string]$row.status
    }
} else { Global-Issue 'missing_pipeline_status' ('Missing '+$statusPath) }

# Optional roof pipeline metadata. This file identifies only REVIEW hypotheses.
$roofByScene=@{}
$roofInfo=[PSCustomObject]@{included=$false;path=$RoofManifest;status='not_checked';
    source_manifest_sha256='';models=0;scene_rows=0;safe_review_candidates=0}
if (-not $SkipRoofManifest) {
    try {
        if (-not (Within $RoofManifest (Join-Path $rebuildRoot 'ceilings')) -or
            -not (Test-Path -LiteralPath $RoofManifest -PathType Leaf)) {
            throw 'No allowlisted roof candidate manifest present'
        }
        $roof=Read-Json $RoofManifest
        if ([int]$roof.source_rows_total -ne $ExpectedSceneCount -or
            [int]$roof.selected_scene_rows -ne $ExpectedSceneCount -or
            [int]$roof.schema -ne 1 -or
            [string]$roof.source_scene_manifest_sha256 -ine $manifestDigest.sha256) {
            throw 'Roof manifest schema/scene count/source SHA mismatch'
        }
        foreach($model in $roof.models) {
            foreach($roofScene in $model.scenes) {
                $id=[string]$roofScene.scene
                if($roofByScene.ContainsKey($id)) {throw ('Duplicate roof scene '+$id)}
                $roofByScene[$id]=[PSCustomObject]@{
                    source_model=[string]$model.model
                    status=[string]$model.status
                    review_state=[string]$model.review_state
                    candidate_count=@($model.candidates).Count
                    candidate_kind='topological wall-rim hypothesis; not an actual roof'
                    roof_mesh_verified=$false
                }
            }
        }
        if($roofByScene.Count -ne $ExpectedSceneCount) {
            throw "Roof scene coverage $($roofByScene.Count) is not 142"
        }
        $roofInfo.included=$true
        $roofInfo.status='source_pinned_heuristic_only'
        $roofInfo.source_manifest_sha256=$manifestDigest.sha256
        $roofInfo.models=@($roof.models).Count
        $roofInfo.scene_rows=$roofByScene.Count
        $roofInfo.safe_review_candidates=@($roof.models|Where-Object{$_.status -eq 'REVIEW_REQUIRED'}).Count
    } catch {
        $roofInfo.status='omitted_unverifiable'
        Global-Issue 'roof_manifest_unverified' ([string]$_)
        $roofByScene=@{}
    }
}

$records=New-Object 'System.Collections.Generic.List[object]'
$seenScene=@{}
foreach($row in $manifest) {
    $scene=[string]$row.scene
    $model=[string]$row.model
    $filename=[IO.Path]::GetFileNameWithoutExtension($scene)
    $folder=[IO.Path]::GetDirectoryName($scene)
    $entry=[PSCustomObject]@{
        scene=$scene;model=$model;model_path=[string]$row.model_path
        indoor=$row.indoor;manifest_status=[string]$row.status
        pipeline_status=if($statusByScene.ContainsKey($scene)){$statusByScene[$scene]}else{'unknown'}
        artifact_source='';artifacts=[ordered]@{};mtl_diagnostics=$null
        exporter_geometry=$null;blender_geometry=$null;roof=$null
        checks=[ordered]@{}
        errors=(New-Object 'System.Collections.Generic.List[object]')
        warnings=(New-Object 'System.Collections.Generic.List[object]')
        status='unknown'
    }
    try {
        if ([string]::IsNullOrWhiteSpace($scene) -or
            [string]::IsNullOrWhiteSpace($model) -or
            $scene -match '\.\.' -or
            -not $scene.EndsWith('.xml',[StringComparison]::OrdinalIgnoreCase)) {
            Bad $entry 'invalid_manifest_row' 'Scene/model path invalid'
        }
        if($seenScene.ContainsKey($scene)) {
            Bad $entry 'duplicate_scene' 'Scene appears more than once in manifest'
        }
        $seenScene[$scene]=$true
        if($entry.manifest_status -ne 'ready') {
            Bad $entry 'unexpected_manifest_status' ('Manifest status: '+$entry.manifest_status)
        }
        if($entry.pipeline_status -notin @('ok','ok_recovered','already_done','failed_obj') -and
           -not ($scene -ieq 'Highlands\hl_s2.xml' -and
                 $entry.pipeline_status -eq 'ok_recovered_animated_snapshot')) {
            Bad $entry 'unknown_pipeline_status' ('Last pipeline status: '+$entry.pipeline_status)
        }

        $xnb=Normalize-Path ([string]$row.model_path)
        if(-not (Within $xnb $contentRoot) -or
            -not $xnb.EndsWith('.xnb',[StringComparison]::OrdinalIgnoreCase)) {
            Bad $entry 'invalid_xnb_source_locator' ('Unexpected XNB locator: '+$xnb)
        }
        if([IO.Path]::GetFileNameWithoutExtension($xnb) -ine $model) {
            # A few official scenes reuse another scene's model (e.g. Versus/
            # vs_havindrarena -> Challenges/ch_havindr_arena). The manifest
            # itself defines that source and exporter SHA independently proves it.
            Note $entry 'shared_cross_scene_model_alias' ('Manifest model '+$model+' uses actual XNB '+[IO.Path]::GetFileName($xnb))
        }
        $xnbDigest=Expected-File $entry $xnb 'source_xnb'
        $entry.artifacts['xnb']=$xnbDigest
        if($null -ne $xnbDigest){$entry.checks['xnb_exists']=$true}

        $sceneFolder=Join-Path $geometryRoot $folder
        $reportedObj=Join-Path $sceneFolder ($filename+'.obj')
        $pilotObj=Join-Path $pilotRoot ($filename+'.obj')
        $blend=Join-Path (Join-Path $sceneRoot $folder) ($filename+'.blend')
        $sceneReport=Join-Path (Join-Path $reportRoot $folder) ($filename+'.json')
        $reportJson=$null
        if(Test-Path -LiteralPath $sceneReport -PathType Leaf) {
            try {$reportJson=Read-Json $sceneReport}
            catch {Bad $entry 'invalid_blender_report' ('Cannot parse: '+[string]$_)}
        }
        if($null -eq $reportJson) {
            Bad $entry 'missing_blender_schema2_report' ('Required report absent: '+$sceneReport)
        }
        $chosenObj=$reportedObj
        $pilotEligible=($folder -ieq 'WizardCastle' -and $filename -in @('wc_s1','wc_s2'))
        if($null -ne $reportJson) {
            $declaredObj=[string]$reportJson.source_path
            if(Same-Path $declaredObj $reportedObj) { $chosenObj=$reportedObj }
            elseif($pilotEligible -and (Same-Path $declaredObj $pilotObj)) {$chosenObj=$pilotObj}
            else {Bad $entry 'untrusted_blender_obj_locator' ('Report source OBJ not allowlisted: '+$declaredObj)}
        } elseif(-not (Test-Path -LiteralPath $reportedObj -PathType Leaf) -and
            $pilotEligible -and (Test-Path -LiteralPath $pilotObj -PathType Leaf)) {
            $chosenObj=$pilotObj
        }
        if(-not ((Within $chosenObj $geometryRoot) -or
            ($pilotEligible -and (Within $chosenObj $pilotRoot)))) {
            Bad $entry 'obj_path_out_of_scope' $chosenObj
        }
        $entry.artifact_source=if(Within $chosenObj $pilotRoot){'exports_pilot'}else{'output_geometry_obj'}
        $animatedT0=($scene -ieq 'Highlands\hl_s2.xml')
        $objFolder=Split-Path -Parent $chosenObj
        $objStem=[IO.Path]::GetFileNameWithoutExtension($chosenObj)
        $mtl=Join-Path $objFolder ($objStem+'.mtl')
        $exportJsonPath=Join-Path $objFolder ($objStem+'.export.json')
        $objDigest=Expected-File $entry $chosenObj 'obj'
        $mtlDigest=Expected-File $entry $mtl 'mtl'
        $exportDigest=Expected-File $entry $exportJsonPath 'export_json'
        $blendDigest=Expected-File $entry $blend 'blend'
        $sceneReportDigest=Expected-File $entry $sceneReport 'blender_report'
        $entry.artifacts['obj']=$objDigest
        $entry.artifacts['mtl']=$mtlDigest
        $entry.artifacts['export_json']=$exportDigest
        $entry.artifacts['blend']=$blendDigest
        $entry.artifacts['blender_report']=$sceneReportDigest
        $exportData=$null
        if($null -ne $exportDigest) {
            try {$exportData=Read-Json $exportJsonPath}
            catch {Bad $entry 'invalid_export_json' ([string]$_)}
        }
        if($null -ne $exportData) {
            $entry.exporter_geometry=[PSCustomObject]@{
                source_file=[string]$exportData.source_file
                source_sha256=[string]$exportData.source_sha256
                source_kind=if($animatedT0){'animated_level_t0_snapshot'}else{'static_level'}
                exported_roots=$exportData.exported_roots
                exported_vertices=$exportData.exported_vertices
                exported_triangles=$exportData.exported_triangles
                visible_only=$exportData.visible_only
                original_hidden_roots=$exportData.original_hidden_roots
                coordinate_transform=[string]$exportData.coordinate_transform
            }
            if($null -ne $xnbDigest) {
                $sameSha=([string]$exportData.source_sha256 -ieq $xnbDigest.sha256)
                $entry.checks['exporter_xnb_sha256_matches_source']=$sameSha
                if(-not $sameSha) {
                    Bad $entry 'source_xnb_hash_mismatch' ('Export source SHA differs from actual XNB: '+$xnb)
                }
            }
            if([string]$exportData.source_file -ine [IO.Path]::GetFileName($xnb)) {
                Bad $entry 'export_source_filename_mismatch' ([string]$exportData.source_file)
            }
            if(-not $animatedT0 -and (
                [string]$exportData.obj -ine [IO.Path]::GetFileName($chosenObj) -or
                [string]$exportData.mtl -ine [IO.Path]::GetFileName($mtl))) {
                Bad $entry 'export_output_filename_mismatch' 'Exporter OBJ/MTL names differ from actual files'
            }
            if($animatedT0) {
                if([string]$exportData.obj -cne 'hl_s2_animated_v2.obj' -or
                   [string]$exportData.mtl -cne 'hl_s2_animated_v2.mtl' -or
                   [string]$exportData.raw_obj -cne 'hl_s2_animated_v2.raw.obj') {
                    Bad $entry 'animated_alias_filename_unrecognized' 'Only the exact source-pinned hl_s2 animated-v2 alias is accepted'
                }
                $declaredMtl=Join-Path $objFolder ([string]$exportData.mtl)
                $mtlAliasDigest=Cached-Digest $declaredMtl
                if($null -eq $mtlAliasDigest -or $null -eq $mtlDigest -or
                   $mtlAliasDigest.sha256 -ne $mtlDigest.sha256) {
                    Bad $entry 'animated_mtl_alias_hash_mismatch' 'Animated MTL alias is missing or differs from the declared source material'
                }
                if([double]$exportData.animated_pose_time_seconds -ne 0.0 -or
                   [string]$exportData.position_transform -notmatch 'native Pose.GetMatrix' -or
                   [string]$exportData.model_bones_note -notmatch 'ModelMesh.ParentBone') {
                    Bad $entry 'animated_pose_source_policy_mismatch' 'Animated snapshot must be native Pose.GetMatrix at t=0 with explicit bone provenance'
                }
                $parts=@($exportData.objects)
                if($parts.Count -ne [int]$exportData.object_count -or
                   $parts.Count -ne 15 -or
                   [long]$exportData.uv0 -ne [long]$exportData.vertices) {
                    Bad $entry 'animated_source_object_or_uv_count_mismatch' 'Animated source object count or declared UV vertex count differs'
                }
                $animTri=0L;$animVerts=0L;$hidden=0
                foreach($part in $parts) {
                    $animTri += [long]$part.triangle_count
                    $animVerts += [long]$part.vertex_count
                    if($part.visible_in_game -eq $false){$hidden++}
                    if([string]$part.name -notmatch '^animated_g\d{5}$' -or $part.uv0_exported -ne $true) {
                        Bad $entry 'animated_part_id_or_uv_invalid' ('Unknown animated part or missing UV: '+$part.name)
                    }
                }
                if($animTri -ne [long]$exportData.triangles -or
                   $animVerts -ne [long]$exportData.vertices -or
                   $hidden -ne 2) {
                    Bad $entry 'animated_source_geometry_sum_or_hidden_groups' 'Expected source-proven 48,409 triangles, 82,015 vertices, 2 hidden original parts'
                }
                if([int]$exportData.source_top_animated_level_parts -ne 4 -or
                   [int]$exportData.source_recursive_animated_parts -ne 16) {
                    Bad $entry 'animated_hierarchical_source_count_mismatch' 'Expected four top-level and 16 recursive original animated parts'
                }
                $entry.exporter_geometry | Add-Member -NotePropertyName 'animated_pose_time_seconds' -NotePropertyValue $exportData.animated_pose_time_seconds
                $entry.exporter_geometry | Add-Member -NotePropertyName 'animated_hidden_parts' -NotePropertyValue $hidden
                $entry.exporter_geometry | Add-Member -NotePropertyName 'animated_object_count' -NotePropertyValue $parts.Count
                Note $entry 'animated_snapshot_static_t0_only' 'AnimatedLevelPart/ModelReader source at t=0, not playback or full animation reconstruction'
            }
            if(-not $animatedT0 -and
                [string]$exportData.coordinate_transform -ne 'none; source XNA XYZ and winding') {
                Bad $entry 'unexpected_export_coordinate_transform' ([string]$exportData.coordinate_transform)
            }
            $roots=if($animatedT0){@()}else{@($exportData.roots)}
            # JSON includes every original model root for provenance. Hidden
            # or intentionally excluded roots have exported:false; only
            # exported:true roots contribute OBJ faces, vertices and MTL.
            $exportedRoots=@($roots|Where-Object{$_.exported -eq $true})
            if(-not $animatedT0 -and $exportedRoots.Count -ne [int]$exportData.exported_roots) {
                Bad $entry 'exported_root_count_mismatch' "actual exported=$($exportedRoots.Count), declared=$($exportData.exported_roots)"
            }
            $triangles=0
            $vertices=0
            foreach($root in $exportedRoots) {
                $triangles += [long]$root.primitive_count
                $vertices += [long]$root.vertex_count
            }
            if(-not $animatedT0 -and ($triangles -ne [long]$exportData.exported_triangles -or
                $vertices -ne [long]$exportData.exported_vertices)) {
                Bad $entry 'exported_geometry_root_totals_mismatch' 'Exporter root totals not equal declared triangle/vertex totals'
            }
        }

        $mtlData=$null
        if($null -ne $mtlDigest) {
            $mtlData=Parse-Mtl $mtl
            $mapFiles=Validate-TextureMapFiles $mtl $mtlData.map_declarations
            $entry.mtl_diagnostics=[PSCustomObject]@{
                material_count=$mtlData.material_count
                duplicate_material_names=$mtlData.duplicate_material_names
                placeholder_materials=$mtlData.placeholder_materials
                xnb_texture_references=$mtlData.source_xnb_texture_reference_count
                decoded_texture_map_declarations=$mtlData.map_declaration_count
                referenced_texture_files_missing=$mapFiles.missing
                ambiguous_texture_map_paths=$mapFiles.ambiguous
                missing_material_definitions=@()
            }
            if($mtlData.duplicate_material_names -gt 0) {
                Bad $entry 'duplicate_material_definitions' 'MTL defines a material name more than once'
            }
            if($mapFiles.missing -gt 0) {
                Bad $entry 'referenced_texture_file_missing' "MTL map paths missing: $($mapFiles.missing)"
            }
            if($mapFiles.ambiguous -gt 0) {
                Bad $entry 'ambiguous_texture_map_path' 'MTL maps use options/whitespace that cannot be safely resolved'
            }
            if($mtlData.placeholder_materials -and $mtlData.map_declaration_count -eq 0) {
                Note $entry 'texture_maps_not_yet_linked' 'MTL contains native XNB texture references but no actual decoded map_Kd links; texture conversion is separate work'
            }
            if($null -ne $exportData) {
                if(-not $animatedT0 -and $mtlData.material_count -ne [int]$exportData.exported_roots) {
                    Bad $entry 'mtl_material_count_vs_roots' "MTL materials=$($mtlData.material_count), exported roots=$($exportData.exported_roots)"
                }
                if($animatedT0 -and $mtlData.material_count -ne [int]$exportData.object_count) {
                    Bad $entry 'animated_mtl_object_count' 'MTL material count differs from original 15 animated mesh parts'
                }
                $names=@{}
                foreach($n in $mtlData.defined_names){$names[[string]$n]=$true}
                foreach($root in $exportedRoots) {
                    if(-not $names.ContainsKey([string]$root.material)) {
                        Bad $entry 'missing_root_material' ('Root material missing in MTL: '+$root.material)
                    }
                }
                if($animatedT0) {
                    foreach($part in $exportData.objects) {
                        if(-not $names.ContainsKey([string]$part.name)) {
                            Bad $entry 'animated_material_missing' ('Original animated mesh material not defined: '+$part.name)
                        }
                    }
                }
            }
        }

        if($null -ne $reportJson) {
            if([int]$reportJson.schema_version -ne 2 -or [string]$reportJson.status -ne 'ok') {
                Bad $entry 'blender_schema_or_status' "Expected schema2/ok; got $($reportJson.schema_version)/$($reportJson.status)"
            }
            if(-not (Same-Path ([string]$reportJson.blend_path) $blend) -or
                -not (Same-Path ([string]$reportJson.report_path) $sceneReport)) {
                Bad $entry 'blender_artifact_paths_mismatch' 'Report paths differ from expected scene paths'
            }
            if([string]$reportJson.imported_scene.boundary.up_axis -ne 'Y' -or
                [string]$reportJson.imported_scene.boundary.horizontal_area_axes -ne 'X,Z') {
                Bad $entry 'incorrect_blender_qa_axes' 'Blender report must use native Magicka Y-up/XZ footprint'
            }
            if([string]$reportJson.axis_policy -notmatch 'Y-up') {
                Bad $entry 'incorrect_blender_axis_policy' ([string]$reportJson.axis_policy)
            }
            $src=$reportJson.source_obj
            $geo=$reportJson.imported_scene
            $preserved=$reportJson.geometry_preservation
            if($null -eq $src -or $null -eq $geo -or $null -eq $preserved){
                Bad $entry 'missing_blender_qa_fields' 'Source/scene/preservation fields absent'
            } else {
                $entry.blender_geometry=[PSCustomObject]@{
                    source_obj_sha256=[string]$src.sha256
                    source_face_count=$src.face_count
                    source_vertex_count=$src.vertex_count
                    imported_face_count=$geo.mesh_faces
                    mesh_objects=$geo.mesh_object_count
                    preservation_classification=[string]$preserved.classification
                    confirmed_source_nonpolygon_degenerate_drops=$preserved.source_degenerate_faces_dropped
                    open_boundary_loops=$geo.boundary.closed_boundary_loops
                    heuristic_open_ceiling_loops=$geo.boundary.candidate_count
                    roof_mesh_verified=$false
                }
                if($null -ne $objDigest) {
                    $ok=([string]$src.sha256 -ieq $objDigest.sha256)
                    $entry.checks['blender_source_obj_sha256_matches']=$ok
                    if(-not $ok) {Bad $entry 'stale_blender_obj_hash' 'Blender imported a different OBJ hash than currently on disk'}
                }
                if($null -ne $exportData -and $animatedT0 -and (
                    [long]$src.face_count -ne [long]$exportData.triangles -or
                    [long]$src.vertex_count -ne [long]$exportData.vertices)) {
                    Bad $entry 'animated_vs_blender_source_counts' 'Animated source vertex/triangle totals differ from hash-verified OBJ'
                }
                if($null -ne $exportData -and -not $animatedT0 -and (
                    [long]$src.face_count -ne [long]$exportData.exported_triangles -or
                    [long]$src.vertex_count -ne [long]$exportData.exported_vertices)) {
                    Bad $entry 'exported_vs_blender_source_counts' 'Source vertex/triangle counts differ between exporter and Blender report'
                }
                if($null -ne $mtlData) {
                    $mtlNames=@{}
                    foreach($n in $mtlData.defined_names){$mtlNames[[string]$n]=$true}
                    $missingNames=@()
                    foreach($n in @($src.material_names)) {
                        if(-not $mtlNames.ContainsKey([string]$n)) {$missingNames+=[string]$n}
                    }
                    $entry.mtl_diagnostics.missing_material_definitions=@($missingNames)
                    if($missingNames.Count -gt 0) {
                        Bad $entry 'obj_referenced_material_missing' ('OBJ uses undefined MTL materials: '+($missingNames -join ', '))
                    }
                    $acceptableMtl=if($animatedT0){[string]$exportData.mtl}else{[IO.Path]::GetFileName($mtl)}
                    if(@($src.material_libraries).Count -ne 1 -or
                        [string]$src.material_libraries[0] -ine $acceptableMtl) {
                        Bad $entry 'obj_mtllib_mismatch' 'Blender source OBJ references unexpected material library'
                    }
                }
                if([string]$preserved.classification -notin @(
                    'lossless_original_as_imported', 'lossless_original_except_nonpolygon_degenerate')) {
                    Bad $entry 'unknown_geometry_preservation_class' ([string]$preserved.classification)
                }
                if([long]$preserved.source_face_count -ne [long]$src.face_count -or
                    [long]$preserved.blender_face_count -ne [long]$geo.mesh_faces -or
                    $geo.checks.world_bbox_matches_source -ne $true) {
                    Bad $entry 'geometry_qa_count_or_bounds_mismatch' 'Preservation counts/bounds inconsistent'
                }
                if([string]$preserved.classification -eq 'lossless_original_as_imported') {
                    if([long]$src.face_count -ne [long]$geo.mesh_faces -or
                        $geo.checks.face_count_identical -ne $true -or
                        $geo.checks.face_corner_count_identical -ne $true) {
                        Bad $entry 'lossless_claim_false' 'Unmodified geometry claim does not match source/polygon counts'
                    }
                } elseif([string]$preserved.classification -eq 'lossless_original_except_nonpolygon_degenerate') {
                    $drop=[long]$preserved.source_degenerate_faces_dropped
                    if($drop -le 0 -or
                        ([long]$src.face_count - [long]$geo.mesh_faces) -ne $drop -or
                        @($preserved.confirmed_dropped_face_details).Count -ne $drop -or
                        [long]$preserved.source_repeated_index_degenerate_faces -lt $drop) {
                        Bad $entry 'unproven_degenerate_face_loss' 'Repeated-index dropped face evidence/counts inconsistent'
                    }
                }
                if($animatedT0 -and [long]$geo.mesh_object_count -ne [long]$exportData.object_count) {
                    Bad $entry 'animated_blender_object_count' 'Animated source objects differ from Blender t=0 snapshot mesh objects'
                }
                if($null -ne $exportData -and -not $animatedT0 -and
                    [long]$geo.mesh_object_count -ne [long]$exportData.exported_roots) {
                    Bad $entry 'blender_object_vs_exported_root_count' 'Blender mesh objects differ from exporter roots'
                }
            }
        }
        if($null -ne $blendDigest) {
            $blendHeader=Test-BlendHeader $blend
            $entry.checks['blend_header_valid']=$blendHeader
            if(-not $blendHeader) {Bad $entry 'invalid_blend_signature' 'BLENDER 3-digit version header missing'}
            if($null -ne $reportJson) {
                $sizeMatches=([long]$reportJson.output_blend_bytes -eq [long]$blendDigest.bytes)
                $entry.checks['blend_size_matches_report']=$sizeMatches
                if(-not $sizeMatches) {
                    Bad $entry 'blend_size_mismatch' 'Existing .blend size differs from recorded Blender report'
                }
                if($null -ne $reportJson.re_audit -and
                    [string]$reportJson.re_audit.existing_blend_sha256_before_after) {
                    $pinned=[string]$reportJson.re_audit.existing_blend_sha256_before_after
                    $same=($pinned -ieq $blendDigest.sha256)
                    $entry.checks['blender_reaudit_immutable_sha256_matches']=$same
                    if(-not $same) {Bad $entry 'blend_sha256_vs_reaudit_mismatch' 'Existing .blend changed since read-only re-audit'}
                } else {
                    Note $entry 'blend_sha256_not_source_pinned' 'BLEND header/length verified, but no independent original SHA-256 stored in schema-2 report'
                }
            }
        }
        if($roofByScene.ContainsKey($scene)) {
            $entry.roof=$roofByScene[$scene]
            if([string]$entry.roof.source_model -ine $model) {
                # The roof manifest is indexed by exact scene ID. A distinct
                # model label on a cross-scene alias is informational, since
                # its XNB/OBJ provenance is independently validated above.
                Note $entry 'roof_model_label_alias' ('Roof label '+$entry.roof.source_model+' versus manifest '+$model)
            }
            if($entry.roof.status -eq 'AWAITING_ORIGINAL_OBJ_EXPORT' -and
                $entry.pipeline_status -eq 'ok_recovered') {
                Note $entry 'roof_candidate_scan_outdated_after_export_recovery' (
                    'Roof candidate manifest predates successful OBJ recovery; no roof scan is evidenced for this recovered scene'
                )
            }
        } else {
            $entry.roof=[PSCustomObject]@{
                status='roof_metadata_not_verified';candidate_count=$null
                candidate_kind='none established';roof_mesh_verified=$false
            }
            if($roofInfo.included) {
                Bad $entry 'roof_scene_absent_from_pinned_manifest' 'No roof metadata for manifest scene'
            }
        }
        if($entry.pipeline_status -eq 'failed_obj' -and $entry.errors.Count -eq 0){
            Bad $entry 'pipeline_failed_obj_even_with_artifacts' 'Historical rebuild status indicates failed OBJ export; current artifacts must be reconciled by exporter owner'
        }
    } catch {
        Bad $entry 'unexpected_verification_exception' ([string]$_)
    }
    $entry.status=if($entry.errors.Count -eq 0){'verified'}else{'failed_closed'}
    $records.Add($entry) | Out-Null
    Write-Output ('VERIFY_SCENE '+$records.Count+'/'+$manifest.Count+' '+$scene+
        ' status='+$entry.status+' errors='+$entry.errors.Count)
}

# Confirm that the manifest and files remained consistent while being read.
$manifestEnd=Read-FileDigest $manifestPath
if($manifestEnd.sha256 -ne $manifestDigest.sha256){
    Global-Issue 'manifest_changed_during_audit' 'Manifest SHA-256 changed during source verification'
}
$rows=@($records.ToArray())
$verifiedRows=@($rows|Where-Object {$_.status -eq 'verified'})
$failedRows=@($rows|Where-Object {$_.status -eq 'failed_closed'})
$uniqueXnb=@($rows|Where-Object {$_.artifacts['xnb'] -ne $null} |
    ForEach-Object {$_.artifacts['xnb'].path.ToUpperInvariant()}|Sort-Object -Unique)
$objectsVerified=@($rows|Where-Object {$_.checks['blender_source_obj_sha256_matches'] -eq $true})
$xnbVerified=@($rows|Where-Object {$_.checks['exporter_xnb_sha256_matches_source'] -eq $true})
$withoutMtl=@($rows|Where-Object {$null -eq $_.artifacts['mtl']})
$withoutObj=@($rows|Where-Object {$null -eq $_.artifacts['obj']})
$withoutBlend=@($rows|Where-Object {$null -eq $_.artifacts['blend']})
$withoutExport=@($rows|Where-Object {$null -eq $_.artifacts['export_json']})
$withoutSchema=@($rows|Where-Object {$null -eq $_.artifacts['blender_report']})
$materialsUndefined=0
$missingDecodedTextureFiles=0
$placeholderScenes=0
$nativeTextureReferences=0
$mapDeclarations=0
$roofReviewScenes=0
$loopHeuristicTotal=0
$preservedOriginalSha=@($rows|Where-Object {
    $_.checks['blender_reaudit_immutable_sha256_matches'] -eq $true
})
foreach($rec in $rows) {
    if($null -ne $rec.mtl_diagnostics) {
        $materialsUndefined += @($rec.mtl_diagnostics.missing_material_definitions).Count
        $missingDecodedTextureFiles += [int]$rec.mtl_diagnostics.referenced_texture_files_missing
        $nativeTextureReferences += [int]$rec.mtl_diagnostics.xnb_texture_references
        $mapDeclarations += [int]$rec.mtl_diagnostics.decoded_texture_map_declarations
        if($rec.mtl_diagnostics.placeholder_materials){$placeholderScenes++}
    }
    if($null -ne $rec.roof -and $rec.roof.status -eq 'REVIEW_REQUIRED'){$roofReviewScenes++}
    if($null -ne $rec.blender_geometry){$loopHeuristicTotal += [int]$rec.blender_geometry.heuristic_open_ceiling_loops}
}

$summary=[PSCustomObject]@{
    requested_scene_rows=$ExpectedSceneCount
    observed_scene_rows=$rows.Count
    verified_scene_rows=$verifiedRows.Count
    failed_closed_scene_rows=$failedRows.Count
    global_issue_count=$globalIssues.Count
    unique_existing_xnb_files=$uniqueXnb.Count
    scenes_with_exporter_source_xnb_hash_match=$xnbVerified.Count
    scenes_with_blender_source_obj_hash_match=$objectsVerified.Count
    scenes_with_blend_sha256_pinned_by_reaudit=$preservedOriginalSha.Count
    scenes_missing_xnb=@($rows|Where-Object {$null -eq $_.artifacts['xnb']}).Count
    scenes_missing_obj=$withoutObj.Count
    scenes_missing_mtl=$withoutMtl.Count
    scenes_missing_export_json=$withoutExport.Count
    scenes_missing_blend=$withoutBlend.Count
    scenes_missing_blender_report=$withoutSchema.Count
    scene_material_definitions_missing=$materialsUndefined
    mtl_placeholder_scenes=$placeholderScenes
    mtl_xnb_texture_reference_mentions=$nativeTextureReferences
    decoded_mtl_texture_map_declarations=$mapDeclarations
    actual_missing_decoded_texture_files=$missingDecodedTextureFiles
    roof_review_required_scene_rows=$roofReviewScenes
    blender_heuristic_open_ceiling_loops_total=$loopHeuristicTotal
    verified_constructed_roofs=0
    completed_without_errors=($rows.Count -eq $ExpectedSceneCount -and
        $globalIssues.Count -eq 0 -and $failedRows.Count -eq 0)
}

$result=[PSCustomObject]@{
    schema_version=1
    created_at_utc=(Get-Date).ToUniversalTime().ToString('o')
    mode='offline_read_only_no_blender'
    source_manifest=$manifestDigest
    expected_pristine_executables=$gameArtifacts
    status_csv=$statusPath
    roof_candidate_metadata=$roofInfo
    validation_policy=@(
        'One entry per original scene manifest row; repeated shared XNB model paths are expected.',
        'Original XNB SHA verified against exporter source_sha256; Blender source OBJ SHA verified against actual OBJ.',
        'MTL newmtl names checked against Blender-verified original OBJ usemtl and exporter roots.',
        'Blender file is NOT opened: header, byte length and optional independent prior re-audit SHA only.',
        'Roof candidate loops and review hypotheses are NOT completed/installed roofs.',
        'Unknown/missing/mismatched required artifacts fail closed; failed history remains visible.'
    )
    global_issues=@($globalIssues.ToArray())
    summary=$summary
    scenes=$rows
}

New-Item -ItemType Directory -Force -Path $resultsRoot | Out-Null
$runId=(Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssfffZ')
$outJson=Join-Path $resultsRoot ('verify_all_scenes_'+$runId+'.json')
$outCsv=Join-Path $resultsRoot ('verify_all_scenes_'+$runId+'.csv')
if((Test-Path -LiteralPath $outJson) -or (Test-Path -LiteralPath $outCsv)) {
    throw 'Run report filename already exists; refusing overwrite'
}
$jsonText=ConvertTo-Json -InputObject $result -Depth 28 -Compress:$false
[IO.File]::WriteAllText($outJson,$jsonText+[Environment]::NewLine,$utf8)
$rows|ForEach-Object {
    [PSCustomObject]@{
        scene=$_.scene; model=$_.model;status=$_.status
        pipeline_status=$_.pipeline_status;artifact_source=$_.artifact_source
        xnb_sha256=if($_.artifacts['xnb']){$_.artifacts['xnb'].sha256}else{''}
        obj_sha256=if($_.artifacts['obj']){$_.artifacts['obj'].sha256}else{''}
        mtl_sha256=if($_.artifacts['mtl']){$_.artifacts['mtl'].sha256}else{''}
        export_json_sha256=if($_.artifacts['export_json']){$_.artifacts['export_json'].sha256}else{''}
        blend_sha256=if($_.artifacts['blend']){$_.artifacts['blend'].sha256}else{''}
        error_count=$_.errors.Count
        errors=(@($_.errors.ToArray()|ForEach-Object{$_.code}) -join ';')
        missing_material_definitions=if($_.mtl_diagnostics){@($_.mtl_diagnostics.missing_material_definitions).Count}else{''}
        source_texture_reference_mentions=if($_.mtl_diagnostics){$_.mtl_diagnostics.xnb_texture_references}else{''}
        actual_texture_map_count=if($_.mtl_diagnostics){$_.mtl_diagnostics.decoded_texture_map_declarations}else{''}
        heuristic_open_ceiling_loops=if($_.blender_geometry){$_.blender_geometry.heuristic_open_ceiling_loops}else{''}
        roof_review_status=if($_.roof){$_.roof.status}else{''}
    }
}|Export-Csv -LiteralPath $outCsv -Encoding UTF8 -NoTypeInformation
Write-Output ('VERIFY_ALL_JSON='+$outJson)
Write-Output ('VERIFY_ALL_CSV='+$outCsv)
Write-Output ('VERIFY_ALL_SUMMARY rows='+$rows.Count+' verified='+$verifiedRows.Count+
    ' failed='+$failedRows.Count+' global_issues='+$globalIssues.Count)
if(-not $summary.completed_without_errors) {exit 1}
exit 0
