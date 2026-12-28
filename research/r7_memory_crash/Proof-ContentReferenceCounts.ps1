# Static, independent arithmetic proof against extracted actual scene inventory.
# Shows the effect of deduplicating Children while increasing References for every load.
$ErrorActionPreference = 'Stop'
$modRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$all = @()
foreach ($name in @('wc_s1', 'wc_s2')) {
    $path = Join-Path $modRoot ("research\map\INVENTORY_" + $name + '.json')
    $inventory = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    $refs = @(
        foreach ($root in $inventory.roots) {
            foreach ($texture in $root.textures) {
                if (-not [String]::IsNullOrWhiteSpace($texture)) { $texture.ToLowerInvariant() }
            }
        }
    )
    $unique = @($refs | Select-Object -Unique)
    # In native code each nested Load increments one References; on unload
    # parent.Children has at most one entry per ReferencedAsset object.
    $originalRemainder = $refs.Count - $unique.Count
    # Candidate: append each nested ref to Children, so every increment has one Dec.
    $candidateRemainder = $refs.Count - $refs.Count
    if ($refs.Count -le $unique.Count -or $originalRemainder -le 0 -or $candidateRemainder -ne 0) {
        throw "Unexpected inventory arithmetic in $name"
    }
    $all += [pscustomobject]@{
        scene = $name
        original_bi_tree_roots = @($inventory.roots).Count
        nested_external_texture_occurrences = $refs.Count
        distinct_external_texture_names = $unique.Count
        reference_count_excess_after_unload_original_algorithm = $originalRemainder
        reference_count_excess_after_unload_candidate_algorithm = $candidateRemainder
        most_reused_texture_count = @($refs | Group-Object | Sort-Object Count -Descending | Select-Object -First 1)[0].Count
    }
}
$all | ConvertTo-Json -Depth 3
