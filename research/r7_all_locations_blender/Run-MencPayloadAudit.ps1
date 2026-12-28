[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
if(-not (Test-Path -LiteralPath $compiler)){throw 'Required installed .NET Framework 4.0 x86 compiler not found'}
$exe=Join-Path $here 'MencPayloadAudit.exe'
& $compiler /nologo /platform:x86 /target:exe /optimize+ ('/out:'+$exe) '/r:System.Web.Extensions.dll' (Join-Path $here 'MencPayloadAudit.cs')
if($LASTEXITCODE -ne 0){throw 'FAIL_CLOSED C# MENC audit compilation failed'}
& $exe (Join-Path $here 'coverage_142.json') $game (Join-Path $here 'menc_payload_47.json')
if($LASTEXITCODE -ne 0){throw 'FAIL_CLOSED MENC payload errors'}
Write-Output 'MENC_OFFLINE_PROOF_SERIALIZATION_ONLY_GAME_NOT_LAUNCHED'
