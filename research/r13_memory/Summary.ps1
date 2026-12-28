param([string]$Csv='stats-25820-20261228-014509.csv',[int]$Seconds=60)
$ErrorActionPreference='Stop'
$rows=@(Import-Csv -LiteralPath (Join-Path $PSScriptRoot $Csv) | Where-Object { $_.virtualBytes -and $_.privateBytes })
if ($rows.Count -lt 2) { throw 'Need two readings' }
$dir=Join-Path $PSScriptRoot ('../r13_run/live-'+$rows[0].pid)
$events=@(Get-ChildItem -LiteralPath $dir -Filter '*-state.json' | Sort-Object LastWriteTime | ForEach-Object {
    try {
        $state=Get-Content $_.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        [pscustomobject]@{date=[datetimeoffset]$_.LastWriteTime; name=$_.Name.Replace('-state.json',''); scene=$state.scene.scene_name; state=$state.player.current_state -replace '^.*\.',''}
    } catch { }
})
function Show-MiB([double]$value) { [Math]::Round($value/1MB,1) }
$zero=[datetimeoffset]$rows[0].localTime
$last=[datetimeoffset]$rows[-1].localTime
"PID $($rows[0].pid), $($rows.Count) observations in $([int]($last-$zero).TotalSeconds)s, MiB. Tags reflect last saved snapshot, not inferred scene."
$summary=foreach($g in ($rows | Group-Object { [Math]::Floor((([datetimeoffset]$_.localTime)-$zero).TotalSeconds/$Seconds) })) {
    $end=$g.Group[-1]
    $t=[datetimeoffset]$end.localTime
    $mark=$events|Where-Object {$_.date -le $t} | Select-Object -Last 1
    [PSCustomObject]@{
        Time=$t.ToString('HH:mm:ss')
        N=$g.Count
        VA=Show-MiB $end.virtualBytes
        Peak=Show-MiB ($g.Group | Measure-Object virtualBytes -Maximum).Maximum
        Priv=Show-MiB $end.privateBytes
        NoCLR=Show-MiB ([double]$end.privateBytes-[double]$end.totalCommittedClr)
        Heap=Show-MiB $end.heapBytes
        Gen2=Show-MiB $end.gen2Bytes
        LOH=Show-MiB $end.loh
        GC2=$end.gen2collections
        Handles=$end.handles
        Scene=$mark.scene
        Tag=$mark.name
    }
}
$summary | Format-Table -Property * -AutoSize | Out-String -Width 220
foreach ($f in 'virtualBytes','privateBytes','totalReservedClr','totalCommittedClr','gen2Bytes','loh','handles','gen2collections') {
    $scale=if ($f -in 'handles','gen2collections') {1} else {1MB}
    $extrema=$rows | Measure-Object $f -Minimum -Maximum
    "$f start={0:N1} end={1:N1} min={2:N1} max={3:N1} delta={4:N1}" -f ([double]$rows[0].$f/$scale),([double]$rows[-1].$f/$scale),($extrema.Minimum/$scale),($extrema.Maximum/$scale),(([double]$rows[-1].$f-[double]$rows[0].$f)/$scale)
}

