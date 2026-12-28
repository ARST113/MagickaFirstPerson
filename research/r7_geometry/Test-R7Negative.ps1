$ErrorActionPreference='Stop'
$here=$PSScriptRoot
$source=Join-Path $here 'qa_candidate_manifest.json'
$negative=Join-Path $here ('negative_' + [Guid]::NewGuid().ToString('N') + '.json')
try {
    $json=Get-Content -LiteralPath $source -Raw -Encoding UTF8 | ConvertFrom-Json
    $json.source_xnb_sha256='0000000000000000000000000000000000000000000000000000000000000000'
    [IO.File]::WriteAllText($negative,($json|ConvertTo-Json -Depth 10),(New-Object Text.UTF8Encoding($false)))
    $ErrorActionPreference='Continue'
    $output=& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'Validate-R7Geometry.ps1') -ManifestPath $negative 2>&1 | Out-String
    $exit=$LASTEXITCODE
    $ErrorActionPreference='Stop'
    if($exit -eq 0 -or $output -notmatch 'FAIL_CLOSED') { throw ('Incorrect accept of modified original XNB fingerprint. Exit='+$exit+' Output='+$output) }
    Write-Output 'PASS_R7_NEGATIVE_SOURCE_SHA_REJECTED'
} finally {
    if(Test-Path -LiteralPath $negative){Remove-Item -LiteralPath $negative -Force}
}
