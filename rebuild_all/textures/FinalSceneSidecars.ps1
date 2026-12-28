# Merge newly recovered three Challenges + animated Highlands + old wc_s1 pilot
# into final 142-scene texture sidecars. Reads all originals, writes ONLY
# textures/material_sidecars/FINAL_*. No Blender launch or edit.
param([switch]$WriteSidecars)
$ErrorActionPreference='Stop'
$tool=[IO.Path]::GetFullPath($PSScriptRoot)
$game=[IO.Path]::GetFullPath((Join-Path $tool '..\..\..'))
$geo=Join-Path $game 'FirstPersonMod\rebuild_all\output\geometry_obj'
$pilot=Join-Path $game 'FirstPersonMod\rebuild_all\exports\wc_s1.export.json'
$blendRoot=Join-Path $game 'FirstPersonMod\rebuild_all\output\blender_scenes'
$side=Join-Path $tool 'material_sidecars'
$srcRoles=Join-Path $side 'material_roles_resolved.csv'
$srcScenes=Join-Path $side 'scene_sources.csv'
if(!(Test-Path $srcRoles) -or !(Test-Path $srcScenes)){
    throw 'MaterialPreflight and RefreshMaterialCoverage sidecars are required'
}
$roleRows=New-Object 'System.Collections.Generic.List[object]'
$sceneRows=New-Object 'System.Collections.Generic.List[object]'
foreach($row in @(Import-Csv -LiteralPath $srcRoles)){
    $row.export_manifest_relative='output/geometry_obj/'+$row.export_manifest_relative
    $roleRows.Add($row)
}
foreach($row in @(Import-Csv -LiteralPath $srcScenes)){
    $row.source_export_json='output/geometry_obj/'+$row.source_export_json
    if($row.mtl_relative){$row.mtl_relative='output/geometry_obj/'+$row.mtl_relative}
    $row|Add-Member -NotePropertyName manifest_schema -NotePropertyValue 'standard' -Force
    $sceneRows.Add($row)
}
$seen=@{}
foreach($row in $sceneRows){$seen[([string]$row.scene).ToLowerInvariant()]=$true}
$newScenes=New-Object 'System.Collections.Generic.List[string]'
$animatedEffects=New-Object 'System.Collections.Generic.List[object]'
$foundModels=0
$foundTextures=0

function ResolveNative($raw) {
    $p=([string]$raw).Replace('/','\').Split([char]'\')
    $depth=0
    while($depth -lt $p.Length -and $p[$depth] -eq '..'){$depth++}
    if($depth -ge $p.Length){return $null}
    $category=[string]$p[$depth]
    $root=if($category -ieq 'Textures' -and $depth -in @(1,2)){'Content/Levels/Textures'}
          elseif($category -ieq 'Models' -and $depth -in @(2,3)){'Content/Models'}
          else{''}
    if(-not $root -or $depth+1 -ge $p.Length){return $null}
    $tail=@($p[($depth+1)..($p.Length-1)])
    foreach($s in $tail){
        if($s -in @('','.', '..') -or $s.IndexOf(':') -ge 0 -or
           $s.IndexOf('*') -ge 0 -or $s.IndexOf('?') -ge 0){return $null}
    }
    $relative=$tail -join '/'
    if(-not $relative.EndsWith('.xnb',[StringComparison]::OrdinalIgnoreCase)){
        $relative+='.xnb'
    }
    $src=Join-Path $game ($root+'/'+$relative).Replace('/','\')
    $pngPrefix=if($root -eq 'Content/Models'){'png_models'}else{'png'}
    $png=$pngPrefix+'/'+[IO.Path]::ChangeExtension($relative,'.png').Replace('\','/')
    $pngAbsolute=Join-Path $tool $png.Replace('/','\')
    return [PSCustomObject]@{
        root=$root;relative=$relative;
        exists=(Test-Path -LiteralPath $src -PathType Leaf);
        png=$png;png_exists=(Test-Path -LiteralPath $pngAbsolute -PathType Leaf)
    }
}
function NewRole($scene,$doc,$mat,$id,$role,$raw,$effect,$visible,$uv,$manifest,$mtlStatus){
    $asset=ResolveNative $raw
    $status=if(!$asset){'UNRECOGNIZED_REF'}
        elseif(!$asset.exists){'SOURCE_MISSING'}
        elseif($asset.png_exists){
            if($asset.root -eq 'Content/Models'){'READY_MODEL_PNG'}else{'READY_PNG'}
        }else{'PENDING_OR_UNSUPPORTED'}
    $suggest=if($role -in @('diffuse0','diffuse1','additive_diffuse0')){'BaseColor_sRGB'}
       elseif($role -in @('normal0','normal1','animated_liquid_normal')){'NormalMap_NonColor'}
       elseif($role -in @('material0','material1')){'PackedMaterial_NonColor_REVIEW'}
       else{'UnknownRole_REVIEW'}
    return [PSCustomObject][ordered]@{
        scene=$scene;scene_xnb=[string]$doc.source_file;
        scene_xnb_sha256=[string]$doc.source_sha256;
        material=$mat;root_id=$id;role=$role;xnb_ref_raw=$raw;
        source_asset_relative=if($asset){$asset.relative}else{''};
        expected_png_relative=if($asset){$asset.png}else{''};
        source_status=if($asset){if($asset.exists){'SOURCE_FOUND'}else{'SOURCE_MISSING'}}else{'UNRECOGNIZED_REF'};
        mtl_status=$mtlStatus;png_present=if($asset){$asset.png_exists}else{$false};
        exported=$true;uv0_exported=[bool]$uv;visible_in_game=[bool]$visible;
        suggested_use=$suggest;export_manifest_relative=$manifest;
        mapped_source_root=if($asset){$asset.root}else{''};
        mapped_source_relative=if($asset){$asset.relative}else{''};
        mapped_source_exists=if($asset){$asset.exists}else{$false};
        mapped_png_relative=if($asset){$asset.png}else{''};
        mapped_png_exists=if($asset){$asset.png_exists}else{$false};
        scope_status=$status
    }
}

$manifests=@(Get-ChildItem -LiteralPath $geo -Recurse -File -Filter '*.export.json'|
    Sort-Object FullName)
$manifests+=@(Get-Item -LiteralPath $pilot)
foreach($f in $manifests){
    $relative=if($f.FullName.StartsWith($geo,[StringComparison]::OrdinalIgnoreCase)){
        $f.FullName.Substring($geo.TrimEnd('\').Length).TrimStart('\').Replace('\','/')
    }else{'WizardCastle/wc_s1.export.json'}
    $scene=$relative.Substring(0,$relative.Length-('.export.json'.Length))
    if($seen.ContainsKey($scene.ToLowerInvariant())){continue}
    $doc=Get-Content -LiteralPath $f.FullName -Raw -Encoding UTF8|ConvertFrom-Json
    $mtl=Join-Path $f.DirectoryName ([string]$doc.mtl)
    if(!(Test-Path -LiteralPath $mtl -PathType Leaf)){
        throw ('Referenced MTL missing: '+$mtl)
    }
    $materialRefs=@{}
    $mtlMaterials=@{}
    $nativeLiquid=@{}
    $current=''
    foreach($line in [IO.File]::ReadLines($mtl)){
        if($line.StartsWith('newmtl ')){
            $current=$line.Substring(7).Trim()
            $mtlMaterials[$current]=$true
        }
        elseif($line -match '^# xnb_ref_(\S+)\s+(.*)$' -and $current){
            $materialRefs[$current+'|'+$matches[1]]=$matches[2].Trim()
        }
        elseif($line -match '^# native_xnb_(\S+)\s+(.*)$' -and $current){
            $nativeLiquid[$current+'|'+$matches[1]]=$matches[2].Trim()
        }
    }
    $relManifest=if($scene -eq 'WizardCastle/wc_s1'){'exports/wc_s1.export.json'}
        else {'output/geometry_obj/'+$relative}
    $count=0;$schema=''
    if($doc.PSObject.Properties['roots'] -and $doc.roots){
        $schema='standard'
        foreach($r in @($doc.roots)){
            foreach($ref in @($r.texture_refs)){
                $raw=[string]$ref.xnb_ref
                if(-not $raw){continue}
                $role=[string]$ref.role
                $mat=[string]$r.material
                $key=$mat+'|'+$role
                $mtlStatus=if(!$mtlMaterials.ContainsKey($mat)){'MATERIAL_NOT_EXPORTED'}
                    elseif(!$materialRefs.ContainsKey($key)){'MISSING_MTL_ROLE'}
                    elseif($materialRefs[$key] -cne $raw){'DIFFERENT_MTL_REF'}
                    else{'MATCH'}
                $roleRow=NewRole $scene $doc $mat ([int]$r.id) $role $raw ([string]$r.effect) ([bool]$r.visible_in_game) ([bool]$r.uv0_exported) $relManifest $mtlStatus
                $roleRows.Add($roleRow)
                ++$count
            }
        }
    }
    elseif($doc.PSObject.Properties['objects'] -and $doc.objects){
        $schema='animated_shared_effects'
        $objects=@($doc.objects)
        foreach($o in $objects){
            # Shared Effect IDs are NOT texture refs. Keep them in an explicit
            # audit sidecar rather than fabricating diffuse/image assignments.
            $animatedEffects.Add([PSCustomObject]@{
                scene=$scene;source_xnb_sha256=[string]$doc.source_sha256;
                object=[string]$o.name;material=[string]$o.name;
                kind=[string]$o.kind;native_shared_effect_id=[int]$o.shared_effect_id;
                visible_in_game=[bool]$o.visible_in_game;
                texture_status='UNKNOWN_SHARED_EFFECT_IMAGE';
                source_manifest=$relManifest
            })
            if($o.kind -eq 'animated_liquid'){
                $key=([string]$o.name)+'|normal'
                $raw=[string]$nativeLiquid[$key]
                if($raw -and $raw -ne '<none>'){
                    $index=[int](([string]$o.name) -replace '^animated_g','')
                    $roleRow=NewRole $scene $doc ([string]$o.name) $index 'animated_liquid_normal' $raw 'AnimatedLiquid' ([bool]$o.visible_in_game) ([bool]$o.uv0_exported) $relManifest 'MATCH_NATIVE_LIQUID_MTL'
                    $roleRows.Add($roleRow)
                    ++$count
                }
            }
        }
    }
    else {throw ('Unrecognized scene source schema: '+$relative)}
    $blend=Join-Path $blendRoot ($scene.Replace('/','\')+'.blend')
    $relMTL=if($scene -eq 'WizardCastle/wc_s1'){'exports/wc_s1.mtl'}
        else {'output/geometry_obj/'+$mtl.Substring($geo.TrimEnd('\').Length).TrimStart('\').Replace('\','/')}
    $rootCount=if($schema -eq 'standard'){@($doc.roots).Count}else{@($doc.objects).Count}
    $sceneRows.Add([PSCustomObject]@{
        scene=$scene;original_xnb=[string]$doc.source_file;
        xnb_sha256=[string]$doc.source_sha256;
        root_count=$rootCount;nonempty_refs=$count;
        source_export_json=$relManifest;
        export_json_sha256=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant();
        mtl_relative=$relMTL;
        mtl_sha256=(Get-FileHash -LiteralPath $mtl -Algorithm SHA256).Hash.ToLowerInvariant();
        mtl_present=$true;
        blender_blend_present=(Test-Path -LiteralPath $blend -PathType Leaf);
        manifest_schema=$schema
    })
    $seen[$scene.ToLowerInvariant()]=$true
    $newScenes.Add($scene+' ['+$schema+'] refs='+$count)
}
$summary=[PSCustomObject]@{
    schema='magicka-final-142-source-provenance-v1';
    source_scene_count=$sceneRows.Count;
    blended_scene_count=@($sceneRows|Where-Object {$_.blender_blend_present -eq $true -or $_.blender_blend_present -eq 'True'}).Count;
    standard_scenes=@($sceneRows|Where-Object {$_.manifest_schema -eq 'standard'}).Count;
    animated_scenes=@($sceneRows|Where-Object {$_.manifest_schema -eq 'animated_shared_effects'}).Count;
    total_explicit_role_rows=$roleRows.Count;
    explicit_ready_level_png_refs=@($roleRows|Where-Object {$_.scope_status -eq 'READY_PNG'}).Count;
    explicit_ready_models_png_refs=@($roleRows|Where-Object {$_.scope_status -eq 'READY_MODEL_PNG'}).Count;
    explicit_pending_cube_png_refs=@($roleRows|Where-Object {$_.scope_status -eq 'PENDING_OR_UNSUPPORTED'}).Count;
    native_shared_effect_objects=$animatedEffects.Count;
    new_scenes=@($newScenes);
    note='Highlands shared effect IDs are NOT texture names; only explicit animated_liquid native MTL normal references mapped. Existing .blend/MTL/OBJ unchanged.'
}
Write-Host ('FINAL SCENE SOURCE COVERAGE: '+($summary|ConvertTo-Json -Compress -Depth 7))
if($WriteSidecars){
    $roleRows|Export-Csv -LiteralPath (Join-Path $side 'FINAL_material_roles.csv') -NoTypeInformation -Encoding UTF8
    $sceneRows|Export-Csv -LiteralPath (Join-Path $side 'FINAL_scene_sources.csv') -NoTypeInformation -Encoding UTF8
    $animatedEffects|Export-Csv -LiteralPath (Join-Path $side 'FINAL_animated_shared_effects.csv') -NoTypeInformation -Encoding UTF8
    $summary|ConvertTo-Json -Depth 7|Set-Content -LiteralPath (Join-Path $side 'FINAL_SUMMARY.json') -Encoding UTF8
}
