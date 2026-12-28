# R15i source copy only. Never executes Magicka, its patcher or the compiled library.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$base="$mod\research\r13_run\R15i-sources"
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
    & git -C "$work" apply --whitespace=error-all "$root\AreaZ.diff"
    if($LASTEXITCODE){throw 'Isolated diff failed'}
    $fw="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$fw\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $core=Join-Path (Get-Item 'Env:ProgramFiles(x86)').Value 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $files=@(Get-ChildItem "$src\*.cs"|ForEach-Object {$_.FullName})
    & $compiler /nologo /target:library /platform:x86 /define:R7_NATIVE_RENDER_PROBE /reference:System.Drawing.dll /nowarn:0649 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$game\PolygonHead.dll" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/reference:$core" "/out:$work\Isolated.dll" @files
    if($LASTEXITCODE){throw 'Isolated compile failed'}
    Write-Output 'PASS R15i copy, patch application, CLR 2 x86, stock game/XNA 3.1 references'
    function Get-Excerpt([string]$text,[string]$first,[string]$last) {
        $p=$text.IndexOf($first)
        if($p -lt 0){throw "Missing $first"}
        $q=$text.IndexOf($last,$p+$first.Length)
        if($q -le $p){throw "Missing $last"}
        $text.Substring($p,$q-$p)
    }
    $hooks=Get-Content "$src\RuntimeHooks.cs" -Encoding UTF8 -Raw
    $card=Get-Content "$src\ControlCard.cs" -Encoding UTF8 -Raw
    $probe=Get-Content "$root\Probe.cs" -Encoding UTF8 -Raw
    $probe=$probe.Replace('// INSERT_BINDINGS',(Get-Excerpt $hooks 'internal static class SpellProfileBindings' 'public static class RuntimeHooks'))
    $probe=$probe.Replace('// INSERT_POLL',(Get-Excerpt $hooks 'private static void ResetButtons()' 'private static MethodInfo sIsValidMouseKey'))
    $probe=$probe.Replace('// INSERT_QUERY',(Get-Excerpt $hooks 'public static bool RouteButton(' 'public static bool RouteUse('))
    $profile=(Get-Excerpt $hooks 'internal static bool FpsLayout' 'internal static bool LayeredSpells') + (Get-Excerpt $hooks 'internal static bool Swapped' 'public static bool RouteElement(')
    $probe=$probe.Replace('// INSERT_PROFILE',$profile)
    $make=Get-Excerpt $card 'using (Gdi.Bitmap image' 'image.Save(data,'
    $make=$make.Replace('g.DrawString(keys[i], key, gold, x, y);','if(i==8) Check(g.MeasureString(keys[i],key).Width<120,"Z / X2 fit"); g.DrawString(keys[i], key, gold, x, y);')
    $note=[regex]::Match($make,'g\.DrawString\(("С Q E R F[^;]+?), label, ivory, 115, 527\);')
    if(!$note.Success){throw 'Missing Shift note'}
    $measure='float textWidth=g.MeasureString('+$note.Groups[1].Value+',label).Width; Check(115+textWidth<=width-23,"note exceeds card"); Console.WriteLine("F1 swapped={0}, footer right={1:F1}, limit={2}",Swapped,115+textWidth,width-23); '
    $make=$make.Replace($note.Value,$measure+$note.Value)
    $probe=$probe.Replace('// INSERT_CARD',$make+'image.Save(Path.Combine(folder,Swapped?"F1-swapped.png":"F1.png"),Gdi.Imaging.ImageFormat.Png); }')
    Set-Content "$work\Probe.cs" -Encoding UTF8 -Value $probe
    foreach($test in "$work\Probe.cs","$mod\research\r11_controls\FpsButtons.Tests.cs","$mod\research\r15_input\SpellDial.Tests.cs"){
        & $compiler /nologo /target:exe /platform:x86 /nowarn:0649,0414 /reference:System.Drawing.dll "/reference:$xna" "/out:$work\Probe.exe" "$test" "$src\SpellDial.cs" "$src\FpsButtons.cs"
        if($LASTEXITCODE){throw "Test compile failed for $test"}
        & "$work\Probe.exe" $root
        if($LASTEXITCODE){throw "Test failed for $test"}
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
