param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$game = Split-Path $project -Parent
$csc2 = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$csc4 = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$xna = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
$xnaGame = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll'
$original = Join-Path $game 'Magicka.exe.before_firstperson_v11042'
$runtime = Join-Path $PSScriptRoot 'MagickaFirstPerson.r7Controls.dll'
$checker = Join-Path $PSScriptRoot 'VerifyR7ControlIL.exe'
$cecil = Join-Path $PSScriptRoot 'Mono.Cecil.dll'
$native = Join-Path $game 'PolygonHead.dll'
$jiglib = Join-Path $game 'JigLibX.dll'

foreach ($required in @($csc2, $csc4, $xna, $xnaGame, $original, $native, $jiglib)) {
    if (-not (Test-Path -LiteralPath $required)) { throw "Missing build prerequisite: $required" }
}

if (-not $NoBuild) {
    $source = @(Get-ChildItem -LiteralPath (Join-Path $project 'src') -Filter '*.cs' | ForEach-Object FullName)
    $args2 = @('/nologo', '/target:library', '/platform:x86', "/out:$runtime",
        "/reference:$original", "/reference:$native", "/reference:$jiglib",
        "/reference:$xna", "/reference:$xnaGame") + $source
    & $csc2 @args2
    if ($LASTEXITCODE -ne 0) { throw "CLR2 runtime compile failure: $LASTEXITCODE" }
}
if (-not (Test-Path -LiteralPath $runtime)) { throw 'Missing CLR2 runtime artifact' }

Copy-Item -LiteralPath (Join-Path $project 'tools\Mono.Cecil.dll') -Destination $cecil -Force
& $csc4 /nologo /target:exe /platform:x86 "/out:$checker" "/reference:$cecil" `
    (Join-Path $PSScriptRoot 'VerifyR7ControlIL.cs')
if ($LASTEXITCODE -ne 0) { throw 'Offline Cecil verifier compile failure' }

& $checker $original $runtime
if ($LASTEXITCODE -ne 0) { throw 'R7 native controls invariants failed' }

# A pre-existing, unmodified r6b staged EXE is used solely as read-only proof
# that the patcher retained every original native spell/action call site.
$staged = Join-Path $project 'dist\rooms_integration_20261110_qoder_r6b_cutscene\Magicka.FPS.staged.exe'
$existingChecker = Join-Path $project 'research\input_fix\VerifyInputIL.exe'
if ((Test-Path -LiteralPath $staged) -and (Test-Path -LiteralPath $existingChecker)) {
    & $existingChecker $original $staged
    if ($LASTEXITCODE -ne 0) { throw 'Native spell/action call preservation failed' }
}

Write-Output 'PASS_R7_CLR2_OFFLINE_ONLY'
