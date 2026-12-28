param([switch]$Refresh,[switch]$WithAlcove)
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
function Invoke-MineAuditScript([string]$FileName) {
    uv run --offline --no-project --with numpy python -B -u (Join-Path $r $FileName)
    if($LASTEXITCODE){throw "Audit stage $FileName failed"}
}
if ($Refresh) {
    Invoke-MineAuditScript 'data.py' | Tee-Object "$r\survey.txt"
    & "$r\probe.ps1"
    Invoke-MineAuditScript 'ray.py' | Tee-Object "$r\rays.txt"
}
Invoke-MineAuditScript 'outdoor.py' | Tee-Object "$r\open.txt"
Invoke-MineAuditScript 'candidate.py'
& "$r\link.ps1"
& "$r\selector.ps1"
& "$r\selector.ps1" -Candidate
Invoke-MineAuditScript 'check.py' | Tee-Object "$r\check.txt"
if ($WithAlcove) {
    Invoke-MineAuditScript 'alcove.py'
    & "$r\link.ps1" -Alcove
    & "$r\selector.ps1" -Alcove
    Invoke-MineAuditScript 'alcove_check.py' | Tee-Object "$r\alcove.txt"
}

