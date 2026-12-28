# Independent read-only audit of the source-linked Blender assembly.
[CmdletBinding()]
param([string]$CatalogRoot = '')
$ErrorActionPreference='Stop'
$here=(Resolve-Path -LiteralPath $PSScriptRoot).Path
if(!$CatalogRoot) {$CatalogRoot=Join-Path $here 'assembled_142'}
$CatalogRoot=(Resolve-Path -LiteralPath $CatalogRoot).Path
$base=(Resolve-Path (Join-Path $here '..\..')).Path
$progress=Get-Content -LiteralPath (Join-Path $base 'rebuild_all\enclosures\rooms_20261109\scene_progress_142.json') -Raw | ConvertFrom-Json
$manifest=Get-Content -LiteralPath (Join-Path $CatalogRoot 'scene_catalog_142.json') -Raw | ConvertFrom-Json
$rows=New-Object 'System.Collections.Generic.List[object]'
$all=@($manifest.scene_records)
if($all.Count -ne 142 -or @($progress.scenes).Count -ne 142) {throw 'Expected 142 source and packaged scene records'}
$sourceByScene=@{}
foreach($s in $progress.scenes) {
    $key=([string]$s.scene).Replace('\','/').ToLowerInvariant()
    if($sourceByScene.ContainsKey($key)) {throw 'Duplicate original scene'}
    $sourceByScene[$key]=$s
}
function Digest([string]$f) {
    if(!(Test-Path -LiteralPath $f -PathType Leaf)) {return ''}
    (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash
}
$failed=0
foreach($r in $all) {
    $key=([string]$r.scene).Replace('\','/').ToLowerInvariant()
    $issues=New-Object 'System.Collections.Generic.List[string]'
    if(!$sourceByScene.ContainsKey($key)) {$issues.Add('not_in_source')}
    else {
        $original=$sourceByScene[$key]
        if(![string]::Equals([string]$original.original_textured_blend,[string]$r.source_blend,[StringComparison]::OrdinalIgnoreCase)) {
            $issues.Add('source_changed')
        }
        if([string]$original.status -ne [string]$r.reconstruction_status) {$issues.Add('status_changed')}
    }
    $srcSha=Digest ([string]$r.source_blend)
    $dstSha=Digest ([string]$r.catalog_blend)
    if(!$srcSha){$issues.Add('source_missing')}
    if(!$dstSha){$issues.Add('pack_missing')}
    if($srcSha -ne $r.source_blend_sha256){$issues.Add('source_sha_mismatch')}
    if($dstSha -ne $r.catalog_blend_sha256){$issues.Add('packed_sha_mismatch')}
    if($srcSha -ne $dstSha){$issues.Add('copy_not_identical')}
    if([bool]$r.fps_reconstruction_approved -or [bool]$r.native_material_shader_verified) {
        $issues.Add('unsafe_approval')
    }
    if(![string]::IsNullOrEmpty([string]$r.addon_r3_blend)) {
        $expSha=Digest ([string]$r.addon_r3_blend)
        $expPackedSha=Digest ([string]$r.addon_r3_catalog_path)
        if(!$expSha -or !$expPackedSha -or $expSha -ne $r.addon_r3_sha256 -or
            $expPackedSha -ne $r.addon_r3_sha256){$issues.Add('experimental_copy_mismatch')}
        if([bool]$r.addon_r3_approved){$issues.Add('experimental_enabled')}
    }
    if($issues.Count){$failed++}
    $rows.Add([pscustomobject]@{
        scene=$r.scene
        status=if($issues.Count){'FAILED'}else{'VERIFIED'}
        issues=($issues -join '|')
        original_sha256=$srcSha
        catalog_sha256=$dstSha
        experimental=![string]::IsNullOrEmpty([string]$r.addon_r3_blend)
    })
}
$sceneBlends=@(Get-ChildItem -LiteralPath (Join-Path $CatalogRoot 'OriginalTextured') -Recurse -File -Filter '*.blend')
$expBlends=@(Get-ChildItem -LiteralPath (Join-Path $CatalogRoot 'ExperimentalInterior') -Recurse -File -Filter '*.blend')
if($sceneBlends.Count -ne 142 -or $expBlends.Count -ne 6) {
    $failed++; Write-Warning ('Unexpected Blender file counts: '+$sceneBlends.Count+'/'+$expBlends.Count)
}
$game=(Resolve-Path (Join-Path $base '..')).Path
$exe=Digest (Join-Path $game 'Magicka.exe')
$exeBackup=Digest (Join-Path $game 'Magicka.exe.before_firstperson_v11042')
$dll=Digest (Join-Path $game 'PolygonHead.dll')
$dllBackup=Digest (Join-Path $game 'PolygonHead.dll.before_firstperson_v11042')
if(!$exe -or $exe -ne $exeBackup -or !$dll -or $dll -ne $dllBackup) {$failed++;Write-Warning 'Original game hash conflict'}
$result=[ordered]@{
    status=if($failed){'FAIL'}else{'PASS'}
    verified_at_utc=[DateTime]::UtcNow.ToString('o')
    requested_original_blends=142
    available_original_blends=$sceneBlends.Count
    available_experimental_blends=$expBlends.Count
    verified_blends=@($rows | Where-Object status -eq 'VERIFIED').Count
    failed_blends=$failed
    pristine_game_exe=($exe -eq $exeBackup)
    pristine_game_renderer=($dll -eq $dllBackup)
    game_started=$false
}
$rows | Export-Csv -LiteralPath (Join-Path $CatalogRoot 'validate_catalog_142.csv') -NoTypeInformation -Encoding UTF8
$result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $CatalogRoot 'validation.json') -Encoding UTF8
Write-Output ('BLENDER_ASSEMBLY_INDEPENDENT_VALIDATION '+$result.status+' original='+$sceneBlends.Count+'/142 experimental='+$expBlends.Count+'/6 failed='+$failed)
if($failed){exit 2}
