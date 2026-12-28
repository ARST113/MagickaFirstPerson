<#
Independent read-only all-142 control/40 corrected XML/IL SHA verifier.
Only output validation_report.json is generated inside this new research folder.
No original game execution, file rewrites or generated geometry authorizations.
#>
[CmdletBinding()]
param([string]$MatrixPath='')
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$game=[IO.Path]::GetFullPath((Join-Path $here '../../..'))
if([string]::IsNullOrWhiteSpace($MatrixPath)){$MatrixPath=Join-Path $here 'indoor_semantics_40.json'}
$matrix=Get-Content -LiteralPath $MatrixPath -Raw -Encoding UTF8 |ConvertFrom-Json
$ilFile=Join-Path $here 'native_indoor_il.json'
$il=Get-Content -LiteralPath $ilFile -Raw -Encoding UTF8|ConvertFrom-Json
$r7File=Join-Path $mod 'research/r7_all_locations_blender/coverage_142.json'
$r7=Get-Content -LiteralPath $r7File -Raw -Encoding UTF8|ConvertFrom-Json
$checks=0;$hcache=@{}
$trustedExe='d745d9e7a0f6e316f76ef64d611dc323cc189a64b8c07e2caeb7bdb42b7373b3'
$trustedPolygon='aa564d61585b413ce4ab3eda2585f61568a07377f013274b3b790d3ed0a0d4b8'
function Require([bool]$test,[string]$why){$script:checks++;if(-not $test){throw ('FAIL_CLOSED '+$why)}}
function Hash([string]$p){
 if(-not (Test-Path -LiteralPath $p -PathType Leaf)){return $null}
 $full=[IO.Path]::GetFullPath($p)
 if(-not $hcache.ContainsKey($full)){$hcache[$full]=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()}
 return $hcache[$full]
}
function Verify([string]$p,[string]$sha,[string]$why){
 $got=Hash $p
 Require (-not [string]::IsNullOrWhiteSpace($sha) -and $null -ne $got -and $got.Equals($sha,[StringComparison]::OrdinalIgnoreCase)) ('source SHA changed '+$why+' '+$p)
}
function GamePath([string]$rel){
 $p=[IO.Path]::GetFullPath((Join-Path $game $rel))
 Require ($p.StartsWith($game.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) ('source path escaped game '+$rel)
 return $p
}
function ChildNodes($node,[string]$tag){return @($node.ChildNodes|Where-Object {$_.NodeType -eq [Xml.XmlNodeType]::Element -and $_.Name.Equals($tag,[StringComparison]::OrdinalIgnoreCase)})}
function Attr($node,[string]$tag){foreach($a in $node.Attributes){if($a.Name.Equals($tag,[StringComparison]::OrdinalIgnoreCase)){return [string]$a.Value}};return $null}
function FirstChild($node,[string]$tag){$a=@(ChildNodes $node $tag);if($a.Count -eq 0){return $null};return $a[0]}
function FirstTxt($node,[string]$tag){$e=FirstChild $node $tag;if($null -eq $e){return $null};return [string]$e.InnerText.Trim()}
function Attrs($node,[string]$tag){$e=FirstChild $node $tag;if($null -eq $e){return $null};$d=[ordered]@{};foreach($a in $e.Attributes){$d[$a.Name]=$a.Value};return $d}
function SameJson($a,$b){return (($a|ConvertTo-Json -Compress -Depth 9) -ceq ($b|ConvertTo-Json -Compress -Depth 9))}

Require ($matrix.schema -ceq 'magicka.r8_indoor_semantics.matrix40.v1') 'R8 XML matrix schema'
Require ($matrix.status -ceq 'PASS_40_R7_NOMINALLY_UNFLAGGED_CORRECTED_39_ABSENT_1_EXPLICIT_TRUE_NATIVE_IL') 'R8 source scene classification status'
Require (@($matrix.scenes).Count -eq 40 -and $matrix.scene_count -eq 40 -and $matrix.xml_direct_Indoor_tag_absent -eq 39 -and $matrix.xml_direct_Indoor_tag_present_true -eq 1 -and $matrix.xml_direct_Indoor_tag_present_false -eq 0) 'R8 39+1 split'
Require ($matrix.effective_original_Indoors_false -eq 39 -and $matrix.effective_original_Indoors_true -eq 1 -and $matrix.effective_original_Indoors_unknown -eq 0) 'R8 actual original loader defaults'
Require ($matrix.previous_R7_case_sensitive_Indoor_misclassification -match 'ru_s6BF') 'original r7 case-sensitivity finding not documented'
Require ($r7.schema -ceq 'magicka.r7_all_locations_blender.coverage.v1' -and @($r7.scenes).Count -eq 142) 'original source global scene inventory'
Require ($matrix.source_r7_catalog_sha256 -ceq (Hash $r7File)) 'r7 source-pinned catalog SHA differs'
Require ($matrix.source_IL_audit_sha256 -ceq (Hash $ilFile)) 'IL proof JSON fingerprint changed'
Verify (Join-Path $game 'Magicka.exe') $trustedExe 'original Magicka.exe'
Verify (Join-Path $game 'PolygonHead.dll') $trustedPolygon 'original PolygonHead.dll'
Require ($il.original_magicka_sha256 -ceq $trustedExe -and $il.original_polygonhead_sha256 -ceq $trustedPolygon -and $il.status -ceq 'PASS_ORIGINAL_CLI_BOOL_DEFAULT_FALSE_IF_XML_TAG_ABSENT') 'source pinned native IL fingerprint'
Require ($il.native_GameScene_ctor -match 'System.Xml.XmlDocument' -and $il.native_GameScene_Indoors_getter -match 'GameScene::get_Indoors') 'expected native loader class/method'
Require ($il.field_type -ceq 'System.Boolean' -and $il.field -ceq 'Magicka.Levels.GameScene.mIndoor' -and $il.absence_effective_value_under_original_ctor -eq $false) 'Boolean CLR default not proven'
Require ($il.exact_original_Indoor_tag_compare_is_OrdinalIgnoreCase -eq $true -and $il.xml_content_parser -ceq 'System.Boolean.Parse(System.String)') 'case insensitive XML parse evidence missing'
Require (@($il.writes).Count -eq 1 -and @($il.reads).Count -eq 1 -and @($il.all_original_Indoor_or_Indoors_string_sites).Count -eq 1) 'native alternate field load/store or XML tag found'
Require ($il.writes[0].method -ceq $il.native_GameScene_ctor -and $il.reads[0].method -ceq $il.native_GameScene_Indoors_getter) 'original mIndoor field is modified outside native constructor'
Require ($il.writes[0].il_offset -ceq 'IL_02E3' -and $il.reads[0].il_offset -ceq 'IL_0001') 'original IL offsets changed'
Require (@($il.all_original_get_Indoors_call_sites).Count -eq 16 -and $il.direct_original_native_renderer_or_camera_getter_call_sites -eq 0) 'original getter caller analysis not source-verified'
Require (@($il.original_Level_to_GameScene_constructor_call_sites).Count -eq 1 -and $il.original_Level_to_GameScene_constructor_call_sites[0].method -match 'Magicka.Levels.Level::ReadScenes\(' -and $il.original_Level_to_GameScene_constructor_call_sites[0].il_offset -ceq 'IL_0069') 'original Level.ReadScenes to GameScene XML constructor call missing'
Require (@($il.assemblies).Count -eq 2 -and $il.assembly_method_il_scanned -eq 16596) 'original IL assembly scan coverage incomplete'
$originalByName=@{};$globalCounts=[ordered]@{absent=0;true=0;false=0}
$oldNominal=@{};$r8ByName=@{}
foreach($s in $r7.scenes){$originalByName[$s.scene_xml]=$s;if($null -eq $s.indoor){$oldNominal[$s.scene_xml]=$true}}
foreach($s in $matrix.scenes){Require (-not $r8ByName.ContainsKey($s.scene_xml)) ('R8 repeated scene '+$s.scene_xml);$r8ByName[$s.scene_xml]=$s}
Require ($oldNominal.Count -eq 40 -and $r8ByName.Count -eq 40) 'source 40 original legacy-unclassified set mismatch'
$uniqueXnb=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$sky=0;$cloud=0;$fog=0;$magnify=0;$forcecam=0;$forcenav=0;$ruleset=0
foreach($e in $r7.scenes){
 $name=$e.scene_xml
 $path=GamePath ('Content/Levels/'+$name)
 Verify $path $e.scene_xml_sha256 ('XML '+$name)
 $xml=New-Object Xml.XmlDocument
 $xml.XmlResolver=$null;$xml.Load($path)
 $scene=$xml.DocumentElement
 Require ($scene.Name.Equals('Scene',[StringComparison]::OrdinalIgnoreCase)) ('original native XML root '+$name)
 $c=@(ChildNodes $scene 'Indoor')
 Require ($c.Count -le 1) ('native duplicated Indoor tag '+$name)
 $tagState='absent';$value=$false
 if($c.Count -eq 1){
  try{$value=[bool]::Parse($c[0].InnerText.Trim())}catch{throw ('FAIL_CLOSED native nonboolean Indoor tag '+$name)}
  $tagState=if($value){'true'}else{'false'}
 }
 $globalCounts[$tagState]++
 if($oldNominal.ContainsKey($name)){
    Require ($r8ByName.ContainsKey($name)) ('R8 missing legacy source record '+$name)
    $row=$r8ByName[$name]
    Require ($row.source_scene_xml_sha256 -ceq $e.scene_xml_sha256 -and $row.actual_original_model_xnb -ceq $e.source_model_xnb -and $row.source_original_model_xnb_sha256 -ceq $e.source_model_xnb_sha256) ('R8 original scene model source hashes '+$name)
    Verify (GamePath $row.actual_original_model_xnb) $row.source_original_model_xnb_sha256 ('original model XNB '+$name)
    [void]$uniqueXnb.Add($row.actual_original_model_xnb)
    $isExplicit=$c.Count -eq 1
    Require ($row.xml_indoor_direct_child_present -eq $isExplicit -and $row.effective_original_GameScene_Indoors -eq $value -and $row.native_depth_alpha_opacity_and_collision_proven -eq $false -and $row.automatic_geometry_or_roof_classification_permitted -eq $false) ('R8 native effective Indoor or unsupported geometry proof '+$name)
    Require ($row.xml_indoor_original_element_name -ceq $(if($isExplicit){$c[0].Name}else{$null})) ('R8 actual original XML tag case '+$name)
    Require ($row.xml_indoor_raw_value -ceq $(if($isExplicit){$c[0].InnerText.Trim()}else{$null})) ('R8 XML literal flag raw text '+$name)
    Require ($row.source_xml_model_text -ceq (FirstTxt $scene 'Model')) ('R8 model XML text mismatch '+$name)
    if($isExplicit){Require ($row.xml_indoor_flag_state -ceq 'EXPLICIT_TRUE_CASE_INSENSITIVE_NATIVE_TAG' -and $name -ceq 'Ruins/ru_s6BF.xml') 'R8 explicit true is not lowercase Ruins correction'}
    else{Require ($row.xml_indoor_flag_state -ceq 'ABSENT_DIRECT_CHILD' -and $row.effective_indoor_proof_status -ceq 'PROVEN_FALSE_CLI_BOOL_DEFAULT_NATIVE_GAME_SCENE_CTOR') ('R8 absence and effective default were conflated '+$name)}
    Require ($row.source_xml_forcenavmesh -ceq (Attr $scene 'forcenavmesh') -and $row.source_xml_forcecamera -ceq (Attr $scene 'forcecamera')) ('R8 independent XML Scene attribute flags changed '+$name)
    Require ($row.source_xml_Magnify -ceq (FirstTxt $scene 'Magnify') -and $row.source_xml_SkyMap -ceq (FirstTxt $scene 'SkyMap') -and $row.source_xml_KillPlanePosition -ceq (FirstTxt $scene 'KillPlanePosition')) ('R8 independent original XML child values changed '+$name)
    foreach($flag in @('Fog','Clouds','Filter','Bloom','RimLight','Ruleset','reverb','SkyMap')){
       $field=@{Fog='source_xml_Fog_attributes';Clouds='source_xml_Clouds_attributes';Filter='source_xml_Filter_attributes';Bloom='source_xml_Bloom_attributes';RimLight='source_xml_RimLight_attributes';Ruleset='source_xml_Ruleset_attributes';reverb='source_xml_Reverb_attributes';SkyMap='source_xml_SkyMap_attributes'}[$flag]
       $property=$row.$field
       Require (SameJson $property (Attrs $scene $flag)) ('R8 native independent XML flag attributes '+$flag+' '+$name)
    }
    Require ($row.source_XML_Wave_count -eq @(ChildNodes $scene 'Wave').Count -and $row.source_XML_Trigger_count -eq @(ChildNodes $scene 'Trigger').Count -and $row.source_XML_OnInteract_count -eq @(ChildNodes $scene 'OnInteract').Count) ('R8 original independent wave/trigger/OnInteract count changed '+$name)
    if($null -ne $row.source_xml_SkyMap){$sky++};if($null -ne $row.source_xml_Clouds_attributes){$cloud++};if($null -ne $row.source_xml_Fog_attributes){$fog++};if($null -ne $row.source_xml_Magnify){$magnify++}
    if($null -ne $row.source_xml_forcecamera){$forcecam++};if($null -ne $row.source_xml_forcenavmesh){$forcenav++};if($null -ne $row.source_xml_Ruleset_attributes){$ruleset++}
 }
}
Require ($globalCounts.true -eq 48 -and $globalCounts.false -eq 55 -and $globalCounts.absent -eq 39) 'original case-insensitive global 142 XML classification changed'
Require ($uniqueXnb.Count -eq 36 -and $matrix.unique_original_XNB_model_count -eq 36) 'R8 40 scenes 36 unique original XNB changed'
Require ($matrix.separate_scene_tag_counters.SkyMap -eq $sky -and $matrix.separate_scene_tag_counters.Clouds -eq $cloud -and $matrix.separate_scene_tag_counters.Fog -eq $fog -and $matrix.separate_scene_tag_counters.Magnify -eq $magnify -and $matrix.separate_scene_tag_counters.Scene_forcecamera -eq $forcecam -and $matrix.separate_scene_tag_counters.Scene_forcenavmesh -eq $forcenav -and $matrix.separate_scene_tag_counters.Ruleset -eq $ruleset) '40 independent native XML tag totals changed'
Require ($matrix.original_game_managed_direct_getter_call_sites -eq 16 -and $matrix.original_renderer_camera_direct_getter_call_sites -eq 0 -and $matrix.native_physics_collision_or_shader_opacity_verified -eq 0 -and $matrix.missing_roof_automatically_approved -eq 0) 'R8 false native renderer/camera or roof claim'

# Optional requested 48th indoor: original-source Blender boundary/portal
# inventory, deliberately NOT a native gameplay/roof completion certificate.
$ruSourcePath=Join-Path $here '48th_room_review/ru_s6BF_source_rim.json'
Require (Test-Path -LiteralPath $ruSourcePath -PathType Leaf) 'original Ruins 48th indoor offline source-rim audit missing'
$ru=Get-Content -LiteralPath $ruSourcePath -Raw -Encoding UTF8|ConvertFrom-Json
$rs=$r8ByName['Ruins/ru_s6BF.xml']
$originalRu=$originalByName['Ruins/ru_s6BF.xml']
Require ($ru.schema -ceq 'magicka.r8.indoor.ru_s6BF.source_rim.v1' -and $ru.status -ceq 'SOURCE_PINNED_BLENDER_RIM_EDGE_INVENTORY_NOT_ROOF_OR_PORTAL_PROOF') 'Ruins 48th source geometry not validated'
Require ($ru.source_original_xml_sha256 -ceq $rs.source_scene_xml_sha256 -and $ru.source_original_xnb_sha256 -ceq $rs.source_original_model_xnb_sha256 -and $ru.xml_indoor_explicit_true_original -eq $true -and $ru.xml_indoor_tag_exact_name -ceq 'indoor') 'Ruins 48th original XML case/XNB mismatch'
Require ($ru.source_original_obj_sha256 -ceq $originalRu.source_original_obj_sha256 -and $ru.source_textured_blender_sha256 -ceq $originalRu.textured_blender_sha256 -and $ru.source_original_export_sha256 -ceq $originalRu.source_export_metadata_sha256) 'Ruins 48th source OBJ/Blender/export mismatch'
Require ($ru.r8_40_matrix_sha256 -ceq (Hash $MatrixPath)) 'Ruins 48th source rim geometry not bound to corrected native XML semantic matrix'
Require ($ru.mesh_count -eq 19 -and $ru.all_original_visible_roots -eq $true -and $ru.triangle_count -eq 15611 -and $ru.original_global_quantized_edges -eq 24062) 'Ruins 48th original render mesh inventory mismatch'
Require ($ru.original_open_source_edges_incidence_1 -eq 1291 -and $ru.nonmanifold_edges_incidence_gt_2 -eq 0 -and $ru.upper_horizontal_wall_edges_scanned -eq 1549 -and $ru.upper_horizontal_wall_edges_open_source -eq 0 -and $ru.upper_wall_open_topological_cycles -eq 0) 'Ruins 48th original source bounded rim audit changed'
Require ($ru.approved_source_bounded_roof_contours -eq 0 -and $ru.approved_added_roof_triangles -eq 0 -and $ru.portal_doorway_openings_verified -eq 0 -and $ru.native_render_deferred_depth_alpha_pass_verified -eq $false -and $ru.native_collision_contact_and_camera_routes_verified -eq $false -and $null -eq $ru.generated_MENC_candidate) 'Ruins 48th unapproved roof/collision/portal promoted'
Require ($ru.original_blend_or_game_modified -eq $false) 'Ruins 48th offline audit mutated originals'

$report=[ordered]@{
 status='PASS_40_R7_LEGACY_UNFLAGGED_39_NATIVE_DEFAULT_FALSE_1_EXPLICIT_TRUE_CASE_CORRECTED'
 checks=$checks
 original_Magicka_exe_SHA256=$trustedExe
 original_PolygonHead_dll_SHA256=$trustedPolygon
 original_global_XML_scenes=142
 original_global_native_Indoor_true=$globalCounts.true
 original_global_native_Indoor_false=$globalCounts.false
 original_global_XML_Indoor_tag_absent=$globalCounts.absent
 original_legacy_unclassified_XML_scenes=40
 corrected_39_absent_native_CLI_default_false=39
 corrected_1_lowercase_XML_explicit_true='Ruins/ru_s6BF.xml'
 corrected_1_original_XNB_SHA256=$r8ByName['Ruins/ru_s6BF.xml'].source_original_model_xnb_sha256
 original_model_XNB_files_for_legacy_40=$uniqueXnb.Count
 original_game_assembly_methods_scanned=$il.assembly_method_il_scanned
 original_Level_ReadScenes_GameScene_constructor_call_sites=@($il.original_Level_to_GameScene_constructor_call_sites).Count
 original_mIndoor_field_writes_in_all_original_managed_methods=@($il.writes).Count
 original_get_Indoors_call_sites=@($il.all_original_get_Indoors_call_sites).Count
 direct_native_renderer_or_camera_Indoors_getter_calls=$il.direct_original_native_renderer_or_camera_getter_call_sites
 other_original_SkyMap_Fog_Clouds_and_camera_flags_independent=$true
 additional_48th_Ruins_native_source_mesh_root_count=$ru.mesh_count
 additional_48th_Ruins_native_source_triangle_count=$ru.triangle_count
 additional_48th_Ruins_original_source_open_quantized_edges=$ru.original_open_source_edges_incidence_1
 additional_48th_Ruins_original_wall_upper_edge_candidates=$ru.upper_horizontal_wall_edges_scanned
 additional_48th_Ruins_safe_roof_or_portal_count=0
 native_shader_depth_opacity_verified=0
 native_collision_verified=0
 auto_roof_or_geometry_changes_approved=0
 source_native_IL_SHA256=Hash $ilFile
 source_matrix_SHA256=Hash $MatrixPath
 additional_48th_Ruins_source_rim_audit_SHA256=Hash $ruSourcePath
 source_r7_coverage_SHA256=Hash $r7File
 game_never_launched_by_this_audit=$true
 original_content_shared_src_dist_old_r8_and_r7_unchanged=$true
}
$out=Join-Path $here 'validation_report.json'
[IO.File]::WriteAllText($out,($report|ConvertTo-Json -Depth 12),(New-Object Text.UTF8Encoding($false)))
Write-Output ('PASS_R8_INDOOR_SEMANTICS 142 original XML, old-40 rows=40, XML_absent=39, explicit_true=1, native_false=39, native_true=1, checks='+$checks)
