param([switch]$Refresh)
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$extra=@()
if ($Refresh){$extra+='--refresh'}
if ($Refresh -or !(Test-Path -LiteralPath "$r\support.tsv")) {
    & "$r\probe.ps1"
}
uv run --offline --no-project --with numpy python -B "$r\candidate.py"
if ($LASTEXITCODE) {throw 'Failed to generate proposed files'}
& "$r\link.ps1"
& "$r\selector.ps1"
& "$r\selector.ps1" -Candidate
uv run --offline --no-project --with numpy python -B "$r\check.py" @extra | Tee-Object "$r\result.txt"
if ($LASTEXITCODE) {throw 'Interior regression failed'}
uv run --offline --no-project --with numpy python -B "$r\outside.py" | Tee-Object "$r\outside.txt"
if ($LASTEXITCODE) {throw 'Outdoor coverage regression failed'}

