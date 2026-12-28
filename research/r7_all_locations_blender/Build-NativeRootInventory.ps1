<#
Per-scene/per-native-root readable inventory for all source XNB BiTree groups.
Includes native Visible/CastShadows/UV/Material roles for each root.  The one
special animated hl_s2 is represented by time-zero ModelMeshParts with no
fictitious static BiTree geometry. Never infers JigLib collision from render.
#>
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$game=[IO.Path]::GetFullPath((Join-Path $here '../../..'))
$catalog=Get-Content -LiteralPath (Join-Path $here 'coverage_142.json') -Raw -Encoding UTF8|ConvertFrom-Json
if(@($catalog.scenes).Count -ne 142){throw 'FAIL_CLOSED all 142 scene coverage is required'}
$rows=New-Object 'System.Collections.Generic.List[object]'
$scenes=New-Object 'System.Collections.Generic.List[object]'
$visibleCount=0;$hiddenCount=0;$animatedCount=0;$originalFaceCount=0;$allRoleRefs=0
foreach($s in $catalog.scenes){
  $path=[IO.Path]::GetFullPath((Join-Path $game $s.source_export_metadata))
  if(-not (Test-Path -LiteralPath $path -PathType Leaf)){throw ('FAIL_CLOSED source exporter missing '+$s.scene_xml)}
  $sha=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
  if(-not $sha.Equals($s.source_export_metadata_sha256,[StringComparison]::OrdinalIgnoreCase)){throw ('FAIL_CLOSED source export changed '+$s.scene_xml)}
  $export=Get-Content -LiteralPath $path -Raw -Encoding UTF8 |ConvertFrom-Json
  if(-not $export.source_sha256.Equals($s.source_model_xnb_sha256,[StringComparison]::OrdinalIgnoreCase)){throw ('FAIL_CLOSED original source XNB SHA changed '+$s.scene_xml)}
  $rootIds=New-Object 'System.Collections.Generic.List[int]'
  $hiddenIds=New-Object 'System.Collections.Generic.List[int]'
  $observed=0;$nativeFaces=0;$rootRefCount=0
  if($export.PSObject.Properties.Name -contains 'roots'){
    foreach($root in $export.roots){
      $refs=@($root.texture_refs|Where-Object {-not [string]::IsNullOrWhiteSpace($_.xnb_ref)})
      $roleDetails=@($refs|ForEach-Object {$_.role+'='+$_.xnb_ref})
      $visible=($root.visible_in_game -eq $true)
      if($visible){$visibleCount++}else{$hiddenCount++;$hiddenIds.Add([int]$root.id)|Out-Null}
      $rootIds.Add([int]$root.id)|Out-Null
      $observed++;$rootRefCount += $refs.Count;$nativeFaces += [int]$root.primitive_count
      $rows.Add([pscustomobject]@{
          scene_xml=$s.scene_xml;native_xnb=$s.source_model_xnb;source_xnb_sha256=$s.source_model_xnb_sha256
          kind='NATIVE_BITREE_STATIC_ROOT';original_root_id=[int]$root.id;visible_in_original_XNB=$visible;cast_shadows_in_original_XNB=($root.cast_shadows -eq $true)
          original_effect=$root.effect;source_native_material=$root.material
          original_native_triangles=[int]$root.primitive_count;source_vertex_count=[int]$root.vertex_count;vertex_stride=[int]$root.vertex_stride
          original_UV0_exported=($root.uv0_exported -eq $true);original_texture_role_count=$refs.Count
          original_texture_roles=($roleDetails -join '|');native_physics_collision_independently_proven=$false;native_depth_material_pass_proven=$false
          source_export_metadata_sha256=$sha
      })|Out-Null
    }
  }elseif($s.scene_xml -ceq 'Highlands/hl_s2.xml' -and $export.source_bi_tree_roots -eq 0){
    $id=0
    foreach($native in $export.objects){
      $visible=($native.visible_in_game -eq $true)
      if($visible){$visibleCount++}else{$hiddenCount++;$hiddenIds.Add($id)|Out-Null}
      $rootIds.Add($id)|Out-Null
      $observed++;$animatedCount++;$nativeFaces += [int]$native.triangle_count
      $rows.Add([pscustomobject]@{
         scene_xml=$s.scene_xml;native_xnb=$s.source_model_xnb;source_xnb_sha256=$s.source_model_xnb_sha256
         kind='NATIVE_ANIMATED_MESHPART_TIME_ZERO_ONLY';original_root_id=$id;visible_in_original_XNB=$visible;cast_shadows_in_original_XNB=($native.cast_shadows -eq $true)
         original_effect=('shared_effect_id='+$native.shared_effect_id);source_native_material=$native.name
         original_native_triangles=[int]$native.triangle_count;source_vertex_count=[int]$native.vertex_count;vertex_stride=$null
         original_UV0_exported=($native.uv0_exported -eq $true);original_texture_role_count=0;original_texture_roles='SOURCE_SHARED_EFFECT_NOT_LINKABLE_BY_FAKE_TEXTURE_NAME'
         native_physics_collision_independently_proven=$false;native_depth_material_pass_proven=$false;source_export_metadata_sha256=$sha
      })|Out-Null
      $id++
    }
  }else{throw ('FAIL_CLOSED unsupported source export schema '+$s.scene_xml)}
  if($s.scene_xml -ceq 'Highlands/hl_s2.xml'){
    if($observed -ne 15 -or $nativeFaces -ne 48409 -or $s.native_root_count -ne 0){throw 'FAIL_CLOSED animated t0 Highlands inventory mismatch'}
  }else{
    if($observed -ne $s.native_root_count -or $nativeFaces -ne $s.native_static_triangles){throw ('FAIL_CLOSED native root count/triangles mismatch '+$s.scene_xml)}
  }
  if($hiddenIds.Count -ne $s.native_hidden_root_count){throw ('FAIL_CLOSED native root visibility missing '+$s.scene_xml)}
  $originalFaceCount += $nativeFaces;$allRoleRefs += $rootRefCount
  $scenes.Add([ordered]@{
    scene=$s.scene_xml;source_xnb_sha256=$s.source_model_xnb_sha256
    native_record_count=$observed;original_native_triangles=$nativeFaces;visible_count=$observed-$hiddenIds.Count;hidden_count=$hiddenIds.Count
    hidden_original_root_ids=@($hiddenIds.ToArray());all_original_root_ids=@($rootIds.ToArray());original_native_texture_role_refs=$rootRefCount
    is_special_animated_time_zero=$s.scene_xml.Equals('Highlands/hl_s2.xml',[StringComparison]::Ordinal)
    source_root_metadata_sha256=$sha
  })|Out-Null
}
if($scenes.Count -ne 142){throw 'FAIL_CLOSED 142 source root scene entries required'}
$csv=Join-Path $here 'native_roots_142.csv'
$rows|Export-Csv -LiteralPath $csv -NoTypeInformation -Encoding UTF8
$out=[ordered]@{
 schema='magicka.r7_all_locations_blender.native_root_inventory.v1'
 status='PASS_SOURCE_XNB_VISIBLE_AND_HIDDEN_ROOTS_OFFLINE_ONLY'
 catalog_sha256=(Get-FileHash -LiteralPath (Join-Path $here 'coverage_142.json') -Algorithm SHA256).Hash.ToLowerInvariant()
 native_root_csv_sha256=(Get-FileHash -LiteralPath $csv -Algorithm SHA256).Hash.ToLowerInvariant()
 scenes=$scenes.ToArray()
 scene_count=$scenes.Count
 root_or_animated_mesh_records=$rows.Count
 visible_records=$visibleCount
 hidden_records=$hiddenCount
 special_animated_meshes_t0=$animatedCount
 original_native_triangle_references=$originalFaceCount
 static_original_native_texture_role_refs=$allRoleRefs
 original_collision_verified=0
 native_render_shader_depth_pass_verified=0
}
[IO.File]::WriteAllText((Join-Path $here 'native_roots_index_142.json'),($out|ConvertTo-Json -Depth 15),(New-Object Text.UTF8Encoding($false)))
Write-Output ('ROOT_SOURCE_INVENTORY scenes='+$scenes.Count+' root_mesh_records='+$rows.Count+' visible='+$visibleCount+' hidden='+$hiddenCount+' animatedT0='+$animatedCount+' src_triangles='+$originalFaceCount)
