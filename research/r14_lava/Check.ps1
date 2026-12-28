# Standalone offline terrain and lighting survey. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-LavaCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $base="$mod\research\r13_run\R14f-sources"
    $path="$work\FirstPersonMod\src\SkyBackground.cs"
    New-Item -ItemType Directory -Path (Split-Path -Parent $path) | Out-Null
    Copy-Item -LiteralPath "$base\SkyBackground.cs" -Destination $path
    & git -C "$work" apply --whitespace=error-all "$root\Cavern.diff"
    Assert-LavaCommand 'Apply diff to isolated R14f text'
    $text=[IO.File]::ReadAllText($path)
    foreach($part in @(
        'if (!night && rock == null)',
        'if (rock != null) source = "#define RUINS_CAVERN 1\n" + source;',
        'if (rock != null) effect.Parameters["RockMap"].SetValue(rock);',
        'Texture2D rock = IsCavern(scene) ? CavernRock(scene) : null;',
        'if (scene.Indoors && nightCube == null && rock == null) return null;',
        'if (!active) { slot.Clear(); return; }',
        'ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;',
        'o.Position=float4(position.xy+HalfPixel,1,1);',
        'finally { if (ocean != null || cliffCoast) graphics.Textures[1] = previousWave; }',
        'graphics.Textures[0] = previousTexture;',
        'float3 scale = 1.0 / float3(182,66,156);',
        'float3 origin = (CameraPosition + float3(8,8,65))*scale;',
        'smoothstep(220,260,travel)',
        (Get-FileHash "$game\Content\Levels\Ruins\ru_s5.xnb").Hash
    )) {
        if(!$text.Contains($part)){throw "Unexpected draw path for $part"}
    }
    [xml]$xml=Get-Content "$game\Content\Levels\Ruins\ru_s5.xml" -Raw
    if($xml.Scene.Indoor -ne 'true' -or $xml.Scene.fog.start -ne 220 -or $xml.Scene.fog.end -ne 260 -or
       $xml.Scene.fog.color -ne '1.0,0.3,0.1' -or $xml.Scene.bloom.threshold -ne 6 -or
       $xml.Scene.SkyMap -or !$xml.SelectSingleNode("//addcameraeffect[@effect='weather_sparks']")){throw "Profile differs"}
    Write-Output 'PASS R14f text diff, stock scene, fog, bloom, sparks, far depth, s0 restore, no cube fallback on error'
    $fixture=[IO.File]::ReadAllText("$root\Check.cs")
    $head=$text.IndexOf('private static bool IsInn(')
    $end=$text.IndexOf('private static bool NightStreet(')
    $h2=$text.IndexOf('internal static bool ShouldDraw(')
    $e2=$text.IndexOf('internal static Vector3 ScreenRay(')
    if($head -lt 0 -or $end -le $head -or $h2 -lt 0 -or $e2 -le $h2){throw 'Source layout changed'}
    $fixture=$fixture.Replace('/*PROFILES*/',$text.Substring($head,$end-$head))
    $fixture=$fixture.Replace('/*SHOULD_DRAW*/',$text.Substring($h2,$e2-$h2))
    Set-Content "$work\Checks.cs" -Value $fixture -Encoding UTF8
    & $compiler /nologo /target:library /platform:x86 /define:API "/reference:$xna" "/reference:$game\Magicka.exe.before_firstperson_v11042" "/reference:$game\PolygonHead.dll.before_firstperson_v11042" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/out:$work\CavernApi.dll" "$work\Checks.cs" "$base\SceneEnclosureSource.cs"
    Assert-LavaCommand 'Compile only API fixtures'
    Write-Output 'PASS standalone signatures, original Magicka and PolygonHead from 1.10.4.2, XNA 3.1'
    & $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\Checks.exe" "$work\Checks.cs" "$base\SceneEnclosureSource.cs"
    Assert-LavaCommand 'Compile only offline fixtures'
    & "$work\Checks.exe" "$base\SkyBackground.cs" "$path"
    Assert-LavaCommand 'Compare original seven shaders, compile cavern and run profile fixtures'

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
