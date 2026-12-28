param(
    [Parameter(Mandatory=$true)][string]$StageDir,
    [Parameter(Mandatory=$true)][string]$Csv
)
$ErrorActionPreference = 'SilentlyContinue'
$exe = Join-Path $StageDir 'game_test\Magicka.exe'
$deadline = (Get-Date).AddMinutes(8)
$p = $null
while ($null -eq $p -and (Get-Date) -lt $deadline) {
    $p = @(Get-Process -Name Magicka -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq $exe }) | Select-Object -First 1
    if ($null -eq $p) { Start-Sleep -Milliseconds 500 }
}
if ($null -eq $p) {
    Set-Content -LiteralPath ($Csv + '.status') -Value 'NO_PROCESS'
    exit 2
}
Set-Content -LiteralPath $Csv -Value 'utc,pid,private_bytes,virtual_bytes,working_set_bytes,peak_working_set_bytes,handle_count'
$gamePid = $p.Id
while ($true) {
    $p = Get-Process -Id $gamePid -ErrorAction SilentlyContinue
    if ($null -eq $p) { break }
    try { $p.Refresh() } catch { break }
    $line = '{0},{1},{2},{3},{4},{5},{6}' -f ((Get-Date).ToUniversalTime().ToString('o')),
        $gamePid, $p.PrivateMemorySize64, $p.VirtualMemorySize64,
        $p.WorkingSet64, $p.PeakWorkingSet64, $p.Handles
    Add-Content -LiteralPath $Csv -Value $line
    Start-Sleep -Milliseconds 1000
}
Add-Content -LiteralPath ($Csv + '.status') -Value ('EXITED ' + (Get-Date).ToUniversalTime().ToString('o'))
