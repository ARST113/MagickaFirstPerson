[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0

$here=$PSScriptRoot
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$sourceDll=Join-Path $game 'PolygonHead.dll'
$expectedDll='aa564d61585b413ce4ab3eda2585f61568a07377f013274b3b790d3ed0a0d4b8'
$actualDll=(Get-FileHash -LiteralPath $sourceDll -Algorithm SHA256).Hash.ToLowerInvariant()
if($actualDll -cne $expectedDll){throw 'FAIL_CLOSED native original PolygonHead.dll fingerprint changed'}

$mappingPath=Join-Path $mod 'rebuild_all/enclosures/codex_native_pass_mapping_20261109/selector_mapping.json'
$mapping=Get-Content -LiteralPath $mappingPath -Raw -Encoding UTF8|ConvertFrom-Json
if($mapping.source_assembly_sha256.ToLowerInvariant() -cne $expectedDll -or
   $mapping.status -cne 'STATIC_SELECTORS_PROVEN_BYTECODE_ASSOCIATION_UNRESOLVED'){
   throw 'FAIL_CLOSED existing effect selector evidence changed'
}
if(@($mapping.selectors).Count -ne 4){throw 'FAIL_CLOSED different number of native static technique selectors'}
foreach($selector in $mapping.selectors){
    if($null -ne $selector.ps_scan_index -or $selector.depth_technique_index -ne 4){
      throw 'FAIL_CLOSED shader pass proof status changed; independent revalidation required'
    }
}

$shader=@()
$labels=@('SingleLayer','DualLayer','SingleLayerReflection','DualLayerReflection','Depth','Shadow','AdditiveFresnel')
foreach($blob in $mapping.shader_blobs){
    $path=$blob.code_path
    if(-not (Test-Path -LiteralPath $path -PathType Leaf)){throw ('FAIL_CLOSED missing compiled CODE blob '+$blob.variant)}
    $code=[IO.File]::ReadAllBytes($path)
    $sha=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    if($sha -cne $blob.sha256.ToLowerInvariant()){throw ('FAIL_CLOSED compiled CODE source changed '+$blob.variant)}
    # Raw FE FF 09 01 identifies legacy D3D effect fx_2_0 binary. The
    # presence/order of technique labels is NOT technique->pass binding.
    $signature=[BitConverter]::ToString($code,0,4)
    if($signature -cne '01-09-FF-FE'){throw ('FAIL_CLOSED not expected FX2 binary '+$blob.variant)}
    $ascii=[Text.Encoding]::ASCII.GetString($code)
    $labelOffsets=[ordered]@{}
    foreach($label in $labels){
        $needle=$label+[char]0
        $at=$ascii.IndexOf($needle,[StringComparison]::Ordinal)
        if($at -lt 0){throw ('FAIL_CLOSED missing native technique string '+$label)}
        $labelOffsets[$label]=$at
    }
    $passNameMatches=[regex]::Matches($ascii,'Pass1\x00')
    if($passNameMatches.Count -lt 7){throw ('FAIL_CLOSED expected seven pass-name tokens in FX2 metadata '+$blob.variant)}
    $records=@()
    foreach($ps in $blob.shaders_in_scan_order){
        if($ps.byte_offset -lt 0 -or $ps.byte_length -le 0 -or $ps.byte_offset + $ps.byte_length -gt $code.Length){throw 'FAIL_CLOSED pixel program bounds mismatch'}
        $chunk=New-Object byte[] $ps.byte_length
        [Array]::Copy($code,$ps.byte_offset,$chunk,0,$ps.byte_length)
        $hashAlg=[Security.Cryptography.SHA256]::Create()
        try{$rawHash=([BitConverter]::ToString($hashAlg.ComputeHash($chunk)) -replace '-','').ToLowerInvariant()}
        finally{$hashAlg.Dispose()}
        if($rawHash -cne $ps.shader_bytes_sha256.ToLowerInvariant()){throw ('FAIL_CLOSED pixel program SHA mismatch '+$blob.variant+' '+$ps.scan_index)}
        $asmPath=$ps.disassembly_path
        $asmHash=(Get-FileHash -LiteralPath $asmPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if($asmHash -cne $ps.disassembly_sha256.ToLowerInvariant()){throw ('FAIL_CLOSED shader disassembly SHA mismatch '+$blob.variant+' '+$ps.scan_index)}
        $text=Get-Content -LiteralPath $asmPath -Raw
        [void]($records += [ordered]@{
            ps_scan_index=$ps.scan_index
            raw_offset=$ps.byte_offset
            raw_length=$ps.byte_length
            shader_raw_sha256=$rawHash
            shader_asm_sha256=$asmHash
            asm_texkill_line_count=@([regex]::Matches($text,'(?m)^\s*texkill\b')).Count
            bound_to_single_layer_native_technique_0=$false
            bound_to_native_depth_technique_4=$false
            reason='Scan order of ps_3_0 bytecode does not establish Fx2 technique/pass/state assignment'
        })
    }
    $shader+=([ordered]@{
      variant=$blob.variant
      original_compiled_code_sha256=$sha
      raw_format='D3D legacy fx_2_0; 01-09-FF-FE'
      native_technique_name_byte_offsets=$labelOffsets
      pass1_string_occurrences=$passNameMatches.Count
      shader_programs=$records
      gpu_runtime_variant_selected=$false
      exact_technique_to_pass_shader_binding_proven=$false
    })
}
$status=[ordered]@{
  status='FX2_TECHNIQUE_STRINGS_AND_SHADER_PROGRAM_SHA_PROVEN_PASS_BINDING_UNVERIFIED'
  native_polygonhead_dll_sha256=$actualDll
  mapping_source_sha256=(Get-FileHash -LiteralPath $mappingPath -Algorithm SHA256).Hash.ToLowerInvariant()
  native_static_technique_selectors=@($mapping.selectors)
  native_scene_material_technique=0
  native_scene_depth_technique=4
  techniques_with_native_shader_pass_binding_proven=0
  shader_variants=$shader
  pass_mapping_blockers=@(
    'Need validated legacy Fx2 metadata parser or per-pass runtime EffectPass inspection to bind technique index to embedded shader CODE offset.',
    'Need actual XNA 3.1 GraphicsDevice SupportsVertexTexturing(Vector4) result on real target GPU (WVT vs WOVT).',
    'Need per-pass native UV addressing/filtering plus pixel-shader discard and depth/shadow/G-buffer alpha decisions.',
    'No inference of actual opacity from compiled ps_001, ps_006, source alpha-disabled flags or RGB PNG alone.'
  )
  candidate_MENC_approved=$false
}
$out=Join-Path $here 'shader_binding_audit.json'
[IO.File]::WriteAllText($out,($status|ConvertTo-Json -Depth 20),(New-Object Text.UTF8Encoding($false)))
Write-Output ('PASS_FX2_SOURCE_SHA_AND_SELECTOR_PASS_BINDING_UNVERIFIED; programs='+(@($shader|ForEach-Object { $_.shader_programs.Count}|Measure-Object -Sum).Sum))
