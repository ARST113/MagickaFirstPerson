# Read-only source validation, gallery link checks, and 142-scene evidence join.
# Outputs are confined to the curated r8 catalog. No Magicka executable launched.
[CmdletBinding()]
param([string]$OutputRoot='')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing

$here=(Resolve-Path -LiteralPath $PSScriptRoot).Path
$mod=(Resolve-Path -LiteralPath (Join-Path $here '..\..')).Path
if(!$OutputRoot){$OutputRoot=Join-Path $here 'assembled_142'}
$catalog=(Resolve-Path -LiteralPath $OutputRoot).Path
$gallery=Join-Path $catalog 'OverviewGallery'
$shore=Join-Path $mod 'research\r7_all_shore_geometry\results\all142_final_20261110\scene_shore_matrix.csv'
$r7=Join-Path $mod 'research\r7_all_locations_blender'
$indoorSource=Join-Path $mod 'research\r8_indoor_semantics'
$sceneSourceRoot=(Resolve-Path -LiteralPath (Join-Path $mod '..\Content\Levels')).Path
$indoorIL=Get-Content -LiteralPath (Join-Path $indoorSource 'native_indoor_il.json') -Raw | ConvertFrom-Json
if($indoorIL.status -ne 'PASS_ORIGINAL_CLI_BOOL_DEFAULT_FALSE_IF_XML_TAG_ABSENT' -or
   $indoorIL.absence_effective_value_under_original_ctor -ne $false){throw 'Original Indoor Boolean field default not source-verified'}
$oldForty=@(Import-Csv -LiteralPath (Join-Path $indoorSource 'indoor_semantics_40.csv'))
if($oldForty.Count -ne 40){throw 'Expected 40 prior R7 XML missing-tag candidates'}

$q=@(Import-Csv -LiteralPath (Join-Path $catalog 'quality_matrix_142.csv'))
$s=@(Import-Csv -LiteralPath $shore)
$r=@(Import-Csv -LiteralPath (Join-Path $r7 'review_queue_142.csv'))
$c=@(Import-Csv -LiteralPath (Join-Path $r7 'coverage_142_blender_verified.csv'))
$g=@(Import-Csv -LiteralPath (Join-Path $gallery 'scene_overview_142.csv'))
if(@($q,$s,$r,$c,$g|ForEach-Object {$_.Count}|Where-Object {$_ -ne 142}).Count -gt 0) {throw 'Unexpected scene count'}
foreach($collection in @($q,$s,$r,$c,$g)) {if($collection.Count -ne 142){throw 'Expected exactly 142 entries in each dataset'}}

function Key([string]$name){$name.Replace('\','/').ToLowerInvariant()}
function AsMap($rows,[string]$field) {
    $m=@{}
    foreach($row in $rows){
        $key=Key ([string]$row.$field)
        if([string]::IsNullOrEmpty($key) -or $m.ContainsKey($key)){throw "Missing or duplicate scene $field : $key"}
        $m[$key]=$row
    }
    return ,$m
}
function SameSha([string]$a,[string]$b,[string]$scene){
    if([string]::IsNullOrEmpty($a) -or [string]::IsNullOrEmpty($b) -or
       !$a.Equals($b,[StringComparison]::OrdinalIgnoreCase)){
       throw "Original SHA mismatch: $scene : $a != $b"
    }
}
$qm=AsMap $q 'scene';$sm=AsMap $s 'scene';$rm=AsMap $r 'scene_xml';$cm=AsMap $c 'scene';$gm=AsMap $g 'scene'
$im=AsMap $oldForty 'scene_xml'
foreach($m in @($sm,$rm,$cm,$gm)){
    if($m.Count -ne $qm.Count){throw 'Inconsistent scene dictionary count'}
    foreach($key in $qm.Keys){if(!$m.ContainsKey($key)){throw "Cross-source scene absent: $key"}}
}

$combined=New-Object 'System.Collections.Generic.List[object]'
$previewFiles=@{}
$modelsOverlaySceneCount=0
$modelsOverlayAdditionalLinks=0
$explicitTrue=0;$explicitFalse=0;$noIndoorTag=0;$correctedLowercaseInterior=0
foreach($key in @($qm.Keys|Sort-Object)){
    $a=$qm[$key];$b=$sm[$key];$d=$rm[$key];$e=$cm[$key];$h=$gm[$key]
    SameSha $a.model_xnb_sha256 $b.source_xnb_sha256 $key
    SameSha $a.model_xnb_sha256 $d.source_xnb_sha256 $key
    SameSha $a.model_xnb_sha256 $e.source_xnb_sha256 $key
    SameSha $a.model_obj_sha256 $b.obj_sha256 $key
    if($a.source_mesh_preserved -ne 'PASS' -or $a.source_blend_opened -ne 'PASS' -or
       $a.materialized_blend_opened -ne 'PASS' -or [int]$a.missing_texture_files -ne 0 -or
       $e.original_open_pass -ne 'True' -or $e.textured_open_pass -ne 'True' -or
       $e.source_integrity_pass -ne 'True' -or $b.scene_evidence_status -notlike 'VERIFIED*' -or
       $b.native_levelmodel_collision_per_scene_decoded -ne 'False' -or
       $a.production_menc_enabled -ne 'False'){
       throw "Evidence regression: $key"
    }
    $oldClass=if($d.indoor -eq 'True'){'INTERIOR'}elseif($d.indoor -eq 'False'){'OUTDOOR'}else{'UNCLASSIFIED'}
    if($oldClass -ne $a.indoor_class){throw "Legacy indoor class drift: $key"}
    $xmlPath=[IO.Path]::GetFullPath((Join-Path $sceneSourceRoot ($key.Replace('/','\'))))
    if(!(Test-Path -LiteralPath $xmlPath -PathType Leaf)){throw "Original XML absent: $key"}
    $originalXml=New-Object System.Xml.XmlDocument
    $originalXml.Load($xmlPath)
    $indoorElements=@($originalXml.DocumentElement.ChildNodes|Where-Object {
       $_.NodeType -eq [Xml.XmlNodeType]::Element -and
       $_.LocalName.Equals('Indoor',[StringComparison]::OrdinalIgnoreCase)
    })
    if($indoorElements.Count -gt 1){throw "Duplicate native Indoor tag: $key"}
    $sourceXmlSHA=(Get-FileHash -LiteralPath $xmlPath -Algorithm SHA256).Hash
    $xmlTag='';$nativeIndoor=$false
    if($indoorElements.Count -eq 1){
        $xmlTag=$indoorElements[0].LocalName
        if($indoorElements[0].InnerText.Trim() -notmatch '^(true|false)$') {throw "Invalid original native Indoor bool: $key"}
        $nativeIndoor=[bool]::Parse($indoorElements[0].InnerText.Trim())
        if($nativeIndoor){$explicitTrue++}else{$explicitFalse++}
        $xmlState=if($nativeIndoor){'EXPLICIT_TRUE'}else{'EXPLICIT_FALSE'}
    }else{$noIndoorTag++;$xmlState='ABSENT_CLI_DEFAULT_FALSE'}
    if($im.ContainsKey($key)){
        $prior=$im[$key]
        SameSha $prior.source_scene_xml_sha256 $sourceXmlSHA $key
        if(($prior.xml_indoor_tag_present -eq 'True') -ne ($indoorElements.Count -eq 1) -or
           ($prior.effective_original_GameScene_Indoors -eq 'True') -ne $nativeIndoor){
            throw "Source XML and independent native Indoors investigation disagree: $key"
        }
    }elseif($oldClass -eq 'UNCLASSIFIED'){
        throw "Legacy unclassified scene absent from 40 XML case-correction proof: $key"
    }
    $indoor=if($indoorElements.Count -eq 0){'XML_ABSENT_EFFECTIVE_FALSE'}elseif($nativeIndoor){'INTERIOR'}else{'OUTDOOR'}
    if($oldClass -ne 'UNCLASSIFIED' -and $oldClass -ne $indoor){throw "Unexpected explicit Indoor state drift: $key"}
    $lateInterior=($oldClass -eq 'UNCLASSIFIED' -and $nativeIndoor)
    if($lateInterior){
        if($key -ne 'ruins/ru_s6bf.xml' -or $xmlTag -cne 'indoor') {throw "Unanticipated late interior classification: $key"}
        $correctedLowercaseInterior++
    }
    $correctedStatus=if($lateInterior){'INTERIOR_NEW_SOURCE_XML_TRUE_ROOF_UNREVIEWED'}else{$a.inventory_state}
    $roofReview=if($lateInterior){'NOT_YET_REVIEWED_AS_INTERIOR'}else{$d.roof_review_status}
    if($a.inventory_state -ne $e.reconstruction_status){throw "Reconstruction status drift: $key"}
    $pic=[IO.Path]::GetFullPath([string]$h.preview_path)
    if(!(Test-Path -LiteralPath $pic -PathType Leaf)){throw "PNG missing: $pic"}
    if($previewFiles.ContainsKey($pic)){throw "Duplicate preview path: $pic"}
    $previewFiles[$pic]=$key
    SameSha (Get-FileHash -LiteralPath $pic -Algorithm SHA256).Hash $h.preview_sha256 $key
    if($h.status -ne 'rendered_needs_human_visual_review'){throw "Render not finished: $key"}
    $extra=[int]$h.material_images - [int]$a.textured_diffuse0_materials
    if($extra -lt 0 -or $extra -gt [int]$a.unlinked_diffuse0_materials){throw "Curated texture overlay changed unexpected number of nodes: $key"}
    if($extra -gt 0){$modelsOverlaySceneCount++}
    $modelsOverlayAdditionalLinks += $extra
    $png=[Drawing.Image]::FromFile($pic)
    try{if($png.Width -ne 640 -or $png.Height -ne 360){throw "Preview dimensions invalid: $key"}}
    finally{$png.Dispose()}
    $combined.Add([pscustomobject]@{
        scene=$key
        indoor_class=$indoor
        original_R7_legacy_indoor_class=$oldClass
        source_XML_Indoor_tag=$xmlTag
        source_XML_Indoor_state=$xmlState
        effective_original_GameScene_Indoors=$nativeIndoor
        source_XML_sha256=$sourceXmlSHA
        original_xnb_sha256=$a.model_xnb_sha256
        original_obj_sha256=$a.model_obj_sha256
        source_geometry_triangles=[int]$b.obj_triangles
        original_blender_faces=[int]$a.original_blender_faces
        native_visible_roots=[int]$d.native_visible_roots
        native_hidden_roots=[int]$d.native_hidden_roots
        original_textured_blender='PASS'
        diffuse0_material_bindings=[int]$a.textured_diffuse0_materials
        remaining_unlinked_diffuse0=[int]$a.unlinked_diffuse0_materials
        curated_diffuse0_image_nodes=[int]$h.material_images
        curated_models_overlay_additional_diffuse0=$extra
        remaining_unlinked_after_curated_overlay=([int]$a.unlinked_diffuse0_materials - $extra)
        source_tiny_area_polygons=[int]$d.source_0_area_polygons
        source_animated_t0_triangles=[int]$d.source_animated_t0_triangles
        roof_review_status=$roofReview
        rim_cycles_heuristic=[int]$d.source_rim_cycles
        approved_roof_triangles=0
        reconstruction_status=$correctedStatus
        legacy_reconstruction_status=$a.inventory_state
        source_XML_true_in_R7_interior47_audit=(!$lateInterior -and $nativeIndoor)
        experimental_blender_only=($d.reconstructed_blender_offline_pass -eq 'True')
        r16_MENC_header_valid=($d.MENC_header_source_pinned -eq 'True')
        r16_MENC_triangles=[int]$d.MENC_triangles
        r16_MENC_approved=$false
        native_water_render_meshes=[int]$b.native_water_render_meshes
        native_WaterMesh_IceMesh_collision_pairs=[int]$b.native_WaterMesh_IceMesh_collision_pairs
        water_boundary_index_edges=[int]$b.native_water_render_boundary_edges
        original_render_OBJ_boundary_index_edges=[int]$b.obj_boundary_edges
        water_source_evidence=$b.native_water_boundary_evidence
        native_LevelModel_collision_slots_per_scene='UNVERIFIED'
        native_shader_depth_alpha='UNVERIFIED'
        gameplay_FPS='UNVERIFIED'
        overview_preview_sha256=$h.preview_sha256
        next_offline_action=if($lateInterior){'NEW explicit indoor=true lower-case original XML: source geometry, portals, roof/rim/opacity and native collision must be reviewed as an interior before approval'}else{$d.next_offline_action}
        blocking_facts=if($lateInterior){'NEW_SOURCE_XML_INTERIOR_PREVIOUSLY_UNCLASSIFIED|ORIGINAL_ROOF_REVIEW_NOT_DONE|NATIVE_SHADER_DEPTH_COLLISION_UNVERIFIED|NO_GAMEPLAY_QA_BY_DESIGN'}else{$d.blocking_facts}
    })
}

$html=Get-Content -LiteralPath (Join-Path $gallery 'index.html') -Raw
$cards=[regex]::Matches($html,'<article\b[^>]*>.*?</article>',[Text.RegularExpressions.RegexOptions]::Singleline)
if($cards.Count -ne 142){throw "HTML cards count=$($cards.Count), expected=142"}
$htmlScenes=@{}
foreach($card in $cards){
    $nameMatch=[regex]::Match($card.Value,'<div class="scene">([^<]+)</div>')
    $pngMatch=[regex]::Match($card.Value,'<img[^>]*src="([^"]+)"')
    $blendMatch=[regex]::Match($card.Value,'<a href="([^"]+\.blend)"')
    if(!$nameMatch.Success -or !$pngMatch.Success -or !$blendMatch.Success){throw 'Incomplete HTML card'}
    $name=Key ([Net.WebUtility]::HtmlDecode($nameMatch.Groups[1].Value))
    if($htmlScenes.ContainsKey($name) -or !$qm.ContainsKey($name)){throw "Duplicate or unknown HTML scene: $name"}
    $htmlScenes[$name]=1
    foreach($ref in @($pngMatch.Groups[1].Value,$blendMatch.Groups[1].Value)){
        $relative=[Net.WebUtility]::HtmlDecode($ref).Replace('/','\')
        $path=[IO.Path]::GetFullPath((Join-Path $gallery $relative))
        if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Broken HTML asset link: $name : $relative"}
    }
}
$sheets=@(Get-ChildItem -LiteralPath (Join-Path $gallery 'ContactSheets') -File -Filter '*.jpg')
if($sheets.Count -ne 12){throw "Contact sheets count=$($sheets.Count)"}
foreach($i in 1..12){
    $path=Join-Path $gallery ('ContactSheets\sheet_{0:D2}.jpg' -f $i)
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing contact sheet $i"}
    $picture=[Drawing.Image]::FromFile($path)
    try{if($picture.Width -ne 1440 -or $picture.Height -ne 1216){throw "Invalid contact sheet dimensions: $path"}}
    finally{$picture.Dispose()}
}

# Six additional authored candidate previews and matched-camera comparison files.
$experiments=@(Import-Csv -LiteralPath (Join-Path $catalog 'ExperimentalOverview\experimental_overview_6.csv'))
$matched=@(Get-Content -LiteralPath (Join-Path $catalog 'ExperimentalMatched\results.jsonl') -Encoding UTF8 | ForEach-Object {$_|ConvertFrom-Json})
if($experiments.Count -ne 6 -or $matched.Count -ne 6){throw 'Expected 6 experimental and 6 matched-camera renders'}
$experimentSeen=@{}
foreach($row in $experiments){
    $key=Key ([string]$row.scene)
    if(!$qm.ContainsKey($key) -or $experimentSeen.ContainsKey($key)){throw "Invalid experimental scene $key"}
    $experimentSeen[$key]=$row
    if($row.status -ne 'rendered_needs_human_visual_review'){throw "Experimental overview failed $key"}
    SameSha (Get-FileHash -LiteralPath ([string]$row.preview_path) -Algorithm SHA256).Hash $row.preview_sha256 $key
}
foreach($row in $matched){
    $key=Key ([string]$row.scene)
    if(!$experimentSeen.ContainsKey($key) -or $row.status -ne 'rendered_needs_human_visual_review' -or
       !$row.camera_matched_original_scene){throw "Matched camera evidence missing $key"}
    SameSha (Get-FileHash -LiteralPath ([string]$row.preview_path) -Algorithm SHA256).Hash $row.preview_sha256 $key
    $short=(($row.scene -replace '\.xml$','') -replace '[^a-zA-Z0-9_]+','__')+'.png'
    $comparison=Join-Path (Join-Path $catalog 'ExperimentalMatched\Comparisons') $short
    if(!(Test-Path -LiteralPath $comparison -PathType Leaf)){throw "Missing matched-camera comparison $key"}
    $picture=[Drawing.Image]::FromFile($comparison)
    try{if($picture.Width -ne 1280 -or $picture.Height -ne 404){throw "Invalid comparison dimensions $key"}}
    finally{$picture.Dispose()}
}

$rows=$combined.ToArray()
if(@($rows|Where-Object {$_.indoor_class -eq 'INTERIOR'}).Count -ne 48 -or
   @($rows|Where-Object {$_.indoor_class -eq 'OUTDOOR'}).Count -ne 55 -or
   @($rows|Where-Object {$_.indoor_class -eq 'XML_ABSENT_EFFECTIVE_FALSE'}).Count -ne 39 -or
   $explicitTrue -ne 48 -or $explicitFalse -ne 55 -or $noIndoorTag -ne 39 -or $correctedLowercaseInterior -ne 1 -or
   @($rows|Where-Object {$_.source_XML_true_in_R7_interior47_audit}).Count -ne 47 -or
   @($rows|Where-Object {$_.r16_MENC_approved -eq $true}).Count -ne 0 -or
   @($rows|Where-Object {$_.native_water_render_meshes -gt 0}).Count -ne 54){
   throw 'Coverage summary disagrees with proven source inventory'
}
$waterCount=($rows|Measure-Object -Property native_water_render_meshes -Sum).Sum
$physicsCount=($rows|Measure-Object -Property native_WaterMesh_IceMesh_collision_pairs -Sum).Sum
if($waterCount -ne 91 -or $physicsCount -ne 83){throw "Water instances mismatch: render=$waterCount collision=$physicsCount"}
$curatedImageNodes=($rows|Measure-Object -Property curated_diffuse0_image_nodes -Sum).Sum
$unlinkedAfterOverlay=($rows|Measure-Object -Property remaining_unlinked_after_curated_overlay -Sum).Sum
if($curatedImageNodes -ne 9748 -or $modelsOverlayAdditionalLinks -ne 67 -or
   $modelsOverlaySceneCount -ne 36 -or $unlinkedAfterOverlay -ne 498){
   throw "Curated diffuse0 model overlay mismatch: nodes=$curatedImageNodes addition=$modelsOverlayAdditionalLinks scenes=$modelsOverlaySceneCount remaining=$unlinkedAfterOverlay"
}

$csvPath=Join-Path $catalog 'combined_offline_matrix_142.csv'
$jsonPath=Join-Path $catalog 'combined_offline_matrix_142.json'
$rows|Export-Csv -LiteralPath $csvPath -NoTypeInformation -Encoding UTF8
$report=[ordered]@{
    status='PASS_WITH_EXPLICIT_UNVERIFIED_NATIVE_PHYSICS_AND_RENDERING'
    generated_utc=[DateTime]::UtcNow.ToString('o')
    scenes=142
    indoor=48
    outdoor=55
    indoor_xml_absent_effective_false=39
    source_roof_review_47_legacy_interior_scenes=47
    newly_discovered_original_xml_lowercase_indoor_true_scene='Ruins/ru_s6BF.xml'
    newly_discovered_indoor_source_roof_review_done=$false
    materialized_source_blender_verified=142
    overview_png_source_SHA_verified=142
    html_scene_cards_verified=142
    html_png_and_blend_links_verified=284
    contact_sheets_verified=12
    experimental_blender_previews_source_SHA_verified=6
    experimental_matched_source_camera_previews_verified=6
    experimental_comparison_images_verified=6
    base_diffuse0_materialized_bindings=9681
    curated_diffuse0_materialized_bindings=9748
    models_overlay_scenes=36
    models_overlay_added_diffuse0=67
    unlinked_diffuse0_after_curated_overlay=498
    water_scenes=54
    water_render_mesh_instances=91
    water_collision_enabled_mesh_instances=83
    generated_MENC_approved=0
    roof_candidates_approved=0
    native_levelmodel_collision_per_scene_verified=0
    game_launched=$false
    input_quality_matrix=(Join-Path $catalog 'quality_matrix_142.csv')
    input_worker3_review=(Join-Path $r7 'review_queue_142.csv')
    input_worker2_water=$shore
    input_native_Indoor_IL=(Join-Path $indoorSource 'native_indoor_il.json')
    input_40_case_corrected=(Join-Path $indoorSource 'indoor_semantics_40.csv')
    matrix_sha256=(Get-FileHash -LiteralPath $csvPath -Algorithm SHA256).Hash
    scene_records=$rows
}
$report|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $jsonPath -Encoding UTF8
Write-Output ('R8_FINAL_OFFLINE_PASS sources=142/142 source_XML_indoor=48true/55false/39absent gallery=142/142 cards=142/142 links=284/284 sheets=12/12 experiments=6/6 matched=6/6 curated_diffuse0=9748(+67) water=54/91/83 no_production_roofs=true')
Write-Output ('COMBINED_MATRIX_CSV='+$csvPath)
