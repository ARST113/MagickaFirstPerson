# Summarise the native ffmpeg signalstats .lum files. Every >35-step rise
# is a candidate, including unrelated explosions. Confirm against the video.
param([string[]]$Trace=@('Thunder-BF-C','Thunder-BF60-C','Thunder-Quiet60-C'))
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\r13_run").ProviderPath
foreach ($name in $Trace) {
    $file=Join-Path $root ($name+'.lum')
    $matchesLuma=[regex]::Matches([IO.File]::ReadAllText($file),'frame:(\d+)\s+pts:\d+\s+pts_time:([0-9.]+)\s+lavfi.signalstats.YAVG=([0-9.]+)')
    $frames=@($matchesLuma | ForEach-Object {[pscustomobject]@{N=[int]$_.Groups[1].Value;T=[double]$_.Groups[2].Value;Y=[double]$_.Groups[3].Value}})
    if ($frames.Count -lt 3) {throw "No signalstats timeline in $file"}
    $seen=-1
    for ($i=1;$i -lt $frames.Count;++$i) {
        $prior=$frames[$i-1]
        $start=$frames[$i]
        if ($start.T-$seen -lt .45 -or $start.Y-$prior.Y -lt 35) { continue }
        $seen=$start.T
        $after=@($frames|Where-Object {$_.T-$seen -ge .08 -and $_.T-$seen -le .30}|Sort-Object Y -Descending)
        if (!$after.Count){ continue }
        $peak=$after[0]
        "{0,-20} frame {1,3}  base {2,6:F1}  first {3,6:F1}   secondary frame {4,3}  Y {5,6:F1}  (+{6,3:F0} ms)" -f $name,$start.N,$prior.Y,$start.Y,$peak.N,$peak.Y,(1000*($peak.T-$seen))
    }
}
