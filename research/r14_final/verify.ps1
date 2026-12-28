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

uv run --offline --no-project --with numpy python -B "$r\tint.py"
if ($LASTEXITCODE) {throw 'Failed to generate portal overlay candidate'}
& "$r\link.ps1" -Variant Tint
& "$r\selector.ps1" -Candidate -Variant Tint
uv run --offline --no-project --with numpy python -B "$r\check.py" --tint | Tee-Object "$r\resultTint.txt"
if ($LASTEXITCODE) {throw 'Portal regression failed'}
uv run --offline --no-project --with numpy --with pillow python -B "$r\color.py" --debug | Tee-Object "$r\colors.txt"
if ($LASTEXITCODE) {throw 'Native material scan failed'}
uv run --offline --no-project --with numpy --with pillow python -B "$r\shade.py" |Tee-Object "$r\shade.txt"
if ($LASTEXITCODE) {throw 'Vertex tint regression failed'}
uv run --offline --no-project --with numpy python -B "$r\tunnel.py"
if ($LASTEXITCODE) {throw 'Failed to generate passage candidate'}
& "$r\link.ps1" -Variant Tunnel
& "$r\selector.ps1" -Candidate -Variant Tunnel
uv run --offline --no-project --with numpy python -B "$r\tunnel.py" --test | Tee-Object "$r\resultTunnel.txt"
if ($LASTEXITCODE) {throw 'Passage regression failed'}
uv run --offline --no-project --with numpy python -B "$r\outside.py" |Tee-Object "$r\outside.txt"
if ($LASTEXITCODE) {throw 'Outdoor coverage regression failed'}

