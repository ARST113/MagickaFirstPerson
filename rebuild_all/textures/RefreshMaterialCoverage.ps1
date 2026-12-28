# Enrich the source-pinned scene/material/role manifest with actual PNG coverage.
# Input: previously generated material_sidecars/material_roles.csv.
# Output: ONLY fresh material_sidecars/* files. Does not decode, open Blender,
# edit game Content, or modify original OBJ/MTL/BLEND.
param([switch]$WriteSidecars)
$ErrorActionPreference = 'Stop'
$folder = [System.IO.Path]::GetFullPath($PSScriptRoot)
$gameRoot = [System.IO.Path]::GetFullPath((Join-Path $folder '..\..\..'))
$csv = Join-Path $folder 'material_sidecars\material_roles.csv'
if (-not (Test-Path -LiteralPath $csv -PathType Leaf)) {
    throw 'material_roles.csv missing; run MaterialPreflight.ps1 -WriteSidecars'
}
$items = @(Import-Csv -LiteralPath $csv)
$linked = New-Object 'System.Collections.Generic.List[object]'
$sources = @{}
foreach ($record in $items) {
    $raw = [string]$record.xnb_ref_raw
    $parts = $raw.Replace('/','\').Split([char]'\')
    $sourceRoot = ''
    $relative = ''
    # XNA mesh effects store relative paths from several level/model depths:
    #   ..\Textures / ..\..\Textures -> Content/Levels/Textures
    #   ..\..\Models / ..\..\..\Models -> Content/Models
    # The actual target is always checked against the source-root boundary.
    $parents=0
    while($parents -lt $parts.Length -and $parts[$parents] -eq '..') { ++$parents }
    if($parents -lt $parts.Length -and
        (($parts[$parents] -ieq 'Textures' -and $parents -in @(1,2)) -or
         ($parts[$parents] -ieq 'Models' -and $parents -in @(2,3))) -and
        $parts.Length -gt ($parents+1)) {
        if($parts[$parents] -ieq 'Textures') { $sourceRoot='Content/Levels/Textures' }
        else { $sourceRoot='Content/Models' }
        $tail = @($parts[($parents+1)..($parts.Length-1)])
        $bad = @($tail | Where-Object {
            $_ -eq '' -or $_ -eq '.' -or $_ -eq '..' -or
            $_.IndexOf(':') -ge 0 -or $_.IndexOf('*') -ge 0 -or $_.IndexOf('?') -ge 0
        })
        if($bad.Count -eq 0) {
            $relative=($tail -join '/')
            if(-not $relative.EndsWith('.xnb',[StringComparison]::OrdinalIgnoreCase)) {
                $relative += '.xnb'
            }
        }
    }
    $sourceFull = ''
    $pngFull = ''
    $pngRelative = ''
    $sourcePresent = $false
    $pngPresent = $false
    if($sourceRoot) {
        $sourceFull=[System.IO.Path]::GetFullPath(
            (Join-Path $gameRoot ($sourceRoot+'/'+$relative).Replace('/','\')))
        $sourceParent=[System.IO.Path]::GetFullPath(
            (Join-Path $gameRoot $sourceRoot.Replace('/','\')))
        if($sourceFull.StartsWith($sourceParent.TrimEnd('\')+'\',
            [StringComparison]::OrdinalIgnoreCase)) {
            $sourcePresent=Test-Path -LiteralPath $sourceFull -PathType Leaf
        } else {$sourceRoot='INVALID_PATH'}
        if($sourceRoot -in @('Content/Levels/Textures','Content/Models')) {
            $prefix = if($sourceRoot -eq 'Content/Models'){'png_models/'}else{'png/'}
            $pngRelative=$prefix+[System.IO.Path]::ChangeExtension($relative,'.png').Replace('\','/')
            $pngFull=[System.IO.Path]::GetFullPath((Join-Path $folder $pngRelative.Replace('/','\')))
            if($pngFull.StartsWith($folder.TrimEnd('\')+'\',
                [StringComparison]::OrdinalIgnoreCase)) {
                $pngPresent=Test-Path -LiteralPath $pngFull -PathType Leaf
            }
        }
    }
    $record | Add-Member -NotePropertyName mapped_source_root -NotePropertyValue $sourceRoot -Force
    $record | Add-Member -NotePropertyName mapped_source_relative -NotePropertyValue $relative -Force
    $record | Add-Member -NotePropertyName mapped_source_exists -NotePropertyValue $sourcePresent -Force
    $record | Add-Member -NotePropertyName mapped_png_relative -NotePropertyValue $pngRelative -Force
    $record | Add-Member -NotePropertyName mapped_png_exists -NotePropertyValue $pngPresent -Force
    $scopeStatus = if($sourceRoot -eq 'Content/Models' -and $pngPresent){'READY_MODEL_PNG'}
        elseif($sourceRoot -eq 'Content/Models'){'PENDING_MODEL_PNG'}
        elseif(-not $sourceRoot){'UNRECOGNIZED'}
        elseif($sourceRoot -eq 'INVALID_PATH'){'INVALID_PATH'}
        elseif(-not $sourcePresent){'SOURCE_MISSING'}
        elseif($pngPresent){'READY_PNG'}else{'PENDING_OR_UNSUPPORTED'}
    $record | Add-Member -NotePropertyName scope_status -NotePropertyValue $scopeStatus -Force
    $linked.Add($record)
    if($sourcePresent) {
        $key=($sourceRoot+'/'+$relative).ToLowerInvariant()
        if(-not $sources.ContainsKey($key)){
            $sources[$key]=[PSCustomObject]@{
                source_root=$sourceRoot; source_relative=$relative;
                source_absolute=$sourceFull; source_bytes=[long](Get-Item -LiteralPath $sourceFull).Length;
                png_relative=$pngRelative; png_exists=$pngPresent;
                use_count=0; seen_in_scenes=(New-Object 'System.Collections.Generic.HashSet[string]');
                roles=(New-Object 'System.Collections.Generic.HashSet[string]')
            }
        }
        $entry=$sources[$key]
        ++$entry.use_count
        $null=$entry.seen_in_scenes.Add([string]$record.scene)
        $null=$entry.roles.Add([string]$record.role)
    }
}
$unique = @(
    $sources.GetEnumerator() | Sort-Object Key | ForEach-Object {
        $e=$_.Value
        [PSCustomObject]@{
            source_root=$e.source_root; source_relative=$e.source_relative;
            source_bytes=$e.source_bytes;
            original_sha256=(Get-FileHash -LiteralPath $e.source_absolute -Algorithm SHA256).Hash.ToLowerInvariant();
            png_relative=$e.png_relative; png_exists=$e.png_exists;
            use_count=$e.use_count; scene_count=$e.seen_in_scenes.Count;
            roles=(@($e.roles|Sort-Object)-join ',')
        }
    }
)
$byScope = @($linked|Group-Object scope_status|Sort-Object Name|ForEach-Object{
    [PSCustomObject]@{status=$_.Name;refs=$_.Count}
})
$summary=[PSCustomObject]@{
    schema='magicka-texture-role-coverage-v1';
    references=$linked.Count; unique_source_assets=$unique.Count;
    unique_levels_assets=@($unique|Where-Object {$_.source_root -eq 'Content/Levels/Textures'}).Count;
    unique_models_assets=@($unique|Where-Object {$_.source_root -eq 'Content/Models'}).Count;
    unique_existing_levels_png=@($unique|Where-Object {$_.source_root -eq 'Content/Levels/Textures' -and $_.png_exists}).Count;
    unique_existing_models_png=@($unique|Where-Object {$_.source_root -eq 'Content/Models' -and $_.png_exists}).Count;
    reference_statuses=$byScope;
    linked_blend_files_modified=$false;
    note='Content/Models referenced assets were separately authorized, probed and converted into isolated png_models. Resolve by full source path and role, never filename only.'
}
Write-Host ('MATERIAL COVERAGE: '+($summary|ConvertTo-Json -Compress -Depth 5))
if($WriteSidecars) {
    $dest=Join-Path $folder 'material_sidecars'
    $linked|Export-Csv -LiteralPath (Join-Path $dest 'material_roles_resolved.csv') -NoTypeInformation -Encoding UTF8
    $unique|Export-Csv -LiteralPath (Join-Path $dest 'source_assets_sha256.csv') -NoTypeInformation -Encoding UTF8
    $summary|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $dest 'COVERAGE.json') -Encoding UTF8
}
