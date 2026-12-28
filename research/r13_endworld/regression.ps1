param()
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
& "$r\selector.ps1"
if($LASTEXITCODE){throw 'Scene dispatch failed'}
uv run --offline --no-project --with numpy python -B "$r\compare.py"
if($LASTEXITCODE){throw 'Merged matrix verification failed'}
# The original stage fixtures are read-only. Run from this directory so only
# the endworld work area is used for logs.
$checks=@('r13_havwalls\check.py','r13_havwalls\housecheck.py','r13_havwalls\palacecheck.py',
    'r13_havwalls\marketcheck.py','r13_havwalls\stallscheck.py','r13_havwalls\blockcheck.py',
    'r13_run\VerifyMarketEnd.py','r13_havwalls\mergedEnds.py','r13_siege\check.py','r13_bf\check.py')
Push-Location -LiteralPath $r
try {
    foreach ($test in $checks) {
        Write-Output $test
        uv run --offline --no-project --with numpy --with pillow python -B "$r\..\$test" |Select-Object -Last 1
        if ($LASTEXITCODE){throw "Earlier check failed for $test"}
    }
    Write-Output 'All isolated prior geometry checks passed.'
} finally {Pop-Location}

