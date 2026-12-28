# Stage-only, reversible PolygonHead early-effect-release preview installer.
# This never touches the original Magicka installation or an already started stage.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$StageDir
)
$ErrorActionPreference='Stop'
$mod=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$stage=(Resolve-Path -LiteralPath $StageDir).Path
$dist=(Resolve-Path (Join-Path $mod 'dist')).Path
if (!$stage.StartsWith($dist + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Stage must be a child of FirstPersonMod/dist'
}
if ((Split-Path -Leaf $stage) -ne 'rooms_integration_20261110_r7_effect_release_candidate') {
    throw 'This experiment is restricted to the named unplayed candidate'
}
$source=Join-Path $stage 'PolygonHead.FPS.staged.dll'
$gameCopy=Join-Path $stage 'game_test\PolygonHead.dll'
$candidate=Join-Path $mod 'research\r7_effect_oom\PolygonHead.FPS.earlydispose.finally.candidate.dll'
$qa=Join-Path $stage 'qa'
$original=Join-Path $qa 'PolygonHead.FPS.before_earlydispose.dll'
$report=Join-Path $stage 'early_effect_release_manifest.json'
$baseSha='51ADA1A0A5E3964DD4D722423841FCADCF26748F5D1DCBF2351EE2BB3C144CC7'
$candidateSha='B9593B7F528E1AE36327FD0D8B9C6FAF015269ACE86A103F0E2E8F36DCA64A05'
foreach ($p in @($source,$gameCopy,$candidate)) {
    if (!(Test-Path -LiteralPath $p -PathType Leaf)) {throw "Missing $p"}
}
if ((Test-Path -LiteralPath $original) -or (Test-Path -LiteralPath $report)) {
    throw 'Candidate stage already patched; refusing replay'
}
if (Test-Path -LiteralPath (Join-Path $stage 'game_test\MagickaFirstPerson.log')) {
    throw 'Stage was started; refusing to change active files'
}
foreach($process in @(Get-Process Magicka -ErrorAction SilentlyContinue)) {
    if ($process.Path -like "$stage*") {throw 'Target game process is running'}
}
if (!(Test-Path -LiteralPath $qa -PathType Container)) {New-Item -ItemType Directory -Path $qa|Out-Null}
function Digest([string]$f) {(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash}
if ((Digest $source) -ne $baseSha -or (Digest $gameCopy) -ne $baseSha) {
    throw 'Stage is not the verified PolygonHead baseline'
}
if ((Digest $candidate) -ne $candidateSha) {throw 'Unverified candidate binary'}
$gameRoot=(Resolve-Path (Join-Path $mod '..')).Path
foreach($file in @('Magicka.exe','PolygonHead.dll')) {
    if ((Digest (Join-Path $gameRoot $file)) -ne (Digest (Join-Path $gameRoot ($file+'.before_firstperson_v11042')))) {
        throw "Original was modified: $file"
    }
}
$verify=Join-Path $mod 'research\r7_effect_oom\VerifyEarlyEffectReleaseIL.exe'
if (!(Test-Path -LiteralPath $verify)) {throw 'Missing independent IL verifier'}
& $verify $source $candidate (Join-Path $gameRoot 'Magicka.exe')
if ($LASTEXITCODE -ne 0) {throw 'Candidate independent IL verification failed'}
Copy-Item -LiteralPath $source -Destination $original -ErrorAction Stop
Copy-Item -LiteralPath $candidate -Destination $source -Force
Copy-Item -LiteralPath $candidate -Destination $gameCopy -Force
if ((Digest $source) -ne $candidateSha -or (Digest $gameCopy) -ne $candidateSha) {throw 'Staged renderer hashes failed'}
$manifest=[ordered]@{
    candidate='r7 early effect release, single PolygonHead BiTreeModel.Read IL change'
    stage=$stage
    original_polygonhead_staged_sha256=$baseSha
    patched_polygonhead_sha256=$candidateSha
    original_game_files_unchanged=$true
    original_stage_dll_saved='qa/PolygonHead.FPS.before_earlydispose.dll'
    real_game_tested=$false
    reconstructed_ceilings=$false
}
$manifest|ConvertTo-Json -Depth 4|Set-Content -LiteralPath $report -Encoding UTF8
Write-Output 'EARLY_EFFECT_RELEASE_STAGED_ONLY_PASS'
