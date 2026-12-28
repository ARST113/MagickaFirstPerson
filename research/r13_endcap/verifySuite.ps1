param()
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
$env:TEMP=$env:TMP=$r
& "$r\verifyGate.ps1"
if ($LASTEXITCODE) {throw 'Scene dispatch checks failed'}
& "$r\verifyCombined.ps1" | Tee-Object "$r\combinedResult.txt"
if ($LASTEXITCODE) {throw 'Combined checks failed'}
$tests=@(
    @('check.py','innResult.txt'),
    @('housecheck.py','houseResult.txt'),
    @('palacecheck.py','palaceResult.txt'),
    @('marketcheck.py','marketResult.txt'),
    @('stallscheck.py','stallsResult.txt'),
    @('blockcheck.py','blockResult.txt'),
    @('..\r13_run\VerifyMarketEnd.py','marketEndResult.txt'),
    @('mergedEnds.py','mergedEndsResult.txt')
)
foreach($test in $tests) {
    $file = Join-Path $r $test[0]
    $log = Join-Path $r $test[1]
    & "$py" -B $file | Tee-Object -FilePath $log | Select-Object -Last 1
    if ($LASTEXITCODE) {throw "Offline check failed for $file"}
}
Write-Output 'All Havindr suite checks passed.'

