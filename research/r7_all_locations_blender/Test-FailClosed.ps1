[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$original=Join-Path $here 'coverage_142_blender_verified.json'
$temporary=Join-Path $here ('negative_'+[Guid]::NewGuid().ToString('N')+'.json')
$validator=Join-Path $here 'Validate-AllLocations.ps1'
$savedReport=Join-Path $here 'validation_report.json'
$savedSha=if(Test-Path -LiteralPath $savedReport){(Get-FileHash $savedReport -Algorithm SHA256).Hash}else{$null}
try{
  $bad=Get-Content -LiteralPath $original -Raw -Encoding UTF8|ConvertFrom-Json
  $bad.scenes[0].scene.source_model_xnb_sha256='0000000000000000000000000000000000000000000000000000000000000000'
  [IO.File]::WriteAllText($temporary,($bad|ConvertTo-Json -Depth 25),(New-Object Text.UTF8Encoding($false)))
  $ErrorActionPreference='Continue'
  $text=(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $validator -FullCatalogPath $temporary 2>&1)|Out-String
  $exit=$LASTEXITCODE
  $ErrorActionPreference='Stop'
  if($exit -eq 0 -or $text -notmatch 'FAIL_CLOSED'){throw ('Tampered native XNB SHA accepted: '+$exit+' '+$text)}
  if($null -ne $savedSha -and (Get-FileHash $savedReport -Algorithm SHA256).Hash -cne $savedSha){throw 'Negative test corrupted original validation report'}
  Write-Output 'PASS_FAIL_CLOSED_TAMPERED_NATIVE_XNB_HASH_REJECTED'
}finally{
  if(Test-Path -LiteralPath $temporary){Remove-Item -LiteralPath $temporary -Force}
}
