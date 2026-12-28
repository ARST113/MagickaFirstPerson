# Consolidate current source-verified, actual-Blender, diffuse0 and room
# reconstruction statuses into a per-XML-scene matrix. Read-only inputs.
[CmdletBinding()]
param([string]$OutputDir='')
$ErrorActionPreference='Stop'
$here=(Resolve-Path -LiteralPath $PSScriptRoot).Path
$mod=(Resolve-Path (Join-Path $here '..\..')).Path
$rebuild=Join-Path $mod 'rebuild_all'
$progress=Get-Content (Join-Path $rebuild 'enclosures\rooms_20261109\scene_progress_142.json') -Raw|ConvertFrom-Json
$verifyPath=Join-Path $rebuild 'verification\results\verify_all_scenes_20261110T184453083Z.json'
$verify=Get-Content -LiteralPath $verifyPath -Raw|ConvertFrom-Json
$blenderRows=@(Import-Csv -LiteralPath (Join-Path $here 'all142_actual_blender_open_20261110\all_scenes.csv'))
if(!$OutputDir){$OutputDir=Join-Path $here 'assembled_142'}
$OutputDir=(Resolve-Path -LiteralPath $OutputDir).Path
if(@($verify.scenes).Count -ne 142 -or @($progress.scenes).Count -ne 142 -or $blenderRows.Count -ne 142){
    throw 'Source/blender datasets must each contain 142 records'
}
function Key([string]$s){$s.Replace('\','/').ToLowerInvariant()}
$vmap=@{};foreach($v in $verify.scenes){$vmap[(Key $v.scene)]=$v}
$bmap=@{};foreach($v in $blenderRows){$bmap[(Key $v.scene)]=$v}
$out=New-Object 'System.Collections.Generic.List[object]'
foreach($r in @($progress.scenes|Sort-Object scene)) {
    $key=Key ([string]$r.scene)
    if(!$vmap.ContainsKey($key) -or !$bmap.ContainsKey($key)){throw "Missing evidence $key"}
    $v=$vmap[$key];$b=$bmap[$key]
    if($v.status -ne 'verified' -or $b.source_status -ne 'verified' -or
       $b.materialized_status -ne 'verified' -or [int]$b.missing_texture_files -ne 0) {
        throw "Source/Blender quality regression $key"
    }
    $rel=([string]$r.scene -replace '\.xml$','')
    $matPath=Join-Path $rebuild ('materialized\reports\'+$rel+'.materials.json')
    $mat=Get-Content -LiteralPath $matPath -Raw|ConvertFrom-Json
    if($mat.status -ne 'ok' -or !$mat.readback_saved_blend_passed -or
       !$mat.all_linked_images_exist_and_uv_verified){throw "Material provenance failed $key"}
    $class=if($r.indoor -eq $true){'INTERIOR'}elseif($r.indoor -eq $false){'OUTDOOR'}else{'UNCLASSIFIED'}
    $note=if($mat.animated_static_first_frame_only){
        'animated LevelPart: static first-frame Blender reconstruction only'
    }elseif([int]$v.exporter_geometry.exported_triangles -lt 10){
        'very low source-static face count; native scene completeness unverified'
    }elseif($class -eq 'INTERIOR'){
        'interior source retained; roof/portals/native alpha and collision not approved'
    }elseif($class -eq 'UNCLASSIFIED'){
        'XML indoor flag absent; classify before outdoor assumptions'
    }else{'native deferred shaders and full live FPS traversal unverified'}
    $out.Add([pscustomobject]@{
        scene=$key
        model=[string]$r.model
        indoor_class=$class
        inventory_state=[string]$r.status
        model_xnb_sha256=$v.artifacts.xnb.sha256
        model_obj_sha256=$v.artifacts.obj.sha256
        source_static_triangles=[int]$v.exporter_geometry.exported_triangles
        original_blender_faces=[int]$v.blender_geometry.imported_face_count
        source_mesh_preserved='PASS'
        source_blend_opened='PASS'
        materialized_blend_opened='PASS'
        textured_diffuse0_materials=[int]$mat.materialized_diffuse0_count
        unlinked_diffuse0_materials=[int]$mat.unlinked_diffuse0_count
        missing_texture_files=[int]$b.missing_texture_files
        source_image_nodes=[int]$b.texture_nodes
        topology_open_ceiling_candidates=[int]$v.blender_geometry.heuristic_open_ceiling_loops
        topology_candidate_is_approved_roof=$false
        animated_static_first_frame_only=[bool]$mat.animated_static_first_frame_only
        experimental_reconstructed_blend_present=![string]::IsNullOrEmpty([string]$r.reconstructed_blend)
        native_shader_approved=$false
        verified_gameplay=$false
        production_menc_enabled=$false
        findings=$note
    })
}
if($out.Count -ne 142){throw 'Output records mismatch'}
$rows=$out.ToArray()
$rows|Export-Csv -LiteralPath (Join-Path $OutputDir 'quality_matrix_142.csv') -NoTypeInformation -Encoding UTF8
$metadata=[ordered]@{
    produced_at_utc=[DateTime]::UtcNow.ToString('o')
    source_verified_scenes=142
    actual_blender_open_scenes=142
    materialized_scenes=142
    scene_records=$rows
    caveat='Topological candidates are not source-verified native roofs. Not a release/engine installation.'
    game_started=$false
}
$metadata|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $OutputDir 'quality_matrix_142.json') -Encoding UTF8
$group=$rows|Group-Object inventory_state|Select-Object Name,Count
Write-Output 'QUALITY_MATRIX_142_PASS'
$group|Format-Table -AutoSize
Write-Output ('NO_IMAGE_NODES='+@($rows|Where-Object {[int]$_.textured_diffuse0_materials -eq 0}).Count)
