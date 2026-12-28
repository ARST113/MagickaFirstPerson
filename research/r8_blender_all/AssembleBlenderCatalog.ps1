<#
Assemble the complete 142-scene editable Blender catalog in a NEW directory.
The source .blend files, game/XNB files and historic results remain immutable.
Historical six experimental interior projects are quarantined in a separate tree.
This is a file/provenance assembly, NOT authorization to enable MENC in Magicka.
#>
[CmdletBinding()]
param(
    [string]$OutputRoot = '',
    [switch]$ManifestOnly
)
$ErrorActionPreference = 'Stop'
$mod = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$game = (Resolve-Path (Join-Path $mod '..')).Path
$rebuild = Join-Path $mod 'rebuild_all'
$progress = Join-Path $rebuild 'enclosures\rooms_20261109\scene_progress_142.json'
$verifyFiles = @(Get-ChildItem -LiteralPath (Join-Path $rebuild 'verification\results') -Filter 'verify_all_scenes_*.json' -File | Sort-Object LastWriteTime -Descending)
if ($verifyFiles.Count -eq 0) { throw 'No independent all-scenes verification report' }
$verified = Get-Content -LiteralPath $verifyFiles[0].FullName -Raw | ConvertFrom-Json
$source = Get-Content -LiteralPath $progress -Raw | ConvertFrom-Json
if ($null -eq $verified.summary -or @($verified.scenes).Count -ne 142 -or
    @($verified.scenes | Where-Object { $_.status -ne 'verified' -or @($_.errors).Count -gt 0 }).Count -gt 0 -or
    @($source.scenes).Count -ne 142) {
    throw 'Not all 142 original scenes passed the independent source validation'
}
if (@($verified.global_issues).Count -gt 0) { throw 'Source validation has global issues' }
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $PSScriptRoot 'assembled_142'
}
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
$expectedPrefix = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
if (!$OutputRoot.StartsWith($expectedPrefix,[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Output must be a new child inside research/r8_blender_all'
}
$primaryRoot = Join-Path $OutputRoot 'OriginalTextured'
$experimentalRoot = Join-Path $OutputRoot 'ExperimentalInterior'
if (!(Test-Path -LiteralPath $OutputRoot)) {New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null}
if (!(Test-Path -LiteralPath $primaryRoot)) {New-Item -ItemType Directory -Force -Path $primaryRoot | Out-Null}
if (!(Test-Path -LiteralPath $experimentalRoot)) {New-Item -ItemType Directory -Force -Path $experimentalRoot | Out-Null}
function Digest([string]$p) {(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash}
function SafePath([string]$p, [string[]]$allowed) {
    $full=[IO.Path]::GetFullPath($p)
    foreach($root in $allowed) {
        $prefix=[IO.Path]::GetFullPath($root).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
        if ($full.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) {return $true}
    }
    return $false
}
function SafeCopy([string]$sourceFile, [string]$targetFile, [string]$expectedHash) {
    if (!(Test-Path -LiteralPath $sourceFile -PathType Leaf)) {throw "Missing original Blender scene: $sourceFile"}
    $actual = Digest $sourceFile
    if ($expectedHash -and $actual -ne $expectedHash) {throw "Source mutated since check: $sourceFile"}
    if (!(Test-Path -LiteralPath $targetFile -PathType Leaf)) {
        $folder=Split-Path -Parent $targetFile
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        Copy-Item -LiteralPath $sourceFile -Destination $targetFile
    }
    if ((Digest $targetFile) -ne $actual) {
        throw "Packaged scene differs from source: $targetFile"
    }
    return $actual
}
$verifyByScene=@{}
foreach($s in $verified.scenes) {$key=([string]$s.scene).Replace('/','\').ToLowerInvariant();$verifyByScene[$key]=$s}
$allowedSources=@(
    (Join-Path $rebuild 'materialized\scenes'),
    (Join-Path $rebuild 'materialized\models_overlay\scenes')
)
$allowedExperimental=@((Join-Path $mod 'dist\rooms_blender_20261109_r3\Blender'))
$items=New-Object System.Collections.Generic.List[object]
$failures=New-Object System.Collections.Generic.List[string]
$index=0
foreach($entry in @($source.scenes | Sort-Object scene)) {
    $index++
    $scene=([string]$entry.scene).Replace('/','\')
    $key=$scene.ToLowerInvariant()
    if (!$verifyByScene.ContainsKey($key)) {throw "Scene missing from verification: $scene"}
    if (!$scene.EndsWith('.xml',[StringComparison]::OrdinalIgnoreCase) -or
        $scene.Contains('..') -or [IO.Path]::IsPathRooted($scene)) {throw "Unsafe XML scene path: $scene"}
    $sceneRel=$scene.Substring(0,$scene.Length-4) + '.blend'
    $src=[string]$entry.original_textured_blend
    if (!(SafePath $src $allowedSources)) {throw "Unexpected source project: $src"}
    $dst=Join-Path $primaryRoot $sceneRel
    $hash=Digest $src
    $copyHash=$null
    if (!$ManifestOnly) {$copyHash=SafeCopy $src $dst $hash}
    $experimental=$null
    $expDst=$null
    $expSha=$null
    if (![string]::IsNullOrWhiteSpace([string]$entry.reconstructed_blend)) {
        $experimental=[string]$entry.reconstructed_blend
        if (!(SafePath $experimental $allowedExperimental)) {
            throw "Unexpected experimental reconstruction source: $experimental"
        }
        $expDst=Join-Path $experimentalRoot $sceneRel
        $expSha=Digest $experimental
        if (!$ManifestOnly) {$null=SafeCopy $experimental $expDst $expSha}
    }
    $verify=$verifyByScene[$key]
    $class=if ($entry.indoor -eq $true) {'INTERIOR'}
        elseif ($entry.indoor -eq $false) {'OUTDOOR'}
        else {'UNCLASSIFIED'}
    $items.Add([pscustomobject]@{
        scene=$scene.Replace('\','/')
        model=[string]$entry.model
        indoor_class=$class
        reconstruction_status=[string]$entry.status
        source_blend=$src
        source_blend_sha256=$hash
        catalog_blend=$dst
        catalog_blend_sha256=$copyHash
        source_xnb_sha256=$verify.artifacts.xnb.sha256
        source_obj_sha256=$verify.artifacts.obj.sha256
        original_visible_triangles=$verify.exporter_geometry.exported_triangles
        geometry_verified=$true
        textured_source=$true
        native_material_shader_verified=$false
        fps_reconstruction_approved=$false
        addon_r3_blend=$experimental
        addon_r3_sha256=$expSha
        addon_r3_catalog_path=$expDst
        addon_r3_approved=$false
    })
    if($index%20 -eq 0) {Write-Output "CATALOG_ASSEMBLY $index/142"}
}
if($items.Count -ne 142) {throw "Incorrect final catalog count $($items.Count)"}
if(@($items|Where-Object {$_.addon_r3_blend}).Count -ne 6) {throw 'Expected exactly six experimental projects'}
$status=[ordered]@{
    assembled_at_utc=[DateTime]::UtcNow.ToString('o')
    mode=if($ManifestOnly){'manifest_only'}else{'verified_copies'}
    catalog_dir=$OutputRoot
    verification_report=$verifyFiles[0].FullName
    original_scene_count=142
    experimental_interior_count=6
    native_shader_opacity_unverified=$true
    game_started=$false
    original_game_assets_modified=$false
    scene_records=$items.ToArray()
}
$manifestJson=Join-Path $OutputRoot 'scene_catalog_142.json'
$manifestCsv=Join-Path $OutputRoot 'scene_catalog_142.csv'
$status | ConvertTo-Json -Depth 9 | Set-Content -LiteralPath $manifestJson -Encoding UTF8
$items | Export-Csv -LiteralPath $manifestCsv -NoTypeInformation -Encoding UTF8
if((Get-FileHash (Join-Path $game 'Magicka.exe')).Hash -ne
    (Get-FileHash (Join-Path $game 'Magicka.exe.before_firstperson_v11042')).Hash) {
    throw 'Original Magicka.exe altered'
}
if((Get-FileHash (Join-Path $game 'PolygonHead.dll')).Hash -ne
    (Get-FileHash (Join-Path $game 'PolygonHead.dll.before_firstperson_v11042')).Hash) {
    throw 'Original PolygonHead.dll altered'
}
Write-Output "ASSEMBLE_BLENDER_CATALOG_PASS scenes=142 experiments=6 game_stopped=true manifest=$manifestJson"
