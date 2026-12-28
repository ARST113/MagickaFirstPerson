# Source-SHA and decoded-PNG-SHA verification for 142-scene role catalog.
# Reads-only Content and all reconstructed outputs; writes sidecars in textures/.
param([switch]$WriteSidecars)
$ErrorActionPreference='Stop'
$folder=[IO.Path]::GetFullPath($PSScriptRoot)
$game=[IO.Path]::GetFullPath((Join-Path $folder '..\..\..'))
$side=Join-Path $folder 'material_sidecars'
$roles=@(Import-Csv -LiteralPath (Join-Path $side 'FINAL_material_roles.csv'))
$groups=@($roles|Where-Object {
    $_.mapped_source_root -and $_.mapped_source_relative
}|Group-Object {($_.mapped_source_root+'/'+$_.mapped_source_relative).ToLowerInvariant()})
$unique=New-Object 'System.Collections.Generic.List[object]'
$invalid=0
$cubeRefs=0
foreach($g in $groups){
    $item=$g.Group[0]
    $root=[string]$item.mapped_source_root
    $rel=[string]$item.mapped_source_relative
    if($root -notin @('Content/Levels/Textures','Content/Models')) {
        ++$invalid;continue
    }
    $native=[IO.Path]::GetFullPath((Join-Path $game ($root+'/'+$rel).Replace('/','\')))
    $rootAbsolute=[IO.Path]::GetFullPath((Join-Path $game $root.Replace('/','\')))
    if(!$native.StartsWith($rootAbsolute.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){
        ++$invalid;continue
    }
    $nativeExists=Test-Path -LiteralPath $native -PathType Leaf
    $nativeHash=if($nativeExists){(Get-FileHash -LiteralPath $native -Algorithm SHA256).Hash.ToLowerInvariant()}else{''}
    $png=[string]$item.mapped_png_relative
    $pngPath=if($png){[IO.Path]::GetFullPath((Join-Path $folder $png.Replace('/','\')))}else{''}
    $pngExists=[bool]($pngPath -and $pngPath.StartsWith($folder.TrimEnd('\')+'\',
        [StringComparison]::OrdinalIgnoreCase) -and
        (Test-Path -LiteralPath $pngPath -PathType Leaf))
    $pngHash=if($pngExists){(Get-FileHash -LiteralPath $pngPath -Algorithm SHA256).Hash.ToLowerInvariant()}else{''}
    $cubeMetadata=''
    if(!$pngExists -and $root -eq 'Content/Levels/Textures' -and $rel -match '^Sky/SkyCube[^/]+\.xnb$'){
        $cubeMetadata='cube/'+[IO.Path]::GetFileNameWithoutExtension($rel)+'/cube.json'
    }
    $cubeValid=$false
    if($cubeMetadata){
        $metaPath=Join-Path $folder $cubeMetadata.Replace('/','\')
        if(Test-Path -LiteralPath $metaPath -PathType Leaf){
            $meta=Get-Content -LiteralPath $metaPath -Raw -Encoding UTF8|ConvertFrom-Json
            $cubeValid=$nativeExists -and $nativeHash -ceq [string]$meta.source_sha256
            if($cubeValid){
                foreach($face in @($meta.faces)){
                    $facePath=Join-Path (Split-Path -Parent $metaPath) ([string]$face.png)
                    if(-not (Test-Path -LiteralPath $facePath -PathType Leaf) -or
                        (Get-FileHash -LiteralPath $facePath -Algorithm SHA256).Hash.ToLowerInvariant() -cne
                            ([string]$face.png_sha256).ToLowerInvariant()){
                        $cubeValid=$false;break
                    }
                }
            }
        }
    }
    $status=if(!$nativeExists){'SOURCE_MISSING'}
        elseif($pngExists){'PNG_VERIFIED'}
        elseif($cubeValid){'CUBE_SIX_FACES_VERIFIED_REQUIRES_ENV_MATERIAL'}
        else{'IMAGE_UNAVAILABLE'}
    if($cubeValid){$cubeRefs+=$g.Count}
    $unique.Add([PSCustomObject]@{
        root=$root;relative_xnb=$rel;source_sha256=$nativeHash;
        source_bytes=if($nativeExists){[long](Get-Item -LiteralPath $native).Length}else{[long]0};
        role_references=$g.Count;scenes=@($g.Group|Select-Object -ExpandProperty scene -Unique).Count;
        roles=(@($g.Group|Select-Object -ExpandProperty role -Unique|Sort-Object)-join ',');
        png=$png;png_sha256=$pngHash;
        png_bytes=if($pngExists){[long](Get-Item -LiteralPath $pngPath).Length}else{[long]0};
        cube_metadata=$cubeMetadata;status=$status
    })
}
$cubeCatalog=New-Object 'System.Collections.Generic.List[object]'
$cubeRoot=Join-Path $folder 'cube'
foreach($dir in @(Get-ChildItem -LiteralPath $cubeRoot -Directory -ErrorAction SilentlyContinue|Sort-Object Name)){
    $metaPath=Join-Path $dir.FullName 'cube.json'
    if(!(Test-Path -LiteralPath $metaPath -PathType Leaf)){continue}
    $c=Get-Content -LiteralPath $metaPath -Raw -Encoding UTF8|ConvertFrom-Json
    $original=[string]$c.source_absolute
    $hash=if(Test-Path -LiteralPath $original -PathType Leaf){
        (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash.ToLowerInvariant()
    }else{''}
    $facesOk=0
    foreach($f in @($c.faces)){
        $path=Join-Path $dir.FullName ([string]$f.png)
        if((Test-Path -LiteralPath $path -PathType Leaf) -and
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -ceq
                ([string]$f.png_sha256).ToLowerInvariant()){$facesOk++}
    }
    $cubeCatalog.Add([PSCustomObject]@{
        name=$dir.Name;source_sha256=$hash;
        source_matches_metadata=($hash -ceq [string]$c.source_sha256);
        faces_verified=$facesOk;native_surface_format=[string]$c.xna_surface_format_name;
        side=[int]$c.face_size;native_cube_face_order=[string]$c.face_index_order_from_original_xna3;
        metadata_relative='cube/'+$dir.Name+'/cube.json'
    })
}
$summary=[PSCustomObject]@{
    schema='magicka-final-texture-source-png-and-cubemap-audit-v1';
    scene_count=@((Import-Csv -LiteralPath (Join-Path $side 'FINAL_scene_sources.csv'))).Count;
    role_references=$roles.Count;
    unique_source_assets=$unique.Count;
    invalid_source_paths=$invalid;
    verified_png_assets=@($unique|Where-Object {$_.status -eq 'PNG_VERIFIED'}).Count;
    verified_png_role_references=@($unique|Where-Object {$_.status -eq 'PNG_VERIFIED'}|
        Measure-Object role_references -Sum).Sum;
    cubemap_assets_with_six_faces=@($cubeCatalog|Where-Object {
        $_.source_matches_metadata -and $_.faces_verified -eq 6
    }).Count;
    cubemap_role_references=$cubeRefs;
    pending_or_missing_assets=@($unique|Where-Object {
        $_.status -in @('IMAGE_UNAVAILABLE','SOURCE_MISSING')
    }).Count;
    by_status=@($unique|Group-Object status|ForEach-Object {
        [PSCustomObject]@{status=$_.Name;assets=$_.Count}
    });
    note='Native TextureCube faces remain raw orientation. No automatic equirectangular/Blender environment texture reconstruction is claimed.'
}
Write-Host ('FINAL TEXTURE SHA AUDIT: '+($summary|ConvertTo-Json -Compress -Depth 6))
if($WriteSidecars){
    $unique|Export-Csv -LiteralPath (Join-Path $side 'FINAL_unique_assets_sha256.csv') -NoTypeInformation -Encoding UTF8
    $cubeCatalog|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $folder 'CUBE_CATALOG.json') -Encoding UTF8
    $summary|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $side 'FINAL_AUDIT.json') -Encoding UTF8
}
