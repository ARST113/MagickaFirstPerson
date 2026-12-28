$ErrorActionPreference='Stop'
$out=$PSScriptRoot
$capture=Join-Path $out '..\r13_run\live-32036'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$xna=Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
$oldTmp=$env:TMP
$oldTemp=$env:TEMP
try {
    $env:TMP=$env:TEMP=$out
    & $csc /nologo /platform:x86 "/out:$out\DepthProbe.exe" "/r:$xna" "$out\DepthProbe.cs"
    if ($LASTEXITCODE) {throw 'DepthProbe compile failed'}
    foreach ($name in 'forestDown','forest','steps') {
        $a=Get-Content -LiteralPath (Join-Path $capture "$name-state.json") -Raw -Encoding UTF8 | ConvertFrom-Json
        $c=$a.camera
        $values=@($c.position.x,$c.position.y,$c.position.z,$c.direction.x,$c.direction.y,$c.direction.z,$c.fov,($a.render.device.viewport_width/$a.render.device.viewport_height))
        $nums=$values | ForEach-Object {$_.ToString('R',[Globalization.CultureInfo]::InvariantCulture)}
        Write-Output $name
        $probe=& "$out\DepthProbe.exe" @nums
        if ($LASTEXITCODE) {throw "Probe failed for $name"}
        $probe
        $sample=@($probe | Where-Object {$_ -match '^Z=\s+20:'})
        if ($sample.Count -ne 1 -or $sample[0] -notmatch 'dz24=\s*(-?\d+)') {throw 'Missing projected depth'}
        $delta=[int]$Matches[1]
        if (($name -eq 'forest' -and $delta -le 0) -or ($name -ne 'forest' -and $delta -ge 0)) {throw "Unexpected sign for $name"}
    }
}
finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
}
