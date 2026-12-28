# DO NOT RUN UNTIL PRIME EXPLICITLY RESERVES THE ONLY MAGICKA PID.
# This starts only the already prepared private sandbox (not active R7).
[CmdletBinding()]
param([Parameter(Mandatory=$true)][ValidateSet('probe','draw','anchor')][string]$Mode)
$ErrorActionPreference='Stop'
$stage=Join-Path $PSScriptRoot ('stage_'+$Mode)
$manifest=Join-Path $stage 'stage_manifest.json'
if(!(Test-Path -LiteralPath $manifest)) { throw 'PrepareNativeQASandbox was not completed' }
$record=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
if($record.mode -ne $Mode -or $record.has_original_game_content_junction -ne $false) {
    throw 'Sandbox manifest invalid'
}
$game=Join-Path $stage 'game_test'
$exe=Join-Path $game 'Magicka.exe'
$dll=Join-Path $game 'MagickaFirstPerson.dll'
if(!(Test-Path -LiteralPath $exe -PathType Leaf) -or
   !(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'Native QA binaries missing' }
if((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne $record.staged_exe_sha256 -or
   (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash -ne $record.staged_runtime_sha256) {
    throw 'Native QA binaries differ from offline-verified preview'
}
if(@(Get-Process Magicka -ErrorAction SilentlyContinue).Count -gt 0) {
    throw 'Another Magicka process exists. Coordinate with prime first.'
}
$env:SteamAppId='42910'
$env:SteamGameId='42910'
$process=Start-Process -FilePath $exe -ArgumentList '-window' -WorkingDirectory $game -PassThru -WindowStyle Normal
Write-Output ('NATIVE_QA_LAUNCHED mode='+$Mode+' PID='+$process.Id+' EXE='+$exe)
