# Optional experimental reduction of temporary Direct3D Effect clones during
# BiTreeModel.Read. ONLY for a new/unplayed staged preview copy; does not patch
# originals, active stages, or XNB. This is not a proven OOM repair until live QA.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$StageDir)
$ErrorActionPreference='Stop'
$mod=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$original=(Resolve-Path -LiteralPath (Join-Path $mod '..')).Path
$dist=(Resolve-Path -LiteralPath (Join-Path $mod 'dist')).Path
$stage=(Resolve-Path -LiteralPath $StageDir).Path
if (!$stage.StartsWith(($dist + [IO.Path]::DirectorySeparatorChar),[StringComparison]::OrdinalIgnoreCase)) {
    throw 'StageDir must reside inside FirstPersonMod/dist'
}
$staged=Join-Path $stage 'PolygonHead.FPS.staged.dll'
$gameCopy=Join-Path $stage 'game_test\PolygonHead.dll'
$qa=Join-Path $stage 'qa'
$source=Join-Path $mod 'research\r7_effect_oom\PatchEarlyEffectRelease.cs'
$jitSource=Join-Path $mod 'research\r7_effect_oom\JitEarlyEffectRelease.cs'
$comparatorSource=Join-Path $mod 'research\r3_integration\CompareRuntimeIL.cs'
$before=Join-Path $stage 'PolygonHead.FPS.earlydispose.before.dll'
$candidate=Join-Path $stage 'PolygonHead.FPS.earlydispose.candidate.dll'
$diff=Join-Path $qa 'earlydispose_semantic_il_diff.txt'
$patcher=Join-Path $qa 'PatchEarlyEffectRelease.exe'
$compare=Join-Path $qa 'CompareEarlyEffectIL.exe'
$jit=Join-Path $qa 'JitEarlyEffectRelease.exe'
$report=Join-Path $stage 'early_effect_candidate_report.json'
$cecil=Join-Path $mod 'tools\Mono.Cecil.dll'
$csc4=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$csc2=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
foreach($p in @($staged,$gameCopy,$source,$jitSource,$comparatorSource,$cecil,$csc4,$csc2)) {
    if (!(Test-Path -LiteralPath $p -PathType Leaf)) { throw "Missing prerequisite: $p" }
}
if (Test-Path -LiteralPath (Join-Path $stage 'r7_packaging_report.json')) {
    throw 'Stage already finalized; refusal to modify'
}
if (Test-Path -LiteralPath (Join-Path $stage 'game_test\MagickaFirstPerson.log')) {
    throw 'Stage has gameplay log; refusal to patch a previously launched game'
}
foreach($p in @($before,$candidate,$diff,$patcher,$compare,$jit,$report)) {
    if(Test-Path -LiteralPath $p) { throw "Output exists: $p" }
}
$knownBase='51ADA1A0A5E3964DD4D722423841FCADCF26748F5D1DCBF2351EE2BB3C144CC7'
$originalHash=(Get-FileHash -LiteralPath (Join-Path $original 'PolygonHead.dll') -Algorithm SHA256).Hash
$originalExpected='AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8'
if($originalHash -ne $originalExpected) { throw 'Pristine original PolygonHead.dll hash mismatch' }
if((Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash -ne $knownBase -or
   (Get-FileHash -LiteralPath $gameCopy -Algorithm SHA256).Hash -ne $knownBase) {
    throw 'Unknown staged PolygonHead hook baseline: requires source-pinned SHA'
}
if(!(Test-Path -LiteralPath $qa)) { New-Item -ItemType Directory -Path $qa | Out-Null }
& $csc4 /nologo /platform:x86 /target:exe "/out:$patcher" "/reference:$cecil" $source
if($LASTEXITCODE -ne 0) { throw 'Cecil effect patcher compilation failed' }
& $csc4 /nologo /platform:x86 /target:exe "/out:$compare" "/reference:$cecil" $comparatorSource
if($LASTEXITCODE -ne 0) { throw 'Semantic comparison tool compilation failed' }
& $csc2 /nologo /platform:x86 /target:exe "/out:$jit" $jitSource
if($LASTEXITCODE -ne 0) { throw 'CLR2 JIT verifier compilation failed' }
Copy-Item -LiteralPath $staged -Destination $before
& $patcher $staged $candidate
if($LASTEXITCODE -ne 0) { throw 'Early effect Cecil patch failed' }
if((Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash -ne $knownBase) {
    throw 'Early effect patcher modified its input'
}
& $compare $before $candidate $diff
if($LASTEXITCODE -ne 2) { throw 'Expected exactly one method changed in effect DLL' }
$diffLines=@(Get-Content -LiteralPath $diff)
$expected='method:PolygonHead.Models.BiTreeModel PolygonHead.Models.BiTreeModel::Read(Microsoft.Xna.Framework.Content.ContentReader)'
if($diffLines.Count -ne 5 -or $diffLines[3] -ne 'changed_items=1' -or $diffLines[4] -cne $expected) {
    throw 'Effect IL diff changes unexpected members'
}
& $jit $candidate $original
if($LASTEXITCODE -ne 0) { throw 'Early effect CLR2 JIT failed' }
Move-Item -LiteralPath $candidate -Destination $staged -Force
Copy-Item -LiteralPath $staged -Destination $gameCopy -Force
$afterHash=(Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash
if($afterHash -eq $knownBase -or (Get-FileHash -LiteralPath $gameCopy -Algorithm SHA256).Hash -ne $afterHash) {
    throw 'Staged/game DLL replacement mismatch'
}
if((Get-FileHash -LiteralPath (Join-Path $original 'PolygonHead.dll') -Algorithm SHA256).Hash -ne $originalExpected -or
   (Get-FileHash -LiteralPath (Join-Path $original 'Magicka.exe') -Algorithm SHA256).Hash -ne
   (Get-FileHash -LiteralPath (Join-Path $original 'Magicka.exe.before_firstperson_v11042') -Algorithm SHA256).Hash) {
    throw 'Original game binary hash changed'
}
([ordered]@{stage=$stage;original_renderer_unchanged=$true;game_started=$false;
    before_sha256=$knownBase;after_sha256=$afterHash;
    modified_method=$expected;semantic_diff_items=1;clr2_jit_passed=$true;
    runtime_note='Candidate only. Full offline and real game QA required.'}) |
    ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $report -Encoding UTF8
Write-Output "R7_EARLY_EFFECT_CANDIDATE_READY changed_methods=1 staged_renderer_sha256=$afterHash"
