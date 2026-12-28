# R15z source copy only. Never executes Magicka, its patcher or the compiled library.
param([switch]$UseSrcCopy)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$base="$mod\research\r13_run\R15z-sources"
if($UseSrcCopy){$base="$mod\src"}
Write-Output ("Base copy " + $base)
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $src=Join-Path $work 'FirstPersonMod\src'
    New-Item -ItemType Directory -Path $src | Out-Null
    foreach($file in Get-ChildItem "$base" -Filter '*.cs' | Where-Object {$_.Name -notin 'PatchMagicka.cs','PatchPolygonHead.cs'}){
        Copy-Item -LiteralPath $file.FullName -Destination $src
    }
    & git -C "$work" apply --whitespace=error-all "$root\Escape.diff"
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
    Write-Output 'PASS source copy, patch application, CLR 2 x86, stock game/XNA 3.1 references'
    $hooks=Get-Content "$src\RuntimeHooks.cs" -Raw -Encoding UTF8
    $card=Get-Content "$src\ControlCard.cs" -Raw -Encoding UTF8
    $part=[regex]::Match($hooks, '(?ms)^            internal static bool MayPrepare\(Avatar .*?^            internal static string Thaw\(Avatar a\).*?^            \}')
    if(!$part.Success){throw 'Missing Thaw'}
    if(!$card.Contains('RuntimeHooks.ThawNotice ?? RuntimeHooks.FavoriteNotice') -or
       $card -notmatch 'help \? card : RuntimeHooks.MagickPrompt \? magick :\s+RuntimeHooks.EscapePrompt \? escape' -or
       !$hooks.Contains('sGripped = avatar.IsGripped || (FpsLayout && avatar.IsEntangled);') -or
       !$hooks.Contains('mouse.MiddleButton == ButtonState.Pressed || keys.IsKeyDown(Keys.C)') -or
       !$hooks.Contains('Keys.E, Keys.R, Keys.F, Keys.G, Keys.LeftShift') -or
       !$hooks.Contains('try { ThawNotice = WheelRecipe.Thaw(avatar); }')){throw 'Wrong routes or priority'}
    foreach($n in '23','24'){
        $json=Join-Path $mod "research\r13_run\live-23068\ruinB$n-state.json"
        if(!(Test-Path -LiteralPath $json)){Write-Output "SKIP optional B$n state";continue}
        $snapshot=Get-Content -LiteralPath $json -Raw -Encoding UTF8 | ConvertFrom-Json
        $playerState=$snapshot.player
        if($playerState.current_status_effect -ne 'Frozen' -or $playerState.is_gripped -or
            $playerState.cast_type -ne 'Blast' -or $playerState.spell_queue.Count -ne 0 -or
            !$playerState.is_self_shielded -or !$snapshot.tutorial.cast_types.self -or
            !$snapshot.tutorial.elements.fire){throw "Different B$n fixture"}
        Write-Output "PASS B$n frozen, shield, no grip, empty queue, Fire and Self allowed"
    }
    $probe=(Get-Content "$root\Probe.cs" -Raw -Encoding UTF8).Replace('// INSERT_METHODS',$part.Value)
    [IO.File]::WriteAllText("$work\Probe.cs",$probe,[System.Text.Encoding]::UTF8)
    & $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /nowarn:0649,0414 "/out:$work\Probe.exe" "$work\Probe.cs" "$src\SpellDial.cs" "$src\FpsButtons.cs"
    if($LASTEXITCODE){throw 'Thaw test compile failed'}
    & "$work\Probe.exe"
    if($LASTEXITCODE){throw 'Thaw tests failed'}
    $compiler4="$fw\v4.0.30319\csc.exe"
    Copy-Item -LiteralPath "$mod\tools\cecil\lib\net40\Mono.Cecil.dll" -Destination $work
    & $compiler4 /nologo /target:exe /platform:x86 "/reference:$work\Mono.Cecil.dll" "/out:$work\Stock.exe" "$root\Stock.cs"
    if($LASTEXITCODE){throw 'Metadata test compile failed'}
    & "$work\Stock.exe" "$stock" "$work\Isolated.dll"
    if($LASTEXITCODE){throw 'Metadata checks failed'}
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
