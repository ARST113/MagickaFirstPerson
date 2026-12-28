# Check the proposed shader in isolation. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-HillsCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $target = "$work\FirstPersonMod\src"
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    $baseline = "$mod\research\r13_ocean2\SkyBackground.cs"
    $active=[IO.File]::ReadAllText("$mod\src\SkyBackground.cs")
    if (!$active.Contains('HIGHLANDS_AIRSHIP')) {
        Copy-Item -LiteralPath "$mod\src\SkyBackground.cs" -Destination "$target\SkyBackground.cs"
        & git -C "$work" apply --whitespace=error-all "$mod\research\r13_ocean2\FlightSea.diff"
        Assert-HillsCommand 'FlightSea on isolated R13k copy'
        $checkBase=[IO.File]::ReadAllText("$target\SkyBackground.cs") -replace '\r',''
        $expectedBase=[IO.File]::ReadAllText($baseline) -replace '\r',''
        if($checkBase.TrimEnd() -cne $expectedBase.TrimEnd()){throw 'Unexpected FlightSea baseline'}
        Write-Output 'PASS FlightSea applies to active source copy and exactly matches its offline baseline'
    } else {
        Copy-Item -LiteralPath $baseline -Destination "$target\SkyBackground.cs"
    }
    & git -C "$work" apply --whitespace=error-all "$root\CrashCoast.diff"
    Assert-HillsCommand 'Patch on isolated copy after FlightSea'
    & git -C "$work" apply --whitespace=error-all "$root\RuinBossCoast.diff"
    Assert-HillsCommand 'Patch on isolated copy after CrashCoast'
    $source=[IO.File]::ReadAllText("$target\SkyBackground.cs")
    if ($active.Contains('HIGHLANDS_BOSS') -and ($active -replace '\r','').TrimEnd() -ceq ($source -replace '\r','').TrimEnd()) {
        Write-Output 'PASS current SkyBackground matches proposed stack'
    }
    foreach($path in @('Highlands\hl_s1.xnb','Highlands\hl_s2.xnb','Highlands\hl_s3.xnb','Highlands\hl_s4.xnb','Highlands\hl_s5BF.xnb','Textures\Liquids\WaterNormals_0.xnb')) {
        $hash=(Get-FileHash "$game\Content\Levels\$path").Hash
        if (!$source.Contains($hash)) {throw "XNB differs $path"}
    }
    foreach($rule in @('ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;', 'if (ocean != null || cliffCoast) graphics.Textures[1] = previousWave;', 'if (normal != null) effect.Parameters["WaterNormals"].SetValue(normal);','if (ocean == null) normal = CliffWaves(scene, out profile);','if (cliffCoast) source = "#define HIGHLANDS_CLIFF','scene.Name, "hl_s3"','scene.LevelModel.Waters.Length != 0','new Vector4(1f, 1.17625f, 60.565f, 17f)','new Vector4(1f, .76f, 18f, 22f)','float seaward = dot(bearing,CliffProfile.xy) - CliffProfile.z;', 'smoothstep(-16,1,dot(q,CliffProfile.xy)-CliffProfile.z)','float depth = 26.32443;','float seaward = max(bearing.x-54,min(-bearing.y-166,bearing.x));','if (ocean != null && BossCoast(scene)) source = "#define HIGHLANDS_BOSS', 'float4(-.02370056,-.03711530,-2.38395627,.08264);','float4( .03711530,-.02370055,-12.28466605,-.01076);')) {
        if (!$source.Contains($rule)) {throw "Missing invariant $rule"}
    }
    Write-Output 'PASS patch pair after FlightSea, level/normal fingerprints, foreground depth, sampling and state guards'
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $check=[IO.File]::ReadAllText("$mod\research\r13_ocean2\ShaderCheck.cs")
    $check=$check.Replace('new int[] {0,1,2}','new int[] {0,1,2,3,4}').Replace('CompiledEffect compiled=', 'if(sea==3)src="#define HIGHLANDS_CLIFF 1\n"+src; if(sea==4)src="#define HIGHLANDS_BOSS 1\n"+src; CompiledEffect compiled=')
    if (!$check.Contains('if(sea==3)') -or !$check.Contains('{0,1,2,3,4}')) {throw 'HLSL verification template changed'}
    Set-Content -LiteralPath "$work\ShaderCheck.cs" -Encoding UTF8 -Value $check
    & $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\ShaderCheck.exe" "$work\ShaderCheck.cs"
    Assert-HillsCommand 'Compile standalone HLSL checker'
    & "$work\ShaderCheck.exe" "$target\SkyBackground.cs"
    Assert-HillsCommand 'Check five HLSL branches'
    # Resolve physical vs visual water and validate the HLSL data against
    # the fresh XNB survey. A third party liquid layer must never pass this gate.
    $levels=Import-Csv "$root\levels.tsv" -Delimiter ([char]9)
    $waters=Import-Csv "$root\waters.tsv" -Delimiter ([char]9)
    $boss=$waters|Where-Object scene -eq 'hl_s5BF'
    $coast=$waters|Where-Object scene -eq 'hl_s1'
    if ($levels.Count -ne 13 -or $waters.Count -ne 4 -or $boss.parent -ne 'level' -or
        $boss.vertices -ne 9063 -or $boss.triangles -ne 17820 -or [math]::Abs([double]$boss.min_y+26.32443) -gt .00001 -or
        $boss.min_y -ne $boss.max_y -or [double]$boss.u_rms -gt .0000004 -or [double]$boss.v_rms -gt .0000004) {throw 'Native boss coast model differs'}
    foreach($property in @('alpha','normal','param05','param06','param07','param08','param09','param10','param11','param12','param13','param14')){
        if($coast.$property -ne $boss.$property){throw "Changed XNB liquid parameter $property"}
    }
    $coefficients=@(-.02370056,-.03711530,-2.38395627,.08264,.03711530,-.02370055,-12.28466605,-.01076)
    $j=0
    foreach($property in @('ux','uz','u0','flow1y','vx','vz','v0','flow2y')){
        if([math]::Abs([double]$boss.$property-$coefficients[$j]) -gt .00000001){throw "Flight-independent UV coefficient changed $property"}
        $j++
    }
    $rim=Import-Csv "$root\hl_s5BF-tangents.tsv" -Delimiter ([char]9) |Where-Object weight -eq '0.1'
    if (!$rim -or $rim.missed -ne 0 -or [double]$rim.mask_min -lt 4 -or $rim.cases -ne 31750){throw 'Boss offshore mask failed'}
    Write-Output "PASS hl_s5BF static mesh, UV RMS $($boss.u_rms), $($boss.v_rms), identical liquid colour settings, $($rim.cases) rim bearings with Color0 > 0.1"
    $shotsSummary=Import-Csv "$root\hl_s5BF-colour.tsv" -Delimiter ([char]9) | Where-Object {[int]$_.clear_samples -gt 0}
    foreach($measure in $shotsSummary) {
        Write-Output "Native sea comparison $($measure.frame), samples=$($measure.clear_samples), predicted minus native RGB $($measure.delta_r), $($measure.delta_g), $($measure.delta_b)"
    }
    foreach($map in @("hl_s4","hl_s3")){
        $y=if($map -eq 'hl_s3'){-22}else{-17}
        $lo=if($map -eq 'hl_s3'){-12}else{-42}
        $hi=if($map -eq 'hl_s3'){14}else{30}
        $rows=Import-Csv "$root\$map-cliff.tsv" -Delimiter ([char]9) |Where-Object {[int]$_.slice_y -eq $y -and [int]$_.z -ge $lo -and [int]$_.z -le $hi}
        $n=$rows.Count
        $x=$z=$zz=$xz=0.
        foreach($q in $rows){$a=[double]$q.x_last;$b=[double]$q.z;$x+=$a;$z+=$b;$zz+=$b*$b;$xz+=$a*$b}
        $k=($x*$z/$n-$xz)/($zz-$z*$z/$n)
        $v=($x+$k*$z)/$n
        $r2=0.
        foreach($q in $rows){$e=([double]$q.x_last+$k*[double]$q.z-$v);$r2+=$e*$e}
        if ($map -eq 'hl_s4' -and ($n -ne 37 -or [Math]::Abs($k-1.17625) -gt .00001 -or [Math]::Abs($v-60.565) -gt .001)){throw "Cliff fit mismatch $map"}
        Write-Output "Native cliff $map, y=$y, n=$n, best fit x + $([Math]::Round($k,5)) z = $([Math]::Round($v,3)), RMS $([Math]::Round([Math]::Sqrt($r2/$n),3))"
    }
    $run="$mod\research\r13_run\live-18296"
    $names=@("crashSeaK4","crashSeaK5","crashCanyonK","crashFarK3","crashCheckK","ruinSeaK","ruinSeaK2","ruinSeaK3","ruinTopK")
    foreach ($extra in @("ruinSeaK4","ruinSeaK5")) {
        if(Test-Path "$run\$extra-state.json"){$names+=$extra}
        else {Write-Output "Only visual inspection for $extra, no matching state file"}
    }
    $names+=@(Get-ChildItem "$run\ruinSeaK*-state.json" -File|ForEach-Object {$_.BaseName -replace '-state$',''})
    $names+=@(Get-ChildItem "$run\*-state.json" -File | Where-Object {Select-String -Quiet -LiteralPath $_.FullName -Pattern '"scene_name": "hl_s5BF"'} |ForEach-Object {$_.BaseName -replace '-state$',''})
    $shots = foreach($shot in ($names | Select-Object -Unique)) {
        $state = Get-Content -LiteralPath "$run\$shot-state.json" -Raw -Encoding UTF8 | ConvertFrom-Json
        $c=$state.camera
        if (!$c.render_active){continue}
        if ($state.scene.scene_name -notin @("hl_s3","hl_s4","hl_s5BF")) {throw "Unexpected camera state for $shot"}
        if($state.menu.cutscene -or !(Test-Path -LiteralPath "$run\$shot.png")){continue}
        $nums=@($c.position.x,$c.position.y,$c.position.z,$c.direction.x,$c.direction.y,$c.direction.z,$c.fov)
        $row=@("$run\$shot.png") + @($nums | ForEach-Object {$_.ToString('R',[Globalization.CultureInfo]::InvariantCulture)})
        ($row+@($state.scene.scene_name)) -join [char]9
    }
    Set-Content -LiteralPath "$work\shots.tsv" -Value $shots -Encoding UTF8
    & $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll "/out:$work\CheckRays.exe" "$root\CheckRays.cs"
    Assert-HillsCommand 'Compile ray checker'
    & "$work\CheckRays.exe" "$work\shots.tsv"
    Assert-HillsCommand 'Check R13k camera rays'

}
finally {
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
    $env:TMPDIR = $oldTmpDir
    if (Test-Path -LiteralPath $work -PathType Container) {
        $resolved = (Resolve-Path -LiteralPath $work).ProviderPath
        if ($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
            [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
