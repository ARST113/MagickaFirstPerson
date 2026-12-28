[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$here=$PSScriptRoot
$original=Join-Path $here 'source_aperture_audit.json'
$temporary=Join-Path $here ('negative_'+[Guid]::NewGuid().ToString('N')+'.json')
$validator=Join-Path $here 'ValidateSourceProof.ps1'
$existingReport=Join-Path $here 'validation_report.json'
$previousSha=if(Test-Path $existingReport){(Get-FileHash -LiteralPath $existingReport -Algorithm SHA256).Hash}else{$null}
try {
    $altered=Get-Content -LiteralPath $original -Raw -Encoding UTF8|ConvertFrom-Json
    $altered.rays.miss=0
    $altered.rays.hit=$altered.rays.total
    [IO.File]::WriteAllText($temporary,($altered|ConvertTo-Json -Depth 20),(New-Object Text.UTF8Encoding($false)))
    $ErrorActionPreference='Continue'
    $message=(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $validator -GeometryReport $temporary 2>&1)|Out-String
    $exit=$LASTEXITCODE
    $ErrorActionPreference='Stop'
    if($exit -eq 0 -or $message -notmatch 'FAIL_CLOSED'){
        throw ('FAIL an altered 9-eye geometry report was accepted. Exit='+$exit+' '+$message)
    }
    if($null -ne $previousSha -and (Get-FileHash -LiteralPath $existingReport -Algorithm SHA256).Hash -cne $previousSha){
        throw 'FAIL negative test changed the positive validation report'
    }
    Write-Output 'PASS_R7_WC_S1_NEGATIVE_TAMPERED_RAY_MISSES_REJECTED'
} finally {
    if(Test-Path -LiteralPath $temporary){Remove-Item -LiteralPath $temporary -Force}
}
