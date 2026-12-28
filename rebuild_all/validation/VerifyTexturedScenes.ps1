<#
Independent read-only audit of all 142 SEPARATELY materialized Blender scenes.
Checks all output/source .blend SHA, image links and original native Texture2D
provenance. Does not run Blender or edit installed game files.

Report under validation/results; aborts with code 2 when any required scene is
missing or has failed validation, while still writing all per-scene statuses.
#>
[CmdletBinding()]
param([string]$GameRoot='')
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(!$GameRoot){$GameRoot=[IO.Path]::GetFullPath((Join-Path $root '..\..'))}
$GameRoot=[IO.Path]::GetFullPath($GameRoot)
$materialRoot=Join-Path $root 'materialized'
$gameXnbRoot=Join-Path $GameRoot 'Content'
$pngRoot=Join-Path $root 'textures'
$sourceBlendRoot=Join-Path $root 'output\blender_scenes'
$manifest=Join-Path $root 'output\scene_manifest.json'
$outputDir=Join-Path $PSScriptRoot 'results'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null

function Inside([string]$value,[string]$directory){
    try {
        $f=[IO.Path]::GetFullPath($value)
        $p=[IO.Path]::GetFullPath($directory).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
        return $f.StartsWith($p,[StringComparison]::OrdinalIgnoreCase)
    } catch { return $false }
}
$cache=@{}
function Digest([string]$file){
    if(!(Test-Path -LiteralPath $file -PathType Leaf)){return ''}
    $f=[IO.Path]::GetFullPath($file)
    if(!$cache.ContainsKey($f)){$cache[$f]=(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant()}
    return $cache[$f]
}
function Assert-That([bool]$test,[string]$issue,[System.Collections.Generic.List[string]]$errors){
    if(!$test){$errors.Add($issue)|Out-Null}
}

$source=@(Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json | ForEach-Object {$_})
if($source.Count -ne 142){throw 'Source manifest must have exactly 142 scene entries'}
$records=New-Object 'System.Collections.Generic.List[object]'
$allErrors=0
$linkedCount=0
$unlinkedCount=0
$uniquePng=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$t0Snapshots=0
foreach($scene in $source){
    $rel=([string]$scene.scene -replace '\.xml$','')
    $src=Join-Path $sourceBlendRoot ($rel+'.blend')
    $out=Join-Path $materialRoot ('scenes\'+$rel+'.blend')
    $file=Join-Path $materialRoot ('reports\'+$rel+'.materials.json')
    $srcQA=Join-Path $root ('output\blender_reports\'+$rel+'.json')
    $errors=New-Object 'System.Collections.Generic.List[string]'
    Assert-That (Inside $src $sourceBlendRoot) 'src_blend_outside_source_root' $errors
    Assert-That (Inside $out $materialRoot) 'output_blend_outside_material_root' $errors
    Assert-That (Inside $file $materialRoot) 'report_outside_material_root' $errors
    Assert-That (Test-Path -LiteralPath $src -PathType Leaf) 'missing_original_blend' $errors
    Assert-That (Test-Path -LiteralPath $out -PathType Leaf) 'missing_materialized_blend' $errors
    Assert-That (Test-Path -LiteralPath $file -PathType Leaf) 'missing_material_report' $errors
    Assert-That (Test-Path -LiteralPath $srcQA -PathType Leaf) 'missing_original_import_report' $errors
    $scLinked=0;$scUnlinked=0;$t0=$false
    if($errors.Count -eq 0){
        try{
            $j=Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json
            $qa=Get-Content -LiteralPath $srcQA -Raw -Encoding UTF8 | ConvertFrom-Json
            Assert-That ($j.schema -eq 'magicka-materialized-diffuse0-v1' -and $j.status -eq 'ok') 'invalid_material_report_schema_or_status' $errors
            Assert-That ([string]::Equals($j.input_blend.path,$src,[StringComparison]::OrdinalIgnoreCase)) 'original_blend_path_mismatch' $errors
            Assert-That ([string]::Equals($j.output_blend.path,$out,[StringComparison]::OrdinalIgnoreCase)) 'materialized_blend_path_mismatch' $errors
            Assert-That ((Digest $src) -eq $j.input_blend.sha256) 'original_blend_sha_mismatch' $errors
            Assert-That ((Digest $out) -eq $j.output_blend.sha256) 'materialized_blend_sha_mismatch' $errors
            Assert-That ($j.input_blend.sha256 -eq $j.original_blend_sha256_unchanged) 'source_blend_immutability_claim_wrong' $errors
            Assert-That ($j.saved_geometry_identical_to_source_by_counts -eq $true) 'geometry_counts_changed_by_materialization' $errors
            Assert-That ($j.readback_saved_blend_passed -eq $true) 'reopened_blend_qa_not_passed' $errors
            Assert-That ($j.all_linked_images_exist_and_uv_verified -eq $true) 'image_link_or_uv_qa_not_passed' $errors
            Assert-That ($j.source_geometry.faces -eq $qa.imported_scene.mesh_faces) 'source_face_count_mismatch' $errors
            Assert-That ($j.source_geometry.meshes -eq $qa.imported_scene.mesh_object_count) 'source_object_count_mismatch' $errors
            Assert-That ($j.exported_material_count -eq @($j.materials).Count) 'material_count_mismatch' $errors
            $scLinked=@($j.materials|Where-Object {$_.linked -eq $true}).Count
            $scUnlinked=@($j.materials|Where-Object {$_.linked -ne $true}).Count
            Assert-That ($scLinked -eq [int]$j.materialized_diffuse0_count -and $scUnlinked -eq [int]$j.unlinked_diffuse0_count) 'linked_material_count_mismatch' $errors
            foreach($mat in $j.materials){
                if(!$mat.linked){continue}
                $diff=$mat.diffuse0
                $xnb=[string]$diff.source_xnb
                $png=[string]$diff.decoded_png
                Assert-That (Inside $xnb $gameXnbRoot) ('native_texture_outside_game_content:'+ $mat.material) $errors
                Assert-That (Inside $png $pngRoot) ('png_outside_extracted_folder:'+ $mat.material) $errors
                if((Inside $xnb $gameXnbRoot) -and (Inside $png $pngRoot)){
                    Assert-That ((Digest $xnb) -eq $diff.source_sha256) ('native_texture_sha_mismatch:'+ $mat.material) $errors
                    Assert-That ((Digest $png) -eq $diff.png_sha256) ('png_sha_mismatch:'+ $mat.material) $errors
                    if($diff.source_sha256 -and $diff.png_sha256){$uniquePng.Add($png)|Out-Null}
                }
            }
            $t0=[bool]$j.animated_static_first_frame_only
            if($t0){
                Assert-That ($rel -eq 'Highlands\hl_s2' -and $scLinked -eq 0 -and $scUnlinked -eq 15) 'animated_scene_unverified_material_policy' $errors
            }
        }catch{
            $errors.Add('exception:'+ $_.Exception.Message)|Out-Null
        }
    }
    if(!$errors.Count){$linkedCount+=$scLinked;$unlinkedCount+=$scUnlinked;if($t0){$t0Snapshots++}}else{$allErrors++}
    $records.Add([pscustomobject]@{
        scene=$scene.scene;status=$(if(!$errors.Count){'verified'}else{'failed_closed'});
        original_blend=$src;materialized_blend=$out;materials_linked=$scLinked;
        materials_unlinked=$scUnlinked;first_frame_animated_snapshot=$t0;
        errors=@($errors.ToArray())
    })|Out-Null
}
$tot=[pscustomobject]@{
    schema_version=1;generated_at=(Get-Date -Format o);policy='read-only independent source SHA and PNG-linked scene audit';
    required_scene_rows=142;examined_scene_rows=$records.Count;
    verified_scene_rows=142-$allErrors;failed_scene_rows=$allErrors;
    materials_linked_in_verified_scenes=$linkedCount;
    materials_without_proven_diffuse0_in_verified_scenes=$unlinkedCount;
    unique_proven_pngs_used=$uniquePng.Count;
    animated_t0_only_verified_scenes=$t0Snapshots;
    original_game_files_untouched_by_this_verifier=$true;
    scenes=@($records.ToArray())
}
$name='verify_textured_scenes_'+(Get-Date -Format 'yyyyMMddTHHmmss')+'.json'
$dest=Join-Path $outputDir $name
if(Test-Path -LiteralPath $dest){throw 'Refusing output overwrite'}
$tot|ConvertTo-Json -Depth 10|Set-Content -LiteralPath $dest -Encoding UTF8
Write-Output ('TEXTURED_VERIFICATION verified='+$tot.verified_scene_rows+'/142 failed='+$tot.failed_scene_rows+
              ' links='+$tot.materials_linked_in_verified_scenes+
              ' unique_png='+$tot.unique_proven_pngs_used+
              ' source_t0_animated='+$tot.animated_t0_only_verified_scenes)
Write-Output ('REPORT='+$dest)
if($allErrors -gt 0){exit 2}
