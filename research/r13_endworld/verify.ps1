param([switch]$Regression)
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
uv run --offline --no-project python -B "$r\candidate.py"
if($LASTEXITCODE){throw 'Candidate generation failed'}
& "$r\link.ps1"
& "$r\selector.ps1" -Candidate
uv run --offline --no-project --with numpy python -B "$r\compare.py" --candidate
if($LASTEXITCODE){throw 'Geometry verification failed'}
uv run --offline --no-project --with numpy python -B "$r\static.py"
if($LASTEXITCODE){throw 'Static analysis failed'}
& "$r\probe.ps1"
uv run --offline --no-project --with numpy python -B "$r\check.py"
if($LASTEXITCODE){throw 'World verification failed'}
if($Regression){
    & "$r\regression.ps1" | Tee-Object "$r\regression.txt"
    uv run --offline --no-project python -B "$r\retained.py"
    if($LASTEXITCODE){throw 'Geometry before and after changed unexpectedly'}
}

