param([switch]$CompileRuntime,[string]$ManifestPath='')

$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=$PSScriptRoot
$mod=(Resolve-Path -LiteralPath (Join-Path $here '../..')).Path
$game=(Resolve-Path -LiteralPath (Join-Path $mod '..')).Path
$enc=Join-Path $mod 'rebuild_all/enclosures'
$check=if([string]::IsNullOrWhiteSpace($ManifestPath)){Join-Path $here 'qa_candidate_manifest.json'}else{$ManifestPath}
$manifest=Get-Content -LiteralPath $check -Raw -Encoding UTF8 | ConvertFrom-Json

function Assert([bool]$p,[string]$msg) { if(-not $p){throw ('FAIL_CLOSED '+$msg)} }
function Verify([string]$path,[string]$sha) {
    Assert (Test-Path -LiteralPath $path -PathType Leaf) ('missing '+$path)
    $actual=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    Assert ($actual -ceq $sha.ToLowerInvariant()) ('SHA changed '+$path)
    return $actual
}

Assert ($manifest.schema -ceq 'magicka.r7_geometry.wc_s1.handoff.v1') 'schema mismatch'
Assert ($manifest.status -ceq 'FAIL_CLOSED_NO_SOURCE_BOUNDED_RENDER_DEPTH_VERIFIED_ROOF' -and $null -eq $manifest.candidate_binary -and $manifest.approved_triangles -eq 0 -and $manifest.candidate_is_installable -eq $false) 'unapproved mesh promotion'
[void](Verify (Join-Path $game $manifest.source_xnb) $manifest.source_xnb_sha256)
[void](Verify (Join-Path $game $manifest.source_obj) $manifest.source_obj_sha256)
[void](Verify (Join-Path $enc 'rooms_20261109/wc_s1/wc_s1_reconstruction.bin') $manifest.rejected_full_room_menc_sha256)
[void](Verify (Join-Path $enc 'manual_review_wc_s1/wc_s1_local_ceiling_review.bin') $manifest.rejected_two_triangle_roof_sha256)

$roofs=Get-Content -LiteralPath (Join-Path $mod 'rebuild_all/ceilings/all142_complete_blender/roof_candidate_manifest.json') -Raw|ConvertFrom-Json
$wc=@($roofs.models|Where-Object {$_.model -ceq 'wc_s1'})
Assert ($wc.Count -eq 1 -and $wc[0].status -ceq 'SCANNED_NO_SAFE_RIM') 'wc_s1 roof status changed'
Assert ($wc[0].geometry_diagnostics.closed_rim_cycles -eq 10 -and $wc[0].geometry_diagnostics.size_planarity_simple_pass -eq 0 -and $wc[0].geometry_diagnostics.candidate_count -eq 0) 'source roof topology requires new review'

$roofReview=Get-Content -LiteralPath (Join-Path $enc 'manual_review_wc_s1_roof_validation/roof_source_mesh_intersections.json') -Raw|ConvertFrom-Json
Assert ($roofReview.candidate_roof_crossed_by_source_faces -eq 0 -and $roofReview.roof_triangles -eq 2) 'old two-triangle roof review changed'
$roofReadme=Get-Content -LiteralPath (Join-Path $enc 'manual_review_wc_s1_roof_validation/README_RU.md') -Raw -Encoding UTF8
Assert ($roofReadme.Contains('REJECTED_AS_SOURCE_UNSUPPORTED')) 'old roof rejection missing'

$pre=Get-Content -LiteralPath (Join-Path $enc 'auto_eye_clearance_preflight/results_final/summary.json') -Raw|ConvertFrom-Json
$wcEyes=@($pre.scene_reports|Where-Object {$_.scene -ceq 'WizardCastle/wc_s1.xml'})
Assert ($wcEyes.Count -eq 1 -and $wcEyes[0].source_locators -eq 9 -and $wcEyes[0].floor_opacity_unverified -eq 9) 'wc_s1 eyes changed'
$opacity=Get-Content -LiteralPath (Join-Path $enc 'native_floor_opacity_47/validation_report.json') -Raw|ConvertFrom-Json
Assert ($opacity.status -ceq 'PASS_SOURCE_VERIFIED_FAIL_CLOSED_OPACITY' -and $opacity.shader_pass_direct_bindings_proven -eq 0 -and $opacity.strict_opaque_promotions -eq 0) 'runtime opacity proof changed'

$flags=(Get-Content -LiteralPath (Join-Path $enc 'native_effect_flags.json') -Raw|ConvertFrom-Json).wc_s1.roots
foreach($id in @('44','47','49','50','51','52','81')) {
  $f=$flags.$id
  Assert ($null -ne $f -and $f.additive -eq $false -and $f.alpha_disabled -eq $false -and $f.alpha_mask -eq $false) ('legacy donor needs explicit render-depth verification: '+$id)
}

$sourceGate=Join-Path $mod 'src/SceneEnclosureSource.cs'
$sourceDraw=Join-Path $mod 'src/SceneEnclosureGeometry.cs'
$build=Join-Path $here 'offline_validation'
if(-not (Test-Path -LiteralPath $build)){New-Item -ItemType Directory -Path $build -ErrorAction Stop|Out-Null}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v2.0.50727/csc.exe'
Assert (Test-Path -LiteralPath $compiler -PathType Leaf) 'missing C# v2 compiler'
$gate=Join-Path $build 'GeometryGateRegression.exe'
& $compiler /nologo /target:exe /platform:x86 ('/out:'+$gate) $sourceGate (Join-Path $here 'GeometryGateRegression.cs')
Assert ($LASTEXITCODE -eq 0) 'gate regression compilation failed'
& $gate $game
Assert ($LASTEXITCODE -eq 0) 'source gate tests failed'

$runtimeHash=$null
if($CompileRuntime){
  $xna=Join-Path $env:WINDIR 'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
  $xnaGame=Join-Path $env:WINDIR 'assembly/GAC_32/Microsoft.Xna.Framework.Game/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.Game.dll'
  $dll=Join-Path $build 'MagickaFirstPerson.r7_compile_only.dll'
  $argsList=@('/nologo','/target:library','/platform:x86',('/out:'+$dll),('/reference:'+(Join-Path $game 'Magicka.exe')),('/reference:'+(Join-Path $game 'PolygonHead.dll')),('/reference:'+(Join-Path $game 'JigLibX.dll')),('/reference:'+$xna),('/reference:'+$xnaGame))
  foreach($name in @('RuntimeHooks.cs','SpaceJumpBridge.cs','RenderResourceSlot.cs','LevelGeometryOverlay.cs','RelativeMouseInput.cs','SceneEnclosureGeometry.cs','SceneEnclosureSource.cs','LocomotionOwnership.cs','VertexLayout.cs','SkyBackground.cs','HandsOverlay.cs')){$argsList+=(Join-Path $mod ('src/'+$name))}
  & $compiler @argsList
  Assert ($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath $dll)) 'offline runtime compile failed'
  $runtimeHash=(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash.ToLowerInvariant()
}

$result=[ordered]@{
  status='PASS_RUNTIME_QUARANTINE_AND_SOURCE_PROVENANCE_FAIL_CLOSED';
  wc_s1_overlay_approved=$false;
  playable_room_completed=$false;
  source_xnb_sha256=$manifest.source_xnb_sha256;
  source_obj_sha256=$manifest.source_obj_sha256;
  old_full_room_menc_sha256=$manifest.rejected_full_room_menc_sha256;
  old_roof_menc_sha256=$manifest.rejected_two_triangle_roof_sha256;
  native_shader_and_depth_pass_proven=$false;
  closed_roof_rims_passing=$wc[0].geometry_diagnostics.size_planarity_simple_pass;
  tested_affine_eyes_with_unverified_opacity=$wcEyes[0].floor_opacity_unverified;
  runtime_csc2_compile_only_sha256=$runtimeHash;
  geometry_src_sha256=(Get-FileHash -LiteralPath $sourceDraw -Algorithm SHA256).Hash.ToLowerInvariant();
  source_src_sha256=(Get-FileHash -LiteralPath $sourceGate -Algorithm SHA256).Hash.ToLowerInvariant();
  no_game_started=$true;
  no_staging_performed=$true
}
$output=Join-Path $here 'validation_report.json'
[IO.File]::WriteAllText($output,($result|ConvertTo-Json -Depth 7)+[Environment]::NewLine,(New-Object Text.UTF8Encoding($false)))
$result|ConvertTo-Json -Depth 7
