param([int]$Samples=35,[int]$Pause=5,[int]$TargetId=0,[int]$Minutes=0)
$ErrorActionPreference='Stop'
$start=Get-Process -Name Magicka | Where-Object { !$TargetId -or $_.Id -eq $TargetId } | Select-Object -First 1
if (!$start) {throw 'No Magicka process'}
$processId=$start.Id
$file=Join-Path $PSScriptRoot ('stats-{0}-{1}.csv' -f $processId,(Get-Date -Format 'yyyyMMdd-HHmmss'))
$timer=[Diagnostics.Stopwatch]::StartNew()
$born=$start.StartTime
for ($i=0;(($Minutes -le 0 -and $i -lt $Samples) -or ($Minutes -gt 0 -and $timer.Elapsed.TotalMinutes -lt $Minutes));$i++) {
    $clr=Get-CimInstance Win32_PerfRawData_NETFramework_NETCLRMemory -Filter "ProcessID=$processId" -ErrorAction SilentlyContinue
    $p=Get-Process -Name Magicka -ErrorAction SilentlyContinue | Where-Object Id -eq $processId
    if (!$p -or $p.StartTime -ne $born) {break}
    [PSCustomObject]@{
        localTime=(Get-Date -Format o)
        pid=$p.Id
        virtualBytes=$p.VirtualMemorySize64
        privateBytes=$p.PrivateMemorySize64
        workingSet=$p.WorkingSet64
        handles=$p.HandleCount
        heapBytes=$clr.NumberBytesinallHeaps
        totalReservedClr=$clr.NumberTotalreservedBytes
        totalCommittedClr=$clr.NumberTotalcommittedBytes
        gen2Bytes=$clr.Gen2heapsize
        loh=$clr.LargeObjectHeapsize
        gen2collections=$clr.NumberGen2Collections
    } | Export-Csv -NoTypeInformation -Encoding UTF8 -Append -LiteralPath $file
    if ($Minutes -gt 0 -or $i -lt ($Samples-1)) {Start-Sleep -Seconds $Pause}
}
Write-Output $file

