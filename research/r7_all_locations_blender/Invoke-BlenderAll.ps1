[CmdletBinding()]
param(
  [ValidateSet('all','textured_reconstructed')][string]$Scope='all',
  [ValidateRange(1,50)][int]$BatchSize=16,
  [string]$BlenderExe='',
  [int]$FirstBatch=0,
  [int]$LastBatch=-1,
  [switch]$SkipCompleted
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
if(-not $BlenderExe){
   $detected=Get-Command blender.exe -ErrorAction SilentlyContinue
   if($null -ne $detected){$BlenderExe=$detected.Source}
   else{$BlenderExe='F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'}
}
if(-not (Test-Path -LiteralPath $BlenderExe -PathType Leaf)){throw ('Missing Blender executable: '+$BlenderExe)}
$jobsPath=Join-Path $here 'blender_jobs.json'
if(-not (Test-Path -LiteralPath $jobsPath)){throw 'Run Make-BlenderJobs.ps1 first'}
$jobs=Get-Content -LiteralPath $jobsPath -Raw -Encoding UTF8|ConvertFrom-Json
$expected=if($Scope -eq 'all'){290}else{148}
if(@($jobs).Count -ne $expected){throw ('Unexpected jobs file, regenerate using -Scope '+$Scope)}
$batchDir=Join-Path $here 'blender_batches'
if(-not (Test-Path -LiteralPath $batchDir)){New-Item -ItemType Directory -Path $batchDir | Out-Null}
$batches=[int][Math]::Ceiling(@($jobs).Count/[double]$BatchSize)
$last=if($LastBatch -ge 0){[Math]::Min($LastBatch,$batches-1)}else{$batches-1}
if($FirstBatch -gt $last){throw 'Invalid range'}
$failed=0
for($b=$FirstBatch;$b -le $last;$b++){
  $start=$b*$BatchSize
  $count=[Math]::Min($BatchSize,@($jobs).Count-$start)
  $report=Join-Path $batchDir ('batch_'+$start.ToString('000')+'.jsonl')
  $log=Join-Path $batchDir ('batch_'+$start.ToString('000')+'.log')
  if($SkipCompleted -and (Test-Path -LiteralPath $report)){
    $lines=@(Get-Content -LiteralPath $report|Where-Object {$_ -ne ''})
    if($lines.Count -eq $count){Write-Output ('BLENDER_BATCH_SKIPPED start='+$start+' count='+$count);continue}
  }
  $arguments=@('--background','--factory-startup','--threads','2','--python-exit-code','1','--python',(Join-Path $here 'BlenderScan.py'),'--','--jobs',$jobsPath,'--out',$report,'--start',[string]$start,'--count',[string]$count)
  $output = & $BlenderExe @arguments 2>&1
  $exitCode=$LASTEXITCODE
  [IO.File]::WriteAllText($log,($output -join [Environment]::NewLine),(New-Object Text.UTF8Encoding($false)))
  $lines=if(Test-Path -LiteralPath $report){@(Get-Content -LiteralPath $report|Where-Object {$_ -ne ''})}else{@()}
  if($exitCode -ne 0 -or $lines.Count -ne $count){$failed++;Write-Output ('BLENDER_BATCH_FAILED start='+$start+' exit='+$exitCode+' rows='+$lines.Count+'/'+$count)}
  else{Write-Output ('BLENDER_BATCH_RECORDED start='+$start+' count='+$count)}
}
if($failed -gt 0){throw ('FAIL_CLOSED some Blender batches did not finish: '+$failed)}
Write-Output 'BLENDER_BATCH_RUN_COMPLETE_NO_GAME_LAUNCHED'
