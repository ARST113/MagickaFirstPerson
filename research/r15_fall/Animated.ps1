$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$TMP0=$env:TMP
$TEMP0=$env:TEMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $pr=Get-Content "$mod\research\r13_ewcontrol\Probe.cs" -Raw
    $dec=Get-Content "$mod\research\r13_ewcontrol\Decoder.cs" -Raw
    $pr=$pr.Replace('"ew_s2"','"mi_s4"').Replace('active.Name.StartsWith("island")','active.Depth==0')
    $add=@'
static void RecordMovingTriangle(float[,] vs,int a,int b,int c) {
    XMat world=XMat.Identity;
    string name="";
    for(int j=chain.Count-1;j>=0;j--){world*=chain[j].First;name=chain[j].Name+"/"+name;}
    string line=name;
    foreach(int k in new int[]{a,b,c}){
        var v=Vector3.Transform(new Vector3(vs[k,0],vs[k,1],vs[k,2]),world);
        line+="\t"+v.X.ToString("R")+"\t"+v.Y.ToString("R")+"\t"+v.Z.ToString("R");
    }
    Console.WriteLine(line);
}
'@
    $pr=$pr.Replace('static void FinishPart()',$add+"`nstatic void FinishPart()")
    $dec=$dec -replace 'if \(kind=="LevelModel\.CollisionSkin" \|\|[^\r\n]*','if(kind=="AnimatedLevelPart.CollisionSkin")RecordMovingTriangle(triV,a,b,c);'
    Set-Content "$work\Decoder.cs" -Encoding UTF8 -Value $dec
    Set-Content "$work\Probe.cs" -Encoding UTF8 -Value $pr
    Set-Content "$work\spots-mi_s4.tsv" -Encoding ASCII -Value "bridge`t11.33959`t7.87461`t-78.47355"
    & $compiler /nologo /target:exe /platform:x86 /optimize "/reference:$xna" /main:WorldSurvey "/out:$work\Probe.exe" "$work\Probe.cs" "$work\Decoder.cs" "$mod\rebuild_all\enclosures\auto_eye_clearance_preflight\SourceXnb.cs"
    if($LASTEXITCODE){throw 'Animated collision check compile failed'}
    Copy-Item "$mod\research\r13_endworld\Probe.exe.config" -Destination "$work\Probe.exe.config"
    Push-Location -LiteralPath $work
    try { & "$work\Probe.exe" "$game\Content\Levels\Mines" "$work" |Set-Content "$work\moving.tsv" -Encoding ASCII }
    finally { Pop-Location }
    if($LASTEXITCODE){throw 'Animated collision read failed'}
    Get-Content "$work\parts.tsv" |Where-Object {$_ -match '@first|@last' -and [int]($_.Split([char]9)[5]) -gt 0}
    $py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
    & $py -B "$root\Depth.py" "$work\moving.tsv" "$work\frames.tsv"
    if($LASTEXITCODE){throw 'Depth checks failed'}
} finally {
    $env:TEMP=$TEMP0
    $env:TMP=$TMP0
    if(Test-Path -LiteralPath $work -PathType Container){
        $resolved=(Resolve-Path -LiteralPath $work).ProviderPath
        if($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
           [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$'){
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
