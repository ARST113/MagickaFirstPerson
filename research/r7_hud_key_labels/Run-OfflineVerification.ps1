$ErrorActionPreference = 'Stop'
$modRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$gameRoot = (Resolve-Path -LiteralPath (Join-Path $modRoot '..')).Path
$original = Join-Path $gameRoot 'Magicka.exe.before_firstperson_v11042'
$source = Join-Path $modRoot 'src\RuntimeHooks.cs'
$sourceHashBefore = (Get-FileHash -Algorithm SHA256 -LiteralPath $source).Hash
$originalHashBefore = (Get-FileHash -Algorithm SHA256 -LiteralPath $original).Hash

& (Join-Path $PSScriptRoot 'Build-Candidate.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Candidate CLR2 compilation failed' }

$csc4 = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$cecilSource = Join-Path $modRoot 'tools\Mono.Cecil.dll'
$cecilCopy = Join-Path $PSScriptRoot 'Mono.Cecil.dll'
$checker = Join-Path $PSScriptRoot 'VerifyHudLabelIL.exe'
Copy-Item -LiteralPath $cecilSource -Destination $cecilCopy -Force
& $csc4 /nologo /target:exe /platform:x86 "/out:$checker" "/reference:$cecilCopy" `
    (Join-Path $PSScriptRoot 'VerifyHudLabelIL.cs')
if ($LASTEXITCODE -ne 0) { throw 'Cecil verifier compilation failed' }

& $checker $original (Join-Path $PSScriptRoot 'MagickaFirstPerson.HudKeyLabels.Candidate.dll')
if ($LASTEXITCODE -ne 0) { throw 'Native HUD label source verification failed' }

if ((Get-FileHash -Algorithm SHA256 -LiteralPath $source).Hash -ne $sourceHashBefore) {
    throw 'Unexpected mutation of shared RuntimeHooks.cs'
}
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $original).Hash -ne $originalHashBefore) {
    throw 'Unexpected mutation of original Magicka.exe'
}
Write-Output 'PASS_ISOLATED_HUD_LABELS_OFFLINE_ONLY'
