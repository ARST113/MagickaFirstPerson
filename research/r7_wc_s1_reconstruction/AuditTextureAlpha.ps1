[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$here = $PSScriptRoot
$mod = [IO.Path]::GetFullPath((Join-Path $here '../..'))
$game = [IO.Path]::GetFullPath((Join-Path $mod '..'))
$original = Join-Path $game 'Content/Levels/WizardCastle/wc_s1.xnb'
$expected = '68e8024872ecec93353e63788ba239cd3f54e565de5a3151ec34f0ede76e3d50'
$originalHash = (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash.ToLowerInvariant()
if($originalHash -cne $expected){throw 'FAIL_CLOSED original wc_s1 XNB SHA mismatch'}

$reportFile = Join-Path $mod 'rebuild_all/materialized/reports/WizardCastle/wc_s1.materials.json'
$report = Get-Content -LiteralPath $reportFile -Raw -Encoding UTF8 | ConvertFrom-Json
$flagsFile = Join-Path $mod 'rebuild_all/enclosures/native_effect_flags.json'
$flags = (Get-Content -LiteralPath $flagsFile -Raw -Encoding UTF8 | ConvertFrom-Json).wc_s1.roots
$ids = @(44,47,49,50,51,52,53,54,55,56,57,81,88,89,91,119)
$textures = @{}
$roots = New-Object System.Collections.ArrayList
Add-Type -AssemblyName System.Drawing

foreach($id in $ids){
    $mat = @($report.materials | Where-Object {$_.root_id -eq $id})
    if($mat.Count -ne 1){throw ('FAIL_CLOSED missing source material root='+$id)}
    $f = $flags.([string]$id)
    if($null -eq $f){throw ('FAIL_CLOSED missing native effect flags root='+$id)}
    $d = $mat[0].diffuse0
    if($null -eq $d -or $d.status -cne 'PROVEN_EXACT_SOURCE_AND_PNG'){
        throw ('FAIL_CLOSED original diffuse0 is not proven for root='+$id)
    }
    $source = $d.source_xnb
    $png = $d.decoded_png
    if(-not (Test-Path -LiteralPath $source -PathType Leaf) -or -not (Test-Path -LiteralPath $png -PathType Leaf)){
        throw ('FAIL_CLOSED missing native texture/PNG for root='+$id)
    }
    $sourceHash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
    $pngHash = (Get-FileHash -LiteralPath $png -Algorithm SHA256).Hash.ToLowerInvariant()
    if($sourceHash -cne $d.source_sha256.ToLowerInvariant() -or $pngHash -cne $d.png_sha256.ToLowerInvariant()){
        throw ('FAIL_CLOSED texture source/decoded SHA mismatch for root='+$id)
    }
    $key = $d.relative_from_levels_textures
    if(-not $textures.ContainsKey($key)){
        $bitmap = [Drawing.Bitmap]::FromFile($png)
        try {
            $hist = @{}
            for($y=0; $y -lt $bitmap.Height; $y++){
                for($x=0; $x -lt $bitmap.Width; $x++){
                    $alpha = [int]$bitmap.GetPixel($x,$y).A
                    if(-not $hist.ContainsKey($alpha)){$hist[$alpha]=0}
                    $hist[$alpha]++
                }
            }
            $keys = @($hist.Keys | Sort-Object)
            $transparent = 0; $intermediate = 0; $opaque = 0
            foreach($a in $keys){
                if($a -eq 255){$opaque += $hist[$a]}
                elseif($a -lt 128){$transparent += $hist[$a]}
                else{$intermediate += $hist[$a]}
            }
            $textures[$key] = [ordered]@{
                source_relative_from_levels_textures=$key
                original_texture_xnb_sha256=$sourceHash
                decoded_png_sha256=$pngHash
                decoder_source_status=$d.status
                pixel_width=$bitmap.Width
                pixel_height=$bitmap.Height
                minimum_alpha=[int]$keys[0]
                maximum_alpha=[int]$keys[$keys.Count-1]
                unique_alpha_values=$keys.Count
                pixels_under_128=$transparent
                pixels_between_128_and_254=$intermediate
                pixels_255=$opaque
                texture_2d_pixel_alpha_only=$true
                native_shader_pass_coverage_proven=$false
            }
        } finally { $bitmap.Dispose() }
    }
    [void]$roots.Add([ordered]@{
        source_native_root=$id
        diffuse0_key=$key
        original_source_effect_alpha=$f.alpha
        diffuse0_alpha_disabled=$f.alpha_disabled
        alpha_mask0=$f.alpha_mask
        additive=$f.additive
        native_effect_pass_unverified=$true
    })
}
$ordered=@($textures.Keys | Sort-Object | ForEach-Object {$textures[$_]})
$result=[ordered]@{
    status='DECODED_DIFFUSE0_TEXTURE_ALPHA_VERIFIED_NATIVE_PS_DEPTH_UNVERIFIED'
    source_model='wc_s1'
    source_xnb_sha256=$originalHash
    source_material_report_sha256=(Get-FileHash -LiteralPath $reportFile -Algorithm SHA256).Hash.ToLowerInvariant()
    source_native_effect_flags_sha256=(Get-FileHash -LiteralPath $flagsFile -Algorithm SHA256).Hash.ToLowerInvariant()
    roots=$roots.ToArray()
    textures=$ordered
    unique_original_diffuse0_textures=$ordered.Count
    native_render_technique_to_pixel_shader_pass_proven=$false
    native_depth_technique_to_pixel_shader_pass_proven=$false
    candidate_MENC_approved=$false
}
$out=Join-Path $here 'texture_alpha_audit.json'
[IO.File]::WriteAllText($out,($result|ConvertTo-Json -Depth 10), (New-Object Text.UTF8Encoding($false)))
Write-Output ('PASS_R7_SOURCE_TEXTURE_ALPHA roots='+$ids.Count+' textures='+$ordered.Count)
foreach($tex in $ordered){
    Write-Output ($tex.source_relative_from_levels_textures + ' alpha=' + $tex.minimum_alpha + '..' + $tex.maximum_alpha + ' sub128=' + $tex.pixels_under_128)
}
