# Source-pinned read-only mapping of all-scene exporter JSON + MTL to original
# Magicka XNBs and prospective PNGs. The ONLY outputs are sidecars in textures/.
# No Blender, no .blend opens/writes, no game content writes.
param([switch]$WriteSidecars)
$ErrorActionPreference = 'Stop'
$tool = [System.IO.Path]::GetFullPath($PSScriptRoot)
$game = [System.IO.Path]::GetFullPath((Join-Path $tool '..\..\..'))
$exportRoot = [System.IO.Path]::GetFullPath(
    (Join-Path $game 'FirstPersonMod\rebuild_all\output\geometry_obj'))
$assets = [System.IO.Path]::GetFullPath((Join-Path $game 'Content\Levels\Textures'))
$blends = [System.IO.Path]::GetFullPath(
    (Join-Path $game 'FirstPersonMod\rebuild_all\output\blender_scenes'))
$outRoot = [System.IO.Path]::GetFullPath((Join-Path $tool 'png'))
$sourceFiles = @(Get-ChildItem -LiteralPath $exportRoot -Recurse -File -Filter '*.export.json' |
    Sort-Object FullName)
$rows = New-Object 'System.Collections.Generic.List[object]'
$sceneRows = New-Object 'System.Collections.Generic.List[object]'
$jsonRefs = 0
$emptyRefs = 0
$badMtl = 0
$badPaths = 0
$missingFiles = 0
$missingPng = 0
$matchedMtl = 0
$materials = 0
$visibleMaterials = 0

foreach ($f in $sourceFiles) {
    $document = Get-Content -LiteralPath $f.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    $relJson = $f.FullName.Substring($exportRoot.TrimEnd('\').Length).TrimStart('\')
    if (-not $relJson.EndsWith('.export.json',[StringComparison]::OrdinalIgnoreCase)) {
        throw ('Unexpected manifest name: '+$relJson)
    }
    $relScene = $relJson.Substring(0,$relJson.Length-('.export.json'.Length)).Replace('\','/')
    $mtlPath = Join-Path $f.DirectoryName ([string]$document.mtl)
    $blendPath = Join-Path $blends ($relScene.Replace('/','\')+'.blend')
    $mtlRefs = @{}
    $materialNames = @{}
    $mtlPresent = Test-Path -LiteralPath $mtlPath -PathType Leaf
    if ($mtlPresent) {
        $material = $null
        foreach($line in [System.IO.File]::ReadLines($mtlPath)) {
            if($line.StartsWith('newmtl ')) {
                $material = $line.Substring(7).Trim()
                $materialNames[$material] = $true
            }
            elseif($line -match '^# xnb_ref_(\S+)\s+(.*)$' -and $material) {
                $mtlRefs[$material+'|'+$matches[1]]=$matches[2].Trim()
            }
        }
    }
    $roots = @($document.roots)
    $sceneRefs = 0
    foreach($root in $roots) {
        ++$materials
        if ($root.exported -and $root.visible_in_game) { ++$visibleMaterials }
        $mat=[string]$root.material
        foreach($ref in @($root.texture_refs)) {
            $role=[string]$ref.role
            $raw=[string]$ref.xnb_ref
            $mtlKey=$mat+'|'+$role
            $expected = if([string]::IsNullOrEmpty($raw)){'<none>'}else{$raw}
            $mtlStatus = if (-not $mtlPresent){'MTL_MISSING'}
                elseif (-not $materialNames.ContainsKey($mat)){'MATERIAL_MISSING'}
                elseif (-not $mtlRefs.ContainsKey($mtlKey)){'ROLE_MISSING'}
                elseif ($mtlRefs[$mtlKey] -cne $expected){'ROLE_VALUE_MISMATCH'}
                else {'MATCH'}
            if($mtlStatus -ne 'MATCH') { ++$badMtl } else { ++$matchedMtl }
            if([string]::IsNullOrEmpty($raw)) {
                ++$emptyRefs
                continue
            }
            ++$jsonRefs
            ++$sceneRefs
            $status='UNRESOLVED'
            $assetRel=''
            $pngRel=''
            $xnbExists=$false
            $pngExists=$false
            $rawParts=$raw.Replace('/','\').Split([char]'\')
            if($rawParts.Length -ge 3 -and $rawParts[0] -eq '..' -and
                $rawParts[1] -ieq 'Textures' -and
                @($rawParts|Where-Object {$_ -eq '..' -and $_ -ne $rawParts[0]}).Count -le 1) {
                $tail=@($rawParts[2..($rawParts.Length-1)])
                $badSegment=@($tail|Where-Object {
                    $_ -eq '' -or $_ -eq '.' -or $_ -eq '..' -or $_.IndexOf(':') -ge 0 -or
                    $_.IndexOf('*') -ge 0 -or $_.IndexOf('?') -ge 0
                })
                if($badSegment.Count -eq 0) {
                    $relNoExt=$tail -join '\'
                    if($relNoExt.EndsWith('.xnb',[StringComparison]::OrdinalIgnoreCase)) {
                        $relNoExt=$relNoExt.Substring(0,$relNoExt.Length-4)
                    }
                    $assetRel=$relNoExt.Replace('\','/')+'.xnb'
                    $pngRel='png/'+$relNoExt.Replace('\','/')+'.png'
                    $assetPath=[System.IO.Path]::GetFullPath((Join-Path $assets $assetRel.Replace('/','\')))
                    $pngPath=[System.IO.Path]::GetFullPath((Join-Path $tool $pngRel.Replace('/','\')))
                    if($assetPath.StartsWith($assets.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase) -and
                       $pngPath.StartsWith($tool.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)) {
                        $xnbExists=Test-Path -LiteralPath $assetPath -PathType Leaf
                        $pngExists=Test-Path -LiteralPath $pngPath -PathType Leaf
                        $status=if($xnbExists){'SOURCE_FOUND'}else{'SOURCE_MISSING'}
                    } else { $status='PATH_ESCAPE' }
                } else { $status='BAD_ASSET_SEGMENT' }
            } else { $status='UNRECOGNIZED_REF' }
            if($status -in @('UNRECOGNIZED_REF','PATH_ESCAPE','BAD_ASSET_SEGMENT')){++$badPaths}
            if(-not $xnbExists){++$missingFiles}
            if(-not $pngExists){++$missingPng}
            $suggestedUse= if($role -in @('diffuse0','diffuse1','additive_diffuse0')){
                'BaseColor_sRGB'
            } elseif($role -in @('normal0','normal1')){
                'NormalMap_NonColor'
            } elseif($role -in @('material0','material1')){
                'PackedMaterial_NonColor_REVIEW'
            } elseif($role -eq 'reflection_cube'){
                'Environment_REVIEW'
            } else {'UnknownRole_REVIEW'}
            $rows.Add([PSCustomObject]@{
                scene=$relScene; scene_xnb=[string]$document.source_file;
                scene_xnb_sha256=[string]$document.source_sha256;
                material=$mat; root_id=[int]$root.id; role=$role; xnb_ref_raw=$raw;
                source_asset_relative=$assetRel; expected_png_relative=$pngRel;
                source_status=$status; mtl_status=$mtlStatus;
                png_present=$pngExists; exported=[bool]$root.exported;
                uv0_exported=[bool]$root.uv0_exported;
                visible_in_game=[bool]$root.visible_in_game; suggested_use=$suggestedUse;
                export_manifest_relative=$relJson.Replace('\','/')
            })
        }
    }
    $sceneRows.Add([PSCustomObject]@{
        scene=$relScene; original_xnb=[string]$document.source_file;
        xnb_sha256=[string]$document.source_sha256;
        root_count=$roots.Count; nonempty_refs=$sceneRefs;
        source_export_json=$relJson.Replace('\','/');
        export_json_sha256=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant();
        mtl_relative=if($mtlPresent){$mtlPath.Substring($exportRoot.TrimEnd('\').Length).TrimStart('\').Replace('\','/')}else{''};
        mtl_sha256=if($mtlPresent){(Get-FileHash -LiteralPath $mtlPath -Algorithm SHA256).Hash.ToLowerInvariant()}else{''};
        mtl_present=$mtlPresent; blender_blend_present=(Test-Path -LiteralPath $blendPath -PathType Leaf)
    })
}
$uniqueAssets=@($rows|Where-Object { $_.source_asset_relative }|
    Select-Object -ExpandProperty source_asset_relative -Unique)
$roleCounts=@($rows|Group-Object role|Sort-Object Count -Descending|
    ForEach-Object{[PSCustomObject]@{role=$_.Name;uses=$_.Count}})
$summary=[PSCustomObject]@{
    schema='magicka-material-sidecar-preflight-v1';
    manifests_examined=$sourceFiles.Count; scenes_with_blend=@($sceneRows|Where-Object {$_.blender_blend_present}).Count;
    roots=$materials; visible_exported_roots=$visibleMaterials;
    nonempty_role_refs=$jsonRefs; empty_role_refs=$emptyRefs;
    unique_source_textures=$uniqueAssets.Count;
    refs_missing_source=$missingFiles; refs_missing_png=$missingPng;
    unexpected_texture_paths=$badPaths;
    matched_mtl_comments=$matchedMtl; mtl_comment_mismatches=$badMtl;
    by_role=$roleCounts; mapping_is_read_only=$true;
    note='Materials are scene-qualified. PNG relink requires same scene + material and original role; no .blend or .mtl is changed.'
}
Write-Host ('MATERIAL PREFLIGHT: '+($summary|ConvertTo-Json -Compress -Depth 6))
if($WriteSidecars) {
    $dest=Join-Path $tool 'material_sidecars'
    if(-not (Test-Path -LiteralPath $dest)){ $null=New-Item -Path $dest -ItemType Directory }
    $rows|Export-Csv -LiteralPath (Join-Path $dest 'material_roles.csv') -NoTypeInformation -Encoding UTF8
    $sceneRows|Export-Csv -LiteralPath (Join-Path $dest 'scene_sources.csv') -NoTypeInformation -Encoding UTF8
    $summary|ConvertTo-Json -Depth 7|Set-Content -LiteralPath (Join-Path $dest 'SUMMARY.json') -Encoding UTF8
    Write-Host ('Sidecars written inside '+$dest)
}
