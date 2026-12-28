# R15e source copy only. Never executes Magicka, its patcher or the compiled library.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$base="$mod\research\r13_run\R15e-sources"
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
    & git -C "$work" apply --whitespace=error-all "$root\WheelRecipes.diff"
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
    Write-Output 'PASS R15e copy, patch application, CLR 2 x86, stock game/XNA 3.1 references'
    & "$root\Catalogue.ps1" -OutFile "$work\catalog.tsv"
    $runtime=Get-Content "$src\RuntimeHooks.cs" -Encoding UTF8 -Raw
    $hud=Get-Content "$src\ControlCard.cs" -Encoding UTF8 -Raw
    $route=[regex]::Match($runtime,'(?ms)^        public static bool RouteShortcut\(.*?^        \}').Value
    $recipe=[regex]::Match($runtime,'(?ms)^        private static bool sRecipeTurn;.*?^        \}').Value
    $card=[regex]::Match($hud,'(?ms)^        private static Texture2D recipeCard;.*?^        \}').Value.Replace('Environment.TickCount','Now')
    $layout=[regex]::Match($hud,'(?ms)^                            float fit = .*?^                            sprites.Draw\(row,new Rectangle\((.*?),rw,rh\),tint\);')
    if(!$recipe -or !$route -or !$card -or !$layout.Success){throw 'Missing UI or runtime method'}
    $rect=$layout.Value.Replace('sprites.Draw(row,new Rectangle(','int[] xy = new int[] {').Replace(',rw,rh),tint);','}; x=xy[0];y=xy[1];width=rw;height=rh;')
    if($runtime -notmatch '(?s)private static void ResetButtons\(\)\s*\{\s*Recipe = null;\s*sRecipeTurn = false;' -or
       $runtime -notmatch '(?s)if \(!sInputAllowedAtStart \|\| IsGameplayInputBlocked\(avatar\)\)\s*\{\s*ResetButtons\(\);.*?WheelRecipe.Read\(avatar,' -or
       $runtime -notmatch '(?s)if \(!sEnabled\).*?RestoreBindings\(\);' -or
       !$hud.Contains('if (avatar != null && wheel == 0 && !RuntimeHooks.EscapePrompt)')){throw 'Missing cancellation gate'}
    if($recipe -match 'Conjure|SpellQueue|\.Boost\(|TryAdd|SetPosition|InputQueue|TomeMagick\s*='){throw 'Only a passive hint is allowed'}
    $code=(Get-Content "$root\Probe.cs" -Encoding UTF8 -Raw).Replace('// INSERT_ROUTE',$route).Replace('// INSERT_RECIPE',$recipe).Replace('// INSERT_CARD',$card).Replace('// INSERT_LAYOUT',$rect)
    Set-Content -LiteralPath "$work\Probe.cs" -Encoding UTF8 -Value $code
    & $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll "/out:$work\Probe.exe" "$work\Probe.cs" "$src\SpellDial.cs"
    if($LASTEXITCODE){throw 'Probe failed to compile'}
    & "$work\Probe.exe" "$work\catalog.tsv"
    if($LASTEXITCODE){throw 'Probe tests failed'}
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
