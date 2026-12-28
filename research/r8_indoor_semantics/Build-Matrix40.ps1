<#
Read-only 40-scene XML/IL backed Indoor semantic matrix. Original game binary,
level XML, LevelModel XNB and previous R7 exhaustive catalog are read only.
Only outputs in the containing research/r8_indoor_semantics folder.
#>
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$game=[IO.Path]::GetFullPath((Join-Path $here '../../..'))
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$nativeILPath=Join-Path $here 'native_indoor_il.json'
$priorPath=Join-Path $mod 'research/r7_all_locations_blender/coverage_142.json'
$original=Get-Content -LiteralPath $priorPath -Raw -Encoding UTF8|ConvertFrom-Json
$native=Get-Content -LiteralPath $nativeILPath -Raw -Encoding UTF8|ConvertFrom-Json
if($original.schema -cne 'magicka.r7_all_locations_blender.coverage.v1' -or @($original.scenes).Count -ne 142){throw 'FAIL_CLOSED ORIGINAL_142_CATALOG_MISSING'}
if($native.status -cne 'PASS_ORIGINAL_CLI_BOOL_DEFAULT_FALSE_IF_XML_TAG_ABSENT' -or $native.absence_effective_value_under_original_ctor -ne $false -or @($native.writes).Count -ne 1 -or @($native.reads).Count -ne 1){throw 'FAIL_CLOSED NATIVE_INDOOR_IL_PROOF_MISSING'}
$trusted=[ordered]@{magicka='d745d9e7a0f6e316f76ef64d611dc323cc189a64b8c07e2caeb7bdb42b7373b3';polygon='aa564d61585b413ce4ab3eda2585f61568a07377f013274b3b790d3ed0a0d4b8'}
if($native.original_magicka_sha256 -cne $trusted.magicka -or $native.original_polygonhead_sha256 -cne $trusted.polygon){throw 'FAIL_CLOSED_NATIVE_IL_WRONG_ORIGINAL'}
$hashes=@{}
function Sha([string]$file){
 if(-not (Test-Path -LiteralPath $file -PathType Leaf)){throw ('FAIL_CLOSED MISSING_NATIVE_INPUT '+$file)}
 $full=[IO.Path]::GetFullPath($file)
 if(-not $hashes.ContainsKey($full)){$hashes[$full]=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()}
 return $hashes[$full]
}
function EqualsSHA([string]$file,[string]$expected,[string]$what){
 $digest=Sha $file
 if([string]::IsNullOrEmpty($expected) -or -not $digest.Equals($expected,[StringComparison]::OrdinalIgnoreCase)){throw ('FAIL_CLOSED '+$what+' SOURCE_SHA_MISMATCH: '+$file)}
}
function ChildNodes($root,[string]$local){
 return @($root.ChildNodes|Where-Object {$_.NodeType -eq [Xml.XmlNodeType]::Element -and $_.Name.Equals($local,[StringComparison]::OrdinalIgnoreCase)})
}
function Attr($node,[string]$name){
 if($null -eq $node){return $null}
 foreach($item in $node.Attributes){if($item.Name.Equals($name,[StringComparison]::OrdinalIgnoreCase)){return [string]$item.Value}}
 return $null
}
function FirstChild($root,[string]$name){$items=@(ChildNodes $root $name);if($items.Count -eq 0){return $null};return $items[0]}
function FirstText($root,[string]$name){$child=FirstChild $root $name;if($null -eq $child){return $null};return [string]$child.InnerText.Trim()}
function FirstAttributes($root,[string]$name){$node=FirstChild $root $name;if($null -eq $node){return $null};$bag=[ordered]@{};foreach($a in $node.Attributes){$bag[$a.Name]=$a.Value};return $bag}

EqualsSHA (Join-Path $game 'Magicka.exe') $trusted.magicka 'MAGICKA_ASSEMBLY'
EqualsSHA (Join-Path $game 'PolygonHead.dll') $trusted.polygon 'POLYGONHEAD_ASSEMBLY'
$candidates=@($original.scenes|Where-Object {$null -eq $_.indoor -and $null -eq $_.source_xml_indoor_raw}|Sort-Object scene_xml)
if($candidates.Count -ne 40){throw ('FAIL_CLOSED expected 40 missing XML flags; actual '+$candidates.Count)}
$out=New-Object 'System.Collections.Generic.List[object]'
$sceneSeen=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$uniqueModels=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$countSky=0;$countCloud=0;$countFog=0;$countMagnify=0;$countForceCam=0;$countForceNav=0;$countRuleset=0
$absentCount=0;$explicitTrueCount=0;$explicitFalseCount=0
foreach($s in $candidates){
 $scene=$s.scene_xml
 if(-not $sceneSeen.Add($scene)){throw ('FAIL_CLOSED DUPLICATE_SCENE '+$scene)}
 $xmlFile=Join-Path $game ('Content/Levels/'+$scene)
 $xnbFile=Join-Path $game $s.source_model_xnb
 EqualsSHA $xmlFile $s.scene_xml_sha256 ('ORIGINAL_XML_'+$scene)
 EqualsSHA $xnbFile $s.source_model_xnb_sha256 ('ORIGINAL_XNB_'+$scene)
 $doc=New-Object Xml.XmlDocument
 $doc.XmlResolver=$null
 $doc.Load($xmlFile)
 $root=$doc.DocumentElement
 if($null -eq $root -or -not $root.Name.Equals('Scene',[StringComparison]::OrdinalIgnoreCase)){throw ('FAIL_CLOSED NOT_A_NATIVE_SCENE '+$scene)}
 $modelNode=@(ChildNodes $root 'Model')
 if($modelNode.Count -ne 1 -or $modelNode[0].InnerText.Trim() -cne $s.source_model){throw ('FAIL_CLOSED XML_MODEL_MISMATCH '+$scene)}
 $indoor=@(ChildNodes $root 'Indoor')
 if($indoor.Count -gt 1){throw ('FAIL_CLOSED DUPLICATE_INDOOR_XML_TAG '+$scene)}
 $xmlTagName=$null;$indoorRaw=$null;$tagState='ABSENT_DIRECT_CHILD';$nativeEffective=$false
 $nativeProof='PROVEN_FALSE_CLI_BOOL_DEFAULT_NATIVE_GAME_SCENE_CTOR'
 if($indoor.Count -eq 1){
   $xmlTagName=[string]$indoor[0].Name
   $indoorRaw=[string]$indoor[0].InnerText.Trim()
   try{$nativeEffective=[bool]::Parse($indoorRaw)}catch{throw ('FAIL_CLOSED ORIGINAL_INDOOR_XML_BOOLEAN_NOT_PARSEABLE '+$scene+' '+$indoorRaw)}
   if($nativeEffective){$explicitTrueCount++;$tagState='EXPLICIT_TRUE_CASE_INSENSITIVE_NATIVE_TAG'}
   else{$explicitFalseCount++;$tagState='EXPLICIT_FALSE_CASE_INSENSITIVE_NATIVE_TAG'}
   $nativeProof='PROVEN_EXPLICIT_BOOLEAN_PARSE_BY_ORIGINAL_CTOR'
 }else{$absentCount++}
 $sceneIndoorAttr=Attr $root 'Indoor'
 if($null -ne $sceneIndoorAttr){throw ('FAIL_CLOSED UNEXPECTED_SCENE_INDOOR_ATTRIBUTE '+$scene)}
 $sceneAttributes=[ordered]@{}
 foreach($attribute in $root.Attributes){$sceneAttributes[$attribute.Name]=$attribute.Value}
 $nativeChildList=New-Object 'System.Collections.Generic.List[string]'
 foreach($child in $root.ChildNodes){if($child.NodeType -eq [Xml.XmlNodeType]::Element){$nativeChildList.Add($child.Name)|Out-Null}}
 $forceCamera=Attr $root 'forcecamera';$forceNav=Attr $root 'forcenavmesh'
 $fog=FirstAttributes $root 'Fog'
 $filter=FirstAttributes $root 'Filter'
 $bloom=FirstAttributes $root 'Bloom'
 $rimLight=FirstAttributes $root 'RimLight'
 $sky=FirstText $root 'SkyMap'
 $skyAttrs=FirstAttributes $root 'SkyMap'
 $clouds=FirstAttributes $root 'Clouds'
 $ruleset=FirstAttributes $root 'Ruleset'
 $reverb=FirstAttributes $root 'reverb'
 $magnify=FirstText $root 'Magnify'
 $kill=FirstText $root 'KillPlanePosition'
 $waveCount=@(ChildNodes $root 'Wave').Count
 $triggerCount=@(ChildNodes $root 'Trigger').Count
 $interactCount=@(ChildNodes $root 'OnInteract').Count
 if($null -ne $sky){$countSky++};if($null -ne $clouds){$countCloud++};if($null -ne $fog){$countFog++};if($null -ne $magnify){$countMagnify++}
 if($null -ne $forceCamera){$countForceCam++};if($null -ne $forceNav){$countForceNav++};if($null -ne $ruleset){$countRuleset++}
 [void]$uniqueModels.Add($s.source_model_xnb)
 $out.Add([pscustomobject][ordered]@{
   scene_xml=$scene
   source_scene_xml_sha256=$s.scene_xml_sha256
   source_xml_model_text=$s.source_model
   actual_original_model_xnb=$s.source_model_xnb
   source_original_model_xnb_sha256=$s.source_model_xnb_sha256
   xml_indoor_direct_child_present=($indoor.Count -eq 1)
   xml_indoor_original_element_name=$xmlTagName
   xml_indoor_raw_value=$indoorRaw
   xml_indoor_flag_state=$tagState
   effective_original_GameScene_Indoors=$nativeEffective
   effective_indoor_proof_status=$nativeProof
   native_ctor_il_method_token='06002107'
   native_ctor_Indoor_branch_il='IL_02C9..IL_02E3'
   native_get_Indoors_method_token='06002124'
   source_original_Magicka_exe_sha256=$trusted.magicka
   native_XML_Scene_attributes=$sceneAttributes
   source_xml_forcenavmesh=$forceNav
   source_xml_forcecamera=$forceCamera
   source_xml_Magnify=$magnify
   source_xml_SkyMap=$sky
   source_xml_SkyMap_attributes=$skyAttrs
   source_xml_Fog_attributes=$fog
   source_xml_Clouds_attributes=$clouds
   source_xml_Filter_attributes=$filter
   source_xml_Bloom_attributes=$bloom
   source_xml_RimLight_attributes=$rimLight
   source_xml_Ruleset_attributes=$ruleset
   source_xml_Reverb_attributes=$reverb
   source_xml_KillPlanePosition=$kill
   source_XML_native_direct_child_tag_names=@($nativeChildList.ToArray())
   source_XML_Wave_count=$waveCount
   source_XML_Trigger_count=$triggerCount
   source_XML_OnInteract_count=$interactCount
   old_R7_visual_catalog_status=$s.existing_reconstruction_status
   original_native_visible_mesh_roots=$s.native_visible_root_count
   original_native_hidden_mesh_roots=$s.native_hidden_root_count
   original_native_static_triangles=$s.native_static_triangles
   native_depth_alpha_opacity_and_collision_proven=$false
   automatic_geometry_or_roof_classification_permitted=$false
 })|Out-Null
}
if($out.Count -ne 40 -or $absentCount -ne 39 -or $explicitTrueCount -ne 1 -or $explicitFalseCount -ne 0){throw 'FAIL_CLOSED 40_ROW_R7_CLASSIFICATION_CORRECTION_UNEXPECTED'}
$summary=[ordered]@{
 schema='magicka.r8_indoor_semantics.matrix40.v1'
 status='PASS_40_R7_NOMINALLY_UNFLAGGED_CORRECTED_39_ABSENT_1_EXPLICIT_TRUE_NATIVE_IL'
 source_r7_catalog_sha256=Sha $priorPath
 source_IL_audit_sha256=Sha $nativeILPath
 source_Magicka_exe_sha256=$trusted.magicka
 source_PolygonHead_dll_sha256=$trusted.polygon
 scene_count=$out.Count
 unique_original_XNB_model_count=$uniqueModels.Count
 xml_direct_Indoor_tag_absent=$absentCount
 xml_direct_Indoor_tag_present_true=$explicitTrueCount
 xml_direct_Indoor_tag_present_false=$explicitFalseCount
 effective_original_Indoors_false=$absentCount
 effective_original_Indoors_true=$explicitTrueCount
 effective_original_Indoors_unknown=0
 previous_R7_case_sensitive_Indoor_misclassification='Ruins/ru_s6BF.xml <indoor>true</indoor> lower-case is recognized natively'
 separate_scene_tag_counters=[ordered]@{SkyMap=$countSky;Clouds=$countCloud;Fog=$countFog;Magnify=$countMagnify;Scene_forcecamera=$countForceCam;Scene_forcenavmesh=$countForceNav;Ruleset=$countRuleset}
 original_game_managed_direct_getter_call_sites=@($native.all_original_get_Indoors_call_sites).Count
 original_renderer_camera_direct_getter_call_sites=0
 missing_roof_automatically_approved=0
 native_physics_collision_or_shader_opacity_verified=0
 actual_game_executable_launched=$false
 original_content_and_prior_reports_unchanged=$true
 scenes=@($out.ToArray())
}
$fullPath=Join-Path $here 'indoor_semantics_40.json'
$csvPath=Join-Path $here 'indoor_semantics_40.csv'
[IO.File]::WriteAllText($fullPath,($summary|ConvertTo-Json -Depth 18),(New-Object Text.UTF8Encoding($false)))
$out|ForEach-Object {
 [pscustomobject]@{
  scene_xml=$_.scene_xml
  source_scene_xml_sha256=$_.source_scene_xml_sha256
  source_xml_model_text=$_.source_xml_model_text
  source_original_model_xnb=$_.actual_original_model_xnb
  source_original_model_xnb_sha256=$_.source_original_model_xnb_sha256
  xml_indoor_tag_present=$_.xml_indoor_direct_child_present
  xml_indoor_actual_tag_name=$_.xml_indoor_original_element_name
  xml_indoor_authored_state=$_.xml_indoor_flag_state
  xml_indoor_raw_value=$_.xml_indoor_raw_value
  effective_original_GameScene_Indoors=$_.effective_original_GameScene_Indoors
  effective_indoor_proof_status=$_.effective_indoor_proof_status
  source_forcenavmesh=$_.source_xml_forcenavmesh
  source_forcecamera=$_.source_xml_forcecamera
  source_Magnify=$_.source_xml_Magnify
  source_SkyMap=$_.source_xml_SkyMap
  source_Fog_attributes=($_.source_xml_Fog_attributes|ConvertTo-Json -Compress -Depth 5)
  source_Clouds_attributes=($_.source_xml_Clouds_attributes|ConvertTo-Json -Compress -Depth 5)
  source_Ruleset_attributes=($_.source_xml_Ruleset_attributes|ConvertTo-Json -Compress -Depth 5)
  source_Reverb_attributes=($_.source_xml_Reverb_attributes|ConvertTo-Json -Compress -Depth 5)
  source_Filter_attributes=($_.source_xml_Filter_attributes|ConvertTo-Json -Compress -Depth 5)
  source_Bloom_attributes=($_.source_xml_Bloom_attributes|ConvertTo-Json -Compress -Depth 5)
  source_RimLight_attributes=($_.source_xml_RimLight_attributes|ConvertTo-Json -Compress -Depth 5)
  source_XML_Trigger_count=$_.source_XML_Trigger_count
  source_XML_Wave_count=$_.source_XML_Wave_count
  original_native_visible_roots=$_.original_native_visible_mesh_roots
  original_native_static_triangles=$_.original_native_static_triangles
  reconstructed_geometry_status=$_.old_R7_visual_catalog_status
  renderer_alpha_depth_proven=$_.native_depth_alpha_opacity_and_collision_proven
  auto_roof_approved=$_.automatic_geometry_or_roof_classification_permitted
 }
}|Export-Csv -LiteralPath $csvPath -NoTypeInformation -Encoding UTF8
Write-Output ('INDOOR_XML_SEMANTICS_PASS rows='+$out.Count+' XML_absent='+$absentCount+' explicit_true='+$explicitTrueCount+' effective_false='+$absentCount+' effective_true='+$explicitTrueCount+' unique_XNB='+$uniqueModels.Count+' SkyMap='+$countSky+' Clouds='+$countCloud+' Fog='+$countFog+' forcecamera='+$countForceCam+' forcenavmesh='+$countForceNav)
