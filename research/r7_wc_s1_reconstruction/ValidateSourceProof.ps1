[CmdletBinding()]
param([string]$GeometryReport='')
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=$PSScriptRoot
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$manifest=Get-Content -LiteralPath (Join-Path $here 'source_proof_manifest.json') -Raw -Encoding UTF8|ConvertFrom-Json
function Assert([bool]$condition,[string]$why){if(-not $condition){throw ('FAIL_CLOSED '+$why)}}
function VerifySha([string]$file,[string]$hash){
  Assert (Test-Path -LiteralPath $file -PathType Leaf) ('not found '+$file)
  $calculated=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
  Assert ($calculated -ceq $hash.ToLowerInvariant()) ('sha changed '+$file)
  return $calculated
}
function ReadReport([string]$p){return (Get-Content -LiteralPath $p -Raw -Encoding UTF8|ConvertFrom-Json)}

Assert ($manifest.schema -ceq 'magicka.r7_wc_s1_reconstruction.source_proof.v1') 'unknown candidate provenance schema'
Assert ($manifest.status -ceq 'FAIL_CLOSED_NO_VERIFIED_SOURCE_BOUNDED_RENDER_DEPTH_ROOF') 'roof unexpectedly promoted'
Assert ($null -eq $manifest.candidate_bin -and $manifest.approved_roof_triangles -eq 0 -and $manifest.approved_for_runtime -eq $false) 'unauthorized MENC publication'
Assert ($manifest.read_only_offline_research_only -eq $true -and $manifest.new_collision -eq $false) 'original game mutation implied'
[void](VerifySha (Join-Path $game $manifest.source_xnb) $manifest.source_xnb_sha256)
[void](VerifySha (Join-Path $game $manifest.source_obj) $manifest.source_obj_sha256)
[void](VerifySha (Join-Path $game $manifest.source_blend) $manifest.source_blend_sha256)
[void](VerifySha (Join-Path $game 'PolygonHead.dll') $manifest.native_polygonhead_dll_sha256)
[void](VerifySha (Join-Path $mod 'rebuild_all/enclosures/manual_review_wc_s1/wc_s1_local_ceiling_review.bin') $manifest.rejected_pilot_roof_sha256)

foreach($property in $manifest.reports.PSObject.Properties){
  $file=Join-Path $here $property.Name
  [void](VerifySha $file ([string]$property.Value))
}
$geo=if([string]::IsNullOrWhiteSpace($GeometryReport)){ReadReport (Join-Path $here 'source_aperture_audit.json')}else{ReadReport $GeometryReport}
Assert ($geo.status -ceq 'SOURCE_GEOMETRY_PROBED_NATIVE_MATERIAL_AND_DEPTH_UNVERIFIED') 'geometry status'
Assert ($geo.source_SHA256.xnb -ceq $manifest.source_xnb_sha256 -and $geo.source_SHA256.obj -ceq $manifest.source_obj_sha256) 'geometry source identity'
Assert ($geo.visible_root_mesh_count -eq 119 -and $geo.visible_faces -eq 49632 -and $geo.native_xnb_hidden_root69_excluded_from_render_geometry -eq $true) 'native scene visibility'
Assert ($geo.rays.total -eq 1944 -and $geo.rays.miss -eq 1480 -and $geo.rays.hit -eq 464) 'original 9 eyes ray audit changed'
Assert (@($geo.rays.eyes).Count -eq 9) 'nine eyes required'
foreach($eye in $geo.rays.eyes){
  Assert ($eye.rays_tested -eq 216 -and $eye.geometry_miss_by_pitch.'85' -eq 36) ('unverified overhead native coverage '+$eye.locator)
  Assert ($eye.native_opacity_at_eye -ceq 'FAIL_CLOSED_UNVERIFIED') ('premature floor opacity promotion '+$eye.locator)
}
$starts=@($geo.rays.eyes|Where-Object {$_.locator -match '^start[0-3]$'})
Assert ($starts.Count -eq 4) 'source start eye count'
foreach($e in $starts){
  Assert ($e.source_floor_root -eq 119 -and $e.source_floor_diffuse0 -ceq 'Object/Structure/table_chair00_0.xnb') ('start floor material mismatch '+$e.locator)
  Assert ($e.architectural_roots_80_to_91_downward_geometry_probe.root -ceq 'root_0081_visible') ('original architectural floor probe changed '+$e.locator)
}
Assert ($geo.old_two_triangle_roof_boundary.status -ceq 'REJECTED_AS_SOURCE_UNSUPPORTED') 'old roof candidate status'
Assert ($geo.old_two_triangle_roof_boundary.edge_count -eq 4 -and $geo.old_two_triangle_roof_boundary.samples_total -eq 36) 'roof boundary sampling changed'
Assert ($geo.old_two_triangle_roof_boundary.nearest_native_stone_wall_min_distance -gt 4.3) 'roof is not source-wall attached'

$roofManifest=ReadReport (Join-Path $mod 'rebuild_all/ceilings/all142_complete_blender/roof_candidate_manifest.json')
$roof=@($roofManifest.models|Where-Object {$_.model -ceq 'wc_s1'})
Assert ($roof.Count -eq 1 -and $roof[0].geometry_diagnostics.closed_rim_cycles -eq 10 -and $roof[0].geometry_diagnostics.candidate_count -eq 0 -and $roof[0].geometry_diagnostics.size_planarity_simple_pass -eq 0) 'source wall rim topology changed'

$tex=ReadReport (Join-Path $here 'texture_alpha_audit.json')
Assert ($tex.status -ceq 'DECODED_DIFFUSE0_TEXTURE_ALPHA_VERIFIED_NATIVE_PS_DEPTH_UNVERIFIED') 'texture validation status'
Assert ($tex.source_xnb_sha256 -ceq $manifest.source_xnb_sha256 -and $tex.unique_original_diffuse0_textures -eq 8 -and @($tex.roots).Count -eq 16) 'texture sources roots/texture count'
$furniture=@($tex.textures|Where-Object {$_.source_relative_from_levels_textures -ceq 'Object/Structure/table_chair00_0.xnb'})
Assert ($furniture.Count -eq 1 -and $furniture[0].minimum_alpha -eq 0 -and $furniture[0].maximum_alpha -eq 255 -and $furniture[0].pixels_under_128 -eq 15140) 'native furniture texture alpha mismatch'
$other=@($tex.textures|Where-Object {$_.source_relative_from_levels_textures -cne 'Object/Structure/table_chair00_0.xnb'})
Assert ($other.Count -eq 7) 'expected seven non-furniture textures'
foreach($t in $other){Assert ($t.minimum_alpha -eq 255 -and $t.maximum_alpha -eq 255 -and $t.pixels_under_128 -eq 0) ('native diffuse0 texture alpha changed '+$t.source_relative_from_levels_textures)}

$uv=ReadReport (Join-Path $here 'floor_uv_alpha_diagnostic.json')
Assert ($uv.status -ceq 'ORIGINAL_FLOOR_UV_SOURCE_TRACED_BUT_NATIVE_PASSES_UNVERIFIED' -and @($uv.source_faces).Count -eq 4) 'UV source tracing not verified'
foreach($f in $uv.source_faces){
  Assert ($f.barycentric_inside_triangle -eq $true -and $f.plane_distance -lt 0.00001) ('source start face/UV mismatch '+$f.locator)
  Assert ($f.decoded_alpha_possible_nearest_samples.nearest_wrap_vflip_False.alpha_byte_approx -eq 0 -and $f.decoded_alpha_possible_nearest_samples.nearest_wrap_vflip_True.alpha_byte_approx -eq 255) ('different sampler orientation needs investigation '+$f.locator)
  Assert ($f.shader_and_texture_sampler_unverified -eq $true) ('premature native sampler proof '+$f.locator)
}
$fx=ReadReport (Join-Path $here 'shader_binding_audit.json')
Assert ($fx.status -ceq 'FX2_TECHNIQUE_STRINGS_AND_SHADER_PROGRAM_SHA_PROVEN_PASS_BINDING_UNVERIFIED') 'shader status'
Assert ($fx.native_polygonhead_dll_sha256 -ceq $manifest.native_polygonhead_dll_sha256) 'native shader assembly mismatch'
Assert ($fx.native_scene_material_technique -eq 0 -and $fx.native_scene_depth_technique -eq 4 -and $fx.techniques_with_native_shader_pass_binding_proven -eq 0) 'native shader pass unresolved'
Assert (@($fx.shader_variants).Count -eq 2 -and @($fx.shader_variants[0].shader_programs).Count -eq 7 -and @($fx.shader_variants[1].shader_programs).Count -eq 7) 'unknown FX2 native shader variants'
foreach($b in $fx.shader_variants){Assert ($b.exact_technique_to_pass_shader_binding_proven -eq $false) 'shader mapping promotion unsupported'}

Assert ($manifest.roof_rims_passing_source_geometry_safety -eq 0 -and $manifest.native_technique_pixel_shader_pass_binding_verified -eq $false -and $manifest.native_depth_technique_pixel_shader_pass_binding_verified -eq $false -and $manifest.original_alpha_material_sample_path_verified -eq $false) 'release criterion bypass'
$candidates=@(Get-ChildItem -LiteralPath $here -File|Where-Object {$_.Extension -eq '.bin' -or $_.Extension -eq '.menc'})
Assert ($candidates.Count -eq 0) 'unapproved candidate binary present in research folder'

$result=[ordered]@{
  status='PASS_SOURCE_PROOF_FAIL_CLOSED_NO_MENC_CANDIDATE'
  original_source_sha_verified=$true
  root69_originally_hidden_and_excluded=$true
  nine_native_marker_camera_probes=$geo.rays.eyes.Count
  original_geometry_rays=$geo.rays.total
  original_geometry_misses=$geo.rays.miss
  all_nine_85deg_upward_uncovered=$true
  stone_wall_min_distance_to_old_roof=$geo.old_two_triangle_roof_boundary.nearest_native_stone_wall_min_distance
  original_start_floor_furniture_hits=4
  separate_architectural_roots80_to91_support_hits=4
  source_native_texture_xnb_png_sha_verified_roots=16
  original_furniture_source_texture_transparent_pixels=$furniture[0].pixels_under_128
  native_fx2_shader_programs_sha_verified=14
  native_technique_to_pixel_program_binding_proven=$false
  native_depth_shader_opacity_proven=$false
  playable_collision_and_apertures_proven=$false
  approved_new_geometry_triangles=0
  candidate_bin=$null
  game_launch_or_stage_mutation=$false
}
[IO.File]::WriteAllText((Join-Path $here 'validation_report.json'),($result|ConvertTo-Json -Depth 10),(New-Object Text.UTF8Encoding($false)))
Write-Output 'PASS_SOURCE_PROOF_FAIL_CLOSED_NO_MENC_CANDIDATE'
