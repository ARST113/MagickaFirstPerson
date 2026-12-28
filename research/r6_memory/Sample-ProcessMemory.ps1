# External read-only Windows PowerShell 5.1 sampler: NEVER launches or modifies a game process.
# Example after separately authorised game start:
#   .\Sample-ProcessMemory.ps1 -TargetProcessId 2108 -IntervalSeconds 2 -MaxSamples 900
param(
    [Parameter(Mandatory = $true)]
    [ValidateRange(1, 2147483647)]
    [int] $TargetProcessId,

    [ValidateRange(1, 3600)]
    [int] $IntervalSeconds = 2,

    [ValidateRange(1, 36000)]
    [int] $MaxSamples = 900,

    [string] $OutputCsv = (Join-Path $PSScriptRoot ('memory_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.csv'))
)

Set-StrictMode -Version 2.0
if (Test-Path -LiteralPath $OutputCsv) {
    throw 'OutputCsv exists: supply a fresh filename to preserve previous measurements.'
}

for ($i = 0; $i -lt $MaxSamples; ++$i) {
    try {
        # An expected process exit must end sampling cleanly even when the
        # PowerShell provider reports a ProcessCommandException rather than
        # ArgumentException/InvalidOperationException.
        $process = Get-Process -Id $TargetProcessId -ErrorAction SilentlyContinue
        if ($null -eq $process) { break }
        $process.Refresh()
        if ($process.HasExited) { break }
        $sample = [pscustomobject]@{
            utc                         = [DateTime]::UtcNow.ToString('o')
            pid                         = $TargetProcessId
            process_name                = $process.ProcessName
            private_bytes               = [long]$process.PrivateMemorySize64
            virtual_bytes               = [long]$process.VirtualMemorySize64
            working_set_bytes           = [long]$process.WorkingSet64
            peak_working_set_bytes      = [long]$process.PeakWorkingSet64
            handle_count                = [int]$process.HandleCount
        }
    }
    catch [System.ArgumentException] { break }
    catch [System.InvalidOperationException] { break }

    $sample | Export-Csv -LiteralPath $OutputCsv -NoTypeInformation -Append -Encoding UTF8
    if ($i + 1 -lt $MaxSamples) { Start-Sleep -Seconds $IntervalSeconds }
}

Write-Output "Samples written to $OutputCsv"
