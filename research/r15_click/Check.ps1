# R15g source copy only. Never executes Magicka, its patcher or the compiled library.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$base="$mod\research\r13_run\R15g-sources"
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $src=Join-Path $work 'FirstPersonMod\src'
    New-Item -ItemType Directory -Path $src | Out-Null
    foreach($file in Get-ChildItem "$base" -Filter '*.cs' | Where-Object {$_.Name -ne 'PatchMagicka.cs'}){
        Copy-Item -LiteralPath $file.FullName -Destination $src
    }
    & git -C "$work" apply --whitespace=error-all "$root\Recoil.diff"
    if($LASTEXITCODE){throw 'Isolated diff failed'}
    & git -C "$work" apply --whitespace=error-all "$root\Recoil2.diff"
    if($LASTEXITCODE){throw 'Isolated timing diff failed'}
    $fw="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$fw\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $core=Join-Path (Get-Item 'Env:ProgramFiles(x86)').Value 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $files=@(Get-ChildItem "$src\*.cs"|ForEach-Object {$_.FullName})
    & $compiler /nologo /target:library /platform:x86 /define:R7_NATIVE_RENDER_PROBE /reference:System.Drawing.dll /nowarn:0649 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$game\PolygonHead.dll" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/reference:$core" "/out:$work\Isolated.dll" @files
    if($LASTEXITCODE){throw 'Isolated compile failed'}
    Write-Output 'PASS R15g copy, patch application, CLR 2 x86, stock game/XNA 3.1 references'
    $read=Get-Content -Raw -Encoding UTF8 "$mod\research\r13_chill\BladeData.cs"
    $start=$read.IndexOf('static byte[] Payload(')
    $stop=$read.IndexOf('static void Check(')
    if($start -lt 0 -or $stop -le $start){throw 'Decoder extraction failed'}
    $decoder=$read.Substring($start,$stop-$start).Replace('s.CopyTo(output);','byte[] block = new byte[16384]; int n; while ((n=s.Read(block,0,block.Length))>0) output.Write(block,0,n);')
    $clipcheck=(Get-Content -Raw -Encoding UTF8 "$root\Clips.cs").Replace('// INSERT_XNB',$decoder)
    Set-Content -LiteralPath "$work\Clips.cs" -Encoding UTF8 -Value $clipcheck
    & $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\Clips.exe" "$work\Clips.cs"
    if($LASTEXITCODE){throw 'Clips compile failed'}
    & "$work\Clips.exe" "$game\Content"
    if($LASTEXITCODE){throw 'Clips failed'}
    $template=Get-Content -Raw -Encoding UTF8 "$root\Probe.cs"
    $runtime=Get-Content -Raw -Encoding UTF8 "$src\RuntimeHooks.cs"
    if(!$runtime.Contains('!DialProfile && sAimCursor > 0 && !avatar.Chanting')){throw 'Interaction gate changed'}
    foreach($stage in 'before','after'){
        if($stage -eq 'before'){$where=$base}else{$where=$src}
        $hands=Get-Content -Raw -Encoding UTF8 "$where\NativeHandsCandidate.cs"
        $from=$hands.IndexOf('private static bool IsGungnir(')
        $to=$hands.IndexOf('private static void UpdateAnimation(')
        if($from -lt 0 -or $to -le $from){throw 'Method extraction failed'}
        $code=$template.Replace('// INSERT_METHODS',$hands.Substring($from,$to-$from))
        Set-Content -LiteralPath "$work\Probe.cs" -Encoding UTF8 -Value $code
        & $compiler /nologo /target:exe /platform:x86 /nowarn:0649,0169 "/reference:$xna" "/out:$work\Probe.exe" "$work\Probe.cs" "$where\SwordStroke.cs" "$where\SpellDial.cs" "$where\FpsButtons.cs"
        if($LASTEXITCODE){throw 'Probe compile failed'}
        & "$work\Probe.exe" $stage
        if($LASTEXITCODE){throw 'Probe failed'}
    }
} finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    if(Test-Path -LiteralPath $work -PathType Container){
        $resolved=(Resolve-Path -LiteralPath $work).ProviderPath
        if($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
           [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$'){
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
