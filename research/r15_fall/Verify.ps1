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
    & git -C "$work" apply --whitespace=error-all "$root\Fall.diff"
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
    $hooks=Get-Content -LiteralPath "$src\RuntimeHooks.cs" -Encoding UTF8 -Raw
    function Read-CodeRegion([string]$from,[string]$until) {
        $a=$hooks.IndexOf($from)
        $b=$hooks.IndexOf($until,$a+1)
        if($a -lt 0 -or $b -lt $a){throw "Missing source region $from"}
        return $hooks.Substring($a,$b-$a)
    }
    function Write-VectorLiteral($v) {
        $nums=@($v.x,$v.y,$v.z) | ForEach-Object {([single]$_).ToString('R',[Globalization.CultureInfo]::InvariantCulture)+'f'}
        return 'new Vector3('+($nums -join ',')+')'
    }
    $captures=''
    foreach($n in 20..24){
        $sample=Get-Content "$mod\research\r13_run\live-29428\lockI$n-state.json" -Raw -Encoding UTF8 | ConvertFrom-Json
        $player=$sample.player
        if($player.current_state -notin @('Magicka.GameLogic.Entities.CharacterStates.IdleState','Magicka.GameLogic.Entities.CharacterStates.DeadState')) {throw "Unexpected archive state I$n"}
        $dead=([bool]$player.dead).ToString().ToLowerInvariant()
        $ground=([bool]$player.body.is_touching_ground).ToString().ToLowerInvariant()
        $position=Write-VectorLiteral $player.position
        $velocity=Write-VectorLiteral $player.body.velocity
        $captures+="sAvatar.Position=$position; body.Velocity=$velocity; body.Ground=$ground; sAvatar.Dead=$dead; sAvatar.CurrentState=new $($player.current_state)();"
        switch($n){
            22 {$captures+='Frame(true,false,false,"I22");'}
            23 {$captures+='Frame(false,false,initial,"I23");'}
            default {$captures+='Frame(false,true,false,"ground I'+$n+'");'}
        }
    }
    $probe=Get-Content "$root\Probe.cs" -Raw -Encoding UTF8
    $probe=$probe.Replace('// LOCAL_BODY',(Read-CodeRegion 'private delegate Magicka.Network.NetworkState ReadMode();' 'private static bool Near(Vector3 p, bool afterVlad)'))
    $probe=$probe.Replace('// HIDE_BODY',(Read-CodeRegion 'public static bool HideThirdPersonBody(' '// Pickable.Update runs'))
    $probe=$probe.Replace('// POSE_BODY',(Read-CodeRegion 'private static readonly string[] sMineExclusions' ([string][char]10+'    }')))
    $probe=$probe.Replace('// CAPTURE_BODY',$captures)
    [IO.File]::WriteAllText("$work\Probe.cs",$probe)
    & $compiler /nologo /target:exe /platform:x86 /nowarn:0649,0414 "/reference:$xna" "/out:$work\Probe.exe" "$work\Probe.cs"
    if($LASTEXITCODE){throw 'Isolated test compile failed'}
    & "$work\Probe.exe"
    if($LASTEXITCODE){throw 'Camera regression failed'}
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
