# Standalone source-proven, read-only original Magicka 142-scene collision audit.
# Compilation, logs and reports are confined to research/r8_native_collision_all.
[CmdletBinding()]
param([switch]$UseExistingIndependentReport)
$ErrorActionPreference='Stop'
$owned=[IO.Path]::GetFullPath($PSScriptRoot)
$project=[IO.Path]::GetFullPath((Join-Path $owned '..\..'))
$game=[IO.Path]::GetFullPath((Join-Path $project '..'))
$report=Join-Path $owned 'results\all142_native_collision_20261110'
$blender=Join-Path $owned 'results\blender_native_collider_qa_final'
$pinned=Join-Path $owned 'final_verified_sources.tsv'
$physics=Join-Path $owned 'final_verified_meshes.tsv'
$objEvidence=Join-Path $owned 'final_independent_with_obj.tsv'
$summaryPath=Join-Path $report 'summary.json'
$blenderSummaryPath=Join-Path $blender 'summary.json'
$cs=Join-Path $owned 'VerifyNativeCollisionOffline.cs'
$exe=Join-Path $owned 'VerifyNativeCollisionOffline.exe'
$seqDir=Join-Path $owned 'r8_fail3_decode_20261124\final_decode'
$seqCs=Join-Path $owned 'r8_fail3_decode_20261124\VerifySequentialProofOffline.cs'
$seqExe=Join-Path $owned 'r8_fail3_decode_20261124\VerifySequentialProofOffline.exe'
$seqPins=Join-Path $seqDir 'sequential_proof_pins.tsv'
$seqExisting=Join-Path $seqDir 'independent_sequential_proof_final.tsv'
$compiler='C:\Windows\Microsoft.NET\Framework\v2.0.50727\csc.exe'
function Assert([bool]$ok,[string]$detail){if(-not $ok){throw "FAIL_CLOSED: $detail"}}
function Hash([string]$p){Assert (Test-Path -LiteralPath $p -PathType Leaf) "Missing $p";return (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToUpperInvariant()}
function Json([string]$p){return Get-Content -LiteralPath $p -Encoding UTF8 -Raw|ConvertFrom-Json}
$r8=Json $summaryPath
$br=Json $blenderSummaryPath
$manifest=Json (Join-Path $project 'rebuild_all\output\scene_manifest.json')
$sources=@(Import-Csv -LiteralPath $pinned -Delimiter "`t")
$sourceByPath=@{};foreach($x in $sources){Assert (-not $sourceByPath.ContainsKey($x.xnb_path)) "duplicate xnb $($x.xnb_path)";$sourceByPath[$x.xnb_path]=$x}
$sourceOK=@($sources|Where-Object {$_.status -in @('EXACT_10_SLOT_CAMERA_NAV_AND_SHARED_TO_EOF_ZERO_FORCEFIELDS','EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF')})
$sourceFail=@($sources|Where-Object {$_.status -notin @('EXACT_10_SLOT_CAMERA_NAV_AND_SHARED_TO_EOF_ZERO_FORCEFIELDS','EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF')})
$meshes=@(Import-Csv -LiteralPath $physics -Delimiter "`t")
$independent=@(Import-Csv -LiteralPath $objEvidence -Delimiter "`t")
$scene=@(Import-Csv -LiteralPath (Join-Path $report 'scene_native_collision_matrix_142.csv'))
$nativeObjs=@(Get-ChildItem -LiteralPath (Join-Path $owned 'collider_obj_y_up') -File -Filter '*.obj')
$imported=@(Import-Csv -LiteralPath (Join-Path $blender 'imported_meshes_verified.csv'))
$sceneInstances=@(Import-Csv -LiteralPath (Join-Path $report 'physical_mesh_scene_instances.csv'))
$waterCandidates=@(Import-Csv -LiteralPath (Join-Path $report 'water_to_levelmodel_bbox_candidates.csv'))
$sequential=@(Import-Csv -LiteralPath $seqExisting -Delimiter "`t")
Assert (@($manifest).Count -eq 142) 'original scene manifest 142 changed'
Assert ($sources.Count -eq 131) 'not 131 source model XNB'
Assert ($sourceOK.Count -eq 131 -and $sourceFail.Count -eq 0) 'expected 131 strictly proven models and zero fail-closed'
foreach($x in $sourceOK){Assert (@($meshes|Where-Object xnb_path -eq $x.xnb_path).Count -eq 11) "source must have exactly ten slots plus CameraMesh: $($x.xnb_path)"}
Assert ($meshes.Count -eq 131*11) 'each verified XNB must have exactly 10 native slots + one camera'
Assert ($scene.Count -eq 142) 'matrix does not cover all 142 scenes'
Assert ($sceneInstances.Count -eq 142*11) 'scene instances do not cover 142 x 11 slots'
Assert ([int]$r8.scene_rows -eq 142 -and [int]$r8.unique_source_xnb -eq 131 -and [int]$r8.unique_physically_verified_model_xnb -eq 131 -and [int]$r8.unique_fail_closed_model_xnb -eq 0) 'summary source proof counts changed'
Assert ([int]$r8.verified_physical_scene_rows -eq 142 -and [int]$r8.unverified_physical_scene_rows -eq 0) 'summary scene proof counts changed'
Assert (@($scene|Where-Object source_evidence_class -eq 'FULL_NATIVE_SERIALIZED_PHYSICS_10_PLUS_CAMERA').Count -eq 142) 'verified scene rows mismatch'
Assert (@($scene|Where-Object source_evidence_class -eq 'FAIL_CLOSED_UNVERIFIED').Count -eq 0) 'fail-closed scene count mismatch'
Assert ([int]$r8.physics_slot_meshes_scene_rows -eq 1420 -and [int]$r8.nonempty_collision_slots_scene_rows -eq 338 -and [int]$r8.physics_triangles_scene_rows -eq 238191) 'native scene mesh statistics changed'
Assert ([int]$r8.water_scene_instances -eq 91 -and [int]$r8.native_water_collision_instances -eq 83 -and [int]$r8.raw_aabb_water_vs_native_collision_candidate_pairs -eq 189) 'r7 water crosswalk changed'
Assert ($waterCandidates.Count -eq 189) 'water candidate table row count changed'
Assert ((Hash $pinned) -eq $r8.source_collision_tsv_sha256.ToUpperInvariant()) 'final source TSV SHA changed'
Assert ((Hash $physics) -eq $r8.source_collision_mesh_tsv_sha256.ToUpperInvariant()) 'final mesh TSV SHA changed'
Assert ($nativeObjs.Count -eq 131) 'expected 131 read-only collision OBJ exports'
Assert ($independent.Count -eq 131) 'independent source/OBJ report row count changed'
Assert (@($independent|Where-Object verification -eq 'PASS_ORIGINAL_BYTES_AND_NATIVE_GEOMETRY').Count -eq 131) 'independent original byte validation incomplete'
Assert ([int]$br.candidate_verified_xnb -eq 131 -and [int]$br.actually_imported_xnb -eq 131 -and [int]$br.failed_xnb -eq 0) 'Blender imported physics topology incomplete'
Assert ([int]$br.verified_physical_mesh_objects -eq 434 -and $imported.Count -eq 434) 'Blender mesh object count changed'
Assert ([int]$br.source_unreferenced_vertices_discarded_by_blender -eq 124 -and [bool]$br.original_native_y_up_xyz_verified) 'Blender native vertex accounting changed'
Assert (@($imported|Where-Object blender_verification -ne 'SOURCE_TOPOLOGY_MATCH').Count -eq 0) 'Blender verified mesh topology mismatch'
Assert ($sequential.Count -eq 3 -and @($sequential|Where-Object verification -eq 'PASS_INDEPENDENT_PINNED_SECTIONS_MESHES_AND_EOF').Count -eq 3) 'sequential proof report incomplete'
foreach($x in $sequential){Assert ([int]$x.mesh_records_checked -eq 11) "sequential proof must cover eleven meshes: $($x.xnb_path)"}
Assert (@($nativeObjs|Where-Object {$_.DirectoryName -ne (Join-Path $owned 'collider_obj_y_up')}).Count -eq 0) 'OBJ file outside isolated folder'
$objHashByPath=@{};foreach($row in $independent){if($row.obj_path){$objHashByPath[$row.obj_path]=$row.obj_sha256}}
foreach($obj in $nativeObjs){Assert ($objHashByPath.ContainsKey($obj.FullName)) "unregistered OBJ $($obj.FullName)";Assert ((Hash $obj.FullName) -eq $objHashByPath[$obj.FullName]) "OBJ SHA mismatch: $($obj.Name)"}
Assert ((Hash (Join-Path $game 'Magicka.exe')) -eq 'D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3') 'Original Magicka.exe mutated'
Assert ((Hash (Join-Path $game 'PolygonHead.dll')) -eq 'AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8') 'Original PolygonHead.dll mutated'
Assert ((Hash (Join-Path $game 'JigLibX.dll')) -eq '0F5421168E07F3511FF3F91F07F1420AA0648210579EBBA39138B283963CF66B') 'Original JigLibX.dll mutated'
Assert ((Hash (Join-Path $project 'rebuild_all\output\scene_manifest.json')) -eq $r8.original_scene_manifest_sha256.ToUpperInvariant()) 'Original scene manifest changed'

$time=(Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssfffZ')
$nativeOutput=Join-Path $owned ('independent_recheck_'+$time+'.tsv')
if(-not $UseExistingIndependentReport){
    Assert (Test-Path -LiteralPath $compiler) '32-bit CLR2.0 compiler missing'
    & $compiler /nologo /platform:x86 /target:exe ("/out:"+$exe) $cs
    Assert ($LASTEXITCODE -eq 0) 'independent C# source compiler failed'
    & $exe $pinned $physics $nativeOutput
    Assert ($LASTEXITCODE -eq 0) 'independent C# original XNB validation failed'
    $verify=@(Import-Csv -LiteralPath $nativeOutput -Delimiter "`t")
    Assert ($verify.Count -eq 131) 'independent rerun did not verify original 131 XNB'
    Assert (@($verify|Where-Object verification -eq 'PASS_ORIGINAL_BYTES_AND_NATIVE_GEOMETRY').Count -eq 131) 'independent rerun missing verified original geometry'
}else{
    # This flag skips the costly all-131 reread but still rehashes all OBJ and original binaries.
    $nativeOutput=$objEvidence
}
$seqOutput=Join-Path $owned ('independent_sequential_recheck_'+$time+'.tsv')
& $compiler /nologo /platform:x86 /target:exe ("/out:"+$seqExe) $seqCs
Assert ($LASTEXITCODE -eq 0) 'sequential proof C# source compiler failed'
& $seqExe $seqPins $physics $seqOutput
Assert ($LASTEXITCODE -eq 0) 'independent sequential source-pinned proof failed'
$seqRerun=@(Import-Csv -LiteralPath $seqOutput -Delimiter "`t")
Assert ($seqRerun.Count -eq 3 -and @($seqRerun|Where-Object verification -eq 'PASS_INDEPENDENT_PINNED_SECTIONS_MESHES_AND_EOF').Count -eq 3) 'independent sequential rerun incomplete'
Assert (@($seqRerun|ForEach-Object {[int]$_.mesh_records_checked}|Measure-Object -Sum).Sum -eq 33) 'independent sequential rerun mesh count changed'
$result=[ordered]@{
    schema=2;validated_at_utc=(Get-Date).ToUniversalTime().ToString('o');mode='offline_original_sha_revalidated_no_game';
    scene_rows=142;source_xnb_count=131;verified_models=131;unverified_models=0;
    verified_scene_rows=142;unverified_scene_rows=0;verified_native_slot_records=$meshes.Count;
    scene_instance_slot_records=$sceneInstances.Count;nonempty_collision_slots_scene_rows=[int]$r8.nonempty_collision_slots_scene_rows;
    collider_obj_sha_verified=$nativeObjs.Count;blender_imported_native_meshes=$imported.Count;
    blender_import_failures=[int]$br.failed_xnb;physical_water_bbox_candidate_pairs=[int]$r8.raw_aabb_water_vs_native_collision_candidate_pairs;
    sequential_root_to_eof_proofs=$seqRerun.Count;sequential_mesh_records_checked=33;
    unverified=@();
    validated_summary_sha256=Hash $summaryPath;validated_blender_summary_sha256=Hash $blenderSummaryPath;
    source_code_sha256=Hash $cs;compiled_independent_verifier_sha256=Hash $exe;
    sequential_source_code_sha256=Hash $seqCs;compiled_sequential_verifier_sha256=Hash $seqExe;
    independent_verification_tsv=$nativeOutput;independent_sequential_verification_tsv=$seqOutput;
    completed_without_errors=$true;
}
$output=Join-Path $report ('validation_'+$time+'.json')
$utf8=New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText($output,(ConvertTo-Json $result -Depth 8)+[Environment]::NewLine,$utf8)
Write-Host 'PASS native XNB 131/131 exact, zero fail-closed, 1441 source slot records'
Write-Host 'PASS 142/142 scenes physically verified, all 142 cataloged'
Write-Host 'PASS 131 OBJ SHA and 434 Blender-imported source-topology matches'
Write-Host 'PASS three sequential LevelModel root-to-EOF proofs, 33 mesh records'
Write-Host 'PASS original Magicka/PolygonHead/JigLibX hashes; no collision mutation'
Write-Host ('VERIFIED_REPORT '+$output)
