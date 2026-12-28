# Applies the already verified early-dispose PolygonHead candidate to a NEW,
# unplayed dist stage that was built from the standard 51AD baseline.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$StageDir)
$ErrorActionPreference='Stop'
$mod=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$stage=(Resolve-Path -LiteralPath $StageDir).Path
$dist=(Resolve-Path (Join-Path $mod 'dist')).Path
$game=(Resolve-Path (Join-Path $mod '..')).Path
if (!$stage.StartsWith($dist + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Stage must be a child of FirstPersonMod/dist'
}
$source=Join-Path $stage 'PolygonHead.FPS.staged.dll'
$gameCopy=Join-Path $stage 'game_test\PolygonHead.dll'
$candidate=Join-Path $mod 'research\r7_effect_oom\PolygonHead.FPS.earlydispose.finally.candidate.dll'
$verify=Join-Path $mod 'research\r7_effect_oom\VerifyEarlyEffectReleaseIL.exe'
$qa=Join-Path $stage 'qa'
$backup=Join-Path $qa 'PolygonHead.FPS.before_earlydispose.dll'
$manifestPath=Join-Path $stage 'early_effect_release_manifest.json'
$baseSha='51ADA1A0A5E3964DD4D722423841FCADCF26748F5D1DCBF2351EE2BB3C144CC7'
$candidateSha='B9593B7F528E1AE36327FD0D8B9C6FAF015269ACE86A103F0E2E8F36DCA64A05'
foreach($p in @($source,$gameCopy,$candidate,$verify)) {
    if (!(Test-Path -LiteralPath $p -PathType Leaf)) { throw "Missing $p" }
}
if ((Test-Path -LiteralPath $backup) -or (Test-Path -LiteralPath $manifestPath)) {
    throw 'Stage already carries an early-dispose manifest; refusing replay'
}
if (Test-Path -LiteralPath (Join-Path $stage 'game_test\MagickaFirstPerson.log')) {
    throw 'Stage was launched; refusing to change active files'
}
if (@(Get-Process Magicka -ErrorAction SilentlyContinue).Count -gt 0) {
    throw 'A Magicka process is running; coordinate before staging'
}
function Digest([string]$f) { (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash }
if ((Digest $source) -ne $baseSha -or (Digest $gameCopy) -ne $baseSha) {
    throw 'Stage PolygonHead is not the verified 51AD baseline'
}
if ((Digest $candidate) -ne $candidateSha) { throw 'Unverified early-dispose candidate binary' }
foreach($file in @('Magicka.exe','PolygonHead.dll')) {
    if ((Digest (Join-Path $game $file)) -ne (Digest (Join-Path $game ($file+'.before_firstperson_v11042')))) {
        throw "Original game file was modified: $file"
    }
}
& $verify $source $candidate (Join-Path $game 'Magicka.exe')
if ($LASTEXITCODE -ne 0) { throw 'Independent early-dispose IL verification failed' }
New-Item -ItemType Directory -Force -Path $qa | Out-Null
Copy-Item -LiteralPath $source -Destination $backup -ErrorAction Stop
Copy-Item -LiteralPath $candidate -Destination $source -Force
Copy-Item -LiteralPath $candidate -Destination $gameCopy -Force
if ((Digest $source) -ne $candidateSha -or (Digest $gameCopy) -ne $candidateSha) {
    throw 'Staged renderer hash mismatch after early-dispose install'
}
$manifest=[ordered]@{
    candidate='early effect release, single PolygonHead BiTreeModel.Read IL change'
    stage=$stage
    baseline_polygonhead_sha256=$baseSha
    patched_polygonhead_sha256=$candidateSha
    baseline_saved='qa/PolygonHead.FPS.before_earlydispose.dll'
    original_game_files_unchanged=$true
    installed_at_utc=[DateTime]::UtcNow.ToString('o')
}
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
Write-Output 'EARLY_DISPOSE_STAGED_ONLY_PASS'
