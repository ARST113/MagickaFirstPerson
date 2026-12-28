[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$original=Join-Path $here 'indoor_semantics_40.json'
$validator=Join-Path $here 'Validate-IndoorSemantics.ps1'
$persist=Join-Path $here 'validation_report.json'
$saved=if(Test-Path -LiteralPath $persist){(Get-FileHash -LiteralPath $persist -Algorithm SHA256).Hash}else{$null}
foreach($scenario in @('wrong_source_sha','lost_lowercase_true')){
  $temp=Join-Path $here ('negative_'+$scenario+'_'+[Guid]::NewGuid().ToString('N')+'.json')
  try{
    $d=Get-Content -LiteralPath $original -Raw -Encoding UTF8|ConvertFrom-Json
    if($scenario -eq 'wrong_source_sha'){$d.scenes[0].source_original_model_xnb_sha256='0000000000000000000000000000000000000000000000000000000000000000'}
    else{
      $r=@($d.scenes|Where-Object {$_.scene_xml -ceq 'Ruins/ru_s6BF.xml'})
      if($r.Count -ne 1){throw 'Missing original lowercase Indoor counterexample'}
      $r[0].effective_original_GameScene_Indoors=$false
    }
    [IO.File]::WriteAllText($temp,($d|ConvertTo-Json -Depth 18),(New-Object Text.UTF8Encoding($false)))
    $ErrorActionPreference='Continue'
    $result=(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $validator -MatrixPath $temp 2>&1)|Out-String
    $code=$LASTEXITCODE
    $ErrorActionPreference='Stop'
    if($code -eq 0 -or $result -notmatch 'FAIL_CLOSED'){throw ('Tamper was accepted: '+$scenario+' '+$code+' '+$result)}
    if($null -ne $saved -and (Get-FileHash -LiteralPath $persist -Algorithm SHA256).Hash -cne $saved){throw 'Negative test changed the positive validation report'}
    Write-Output ('PASS_R8_FAIL_CLOSED_'+$scenario.ToUpperInvariant()+'_REJECTED')
  }finally{if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp -Force}}
}
