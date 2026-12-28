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
    $pr=$pr.Replace('"ew_s2"','"sw_s2"').Replace('active.Name.StartsWith("island")','active.Depth==0')
    $add=@'
static void RecordLiquid(NativeBuffer vb,NativeBuffer ib,VertexDecl d,int stride,int n,int id){
    using(var w=new StreamWriter("liquid-"+id+".tsv")){
        for(int i=0;i<3*n;i++){
            int k=Index(ib,i,"liquid");
            int pos=k*stride+d.Position;
            w.WriteLine(string.Join("\t",new object[]{BitConverter.ToSingle(vb.Data,pos),BitConverter.ToSingle(vb.Data,pos+4),BitConverter.ToSingle(vb.Data,pos+8),BitConverter.ToSingle(vb.Data,k*stride+d.Color),BitConverter.ToSingle(vb.Data,k*stride+24),BitConverter.ToSingle(vb.Data,k*stride+28)}));
        }
    }
}
'@
    $pr=$pr.Replace('static void FinishPart()',$add+[Environment]::NewLine+'static void FinishPart()')
    $dec=$dec -replace 'if \(kind=="LevelModel\.CollisionSkin" \|\|[^\r\n]*',''
    $dec=$dec.Replace('Current.PhysicsEnd = (int)R.BaseStream.Position;','Current.PhysicsEnd=(int)R.BaseStream.Position; Console.WriteLine("parts=physics entities "+Current.PhysicsEntities+", visual effects "+Current.Effects);')
    $dec=$dec.Replace('Current.Liquids.Add(liquid);','RecordLiquid(vb,ib,decl,stride,triangles,Current.Liquids.Count); Console.WriteLine(field+" triangles="+triangles+" vertices="+vertices+" type="+type+" stride="+stride+" offset="+offset+" collision="+collision); Current.Liquids.Add(liquid);')
    $dec=$dec.Replace('return Encoding.UTF8.GetString(bytes);','string s=Encoding.UTF8.GetString(bytes); if(field.Contains("effect") || field.Contains("external template") || field.Contains("water") || field.Contains("bottom")||s.ToLowerInvariant().Contains("wing")) Console.WriteLine(field+"="+s); return s;')
    $dec=$dec.Replace('Floats(1 + 2 + 2 + 1 + 3 + 3 + 1 + 1 + 1, field + " water parameters");','Console.Write(field+" water settings"); for(int i=0;i<15;i++) Console.Write(" "+F(field)); Console.WriteLine();')
    Set-Content "$work\Decoder.cs" -Encoding UTF8 -Value $dec
    Set-Content "$work\Probe.cs" -Encoding UTF8 -Value $pr
    Set-Content "$work\spots-sw_s2.tsv" -Encoding ASCII -Value "pond`t-10.431`t-0.0908`t28.5109"
    & $compiler /nologo /target:exe /platform:x86 /optimize "/reference:$xna" /main:WorldSurvey "/out:$work\Probe.exe" "$work\Probe.cs" "$work\Decoder.cs" "$mod\rebuild_all\enclosures\auto_eye_clearance_preflight\SourceXnb.cs"
    if($LASTEXITCODE){throw 'Animated collision check compile failed'}
    Copy-Item "$mod\research\r13_endworld\Probe.exe.config" -Destination "$work\Probe.exe.config"
    Push-Location -LiteralPath $work
    try { & "$work\Probe.exe" "$game\Content\Levels\Swamp" "$work" |Set-Content "$work\moving.tsv" -Encoding ASCII }
    finally { Pop-Location }
    if($LASTEXITCODE){throw 'Animated collision read failed'}
    [xml]$xml=Get-Content "$game\Content\Levels\Swamp\sw_s2.xml" -Encoding UTF8 -Raw
    $examine=$xml.SelectSingleNode("//OnInteract[@locator='poi_xwing' and @type='Examine']")
    if(!$examine -or $examine.startDialog.dialog -ne 'xwing' -or $examine.animHighlight) {throw 'Examine action changed'}
    $survey=Get-Content "$work\moving.tsv" -Raw
    if($survey -notmatch 'parts=physics entities 0, visual effects 24' -or $survey -notmatch 'sw_s2 parts=26' -or $survey -notmatch 'triangles=9219 vertices=4941 type=Water' -or $survey -notmatch 'dirt00_0' -or $survey -notmatch 'WaterNormals_0'){throw 'Unexpected scene inventory'}
    $sky=Get-Content "$mod\research\r13_run\R15l-sources\SkyBackground.cs" -Encoding UTF8 -Raw
    if ($sky.Contains('sw_s2') -or !$sky.Contains('if ((!flight && !boss && !String.Equals(scene.Name, "hl_s1"')){throw 'Check R15l sky gates'}
    Write-Output 'PASS original XML, scene inventory, R15l water extension gates'
    Get-Content "$work\moving.tsv" |Where-Object {$_ -match 'liquid|[Xx][Ww]ing|parts='}
    Get-Content "$work\moving.tsv" | Where-Object {$_ -match 'external template|effect\[[0-9]+\] effect='}| ForEach-Object {$_.Split('=')[-1]}|Group-Object|ForEach-Object {Write-Output ("{0} {1}" -f $_.Count,$_.Name)}
    Get-Content "$work\parts.tsv" |Where-Object {$_ -match '@first' }|ForEach-Object {$s=$_.Split([char]9); if([int]$s[5] -eq 0){Write-Output ("No mesh " + $s[1])}else{Write-Output $_}}
    $py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
    & $py -B "$root\Geometry.py" "$work"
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
