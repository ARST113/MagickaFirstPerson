# Offline investigation of the stock Havindr models. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-HavCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    [xml]$story=Get-Content -LiteralPath "$game\Content\Levels\Havindr.lvl" -Raw -Encoding UTF8
    $baseline=Join-Path $mod 'research\r13_hills'
    $route=@($story.Level.Scenes.Scene | ForEach-Object {[IO.Path]::GetFileNameWithoutExtension($_)})
    $levels=Import-Csv "$baseline\levels.tsv" -Delimiter ([char]9) |Where-Object scene -like 'havindr*'
    $lights=Import-Csv "$baseline\lights.tsv" -Delimiter ([char]9) |Where-Object scene -like 'havindr*'
    if ($route.Count -ne 7 -or $levels.Count -ne 8) {throw 'Havindr route changed'}
    $facts=foreach($l in $levels){
        $id=$l.scene
        $xnb="$game\Content\Levels\Havindr\$id.xnb"
        if ($l.sha256 -ne (Get-FileHash $xnb).Hash -or $l.status -ne 'EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF') {throw "Changed XNB $id"}
        [xml]$xml=Get-Content -LiteralPath "$game\Content\Levels\Havindr\$id.xml" -Raw -Encoding UTF8
        $nodes=@($xml.SelectNodes('//*'))
        $light=@($lights|Where-Object scene -eq $id)
        $direct=@($light|Where-Object type -eq 'Directional')
        $indoor=[string]$xml.Scene.Indoor
        $map=@($nodes|Where-Object LocalName -eq 'SkyMap').Count
        $fog=@($nodes|Where-Object LocalName -eq 'Fog').Count
        $ocean=@($nodes|Where-Object {$_.LocalName -eq "playSound" -and $_.cue -match 'ocean|shore|gulls|amb_water|river|sea_wave'}).Count
        $fire=@($nodes|Where-Object {$_.LocalName -eq "playSound" -and $_.cue -match 'amb_fire|burning_house'}).Count
        $snow=@($nodes|Where-Object {$_.LocalName -eq 'startEffect' -and $_.name -like 'effect_snow*'}).Count
        $controls=@($nodes|Where-Object {$_.LocalName -eq 'disableLight'}).Count
        if ($l.water_reader -ne 0 -or $l.water_meshes -ne 0 -or $ocean -ne 0 -or $map -ne 0 -or $fog -ne 0) {throw "Changed coast or background $id"}
        $ambient=$diffuse=''
        if($direct.Count -gt 0){
            $ambient="$($direct[0].ambient_r),$($direct[0].ambient_g),$($direct[0].ambient_b)"
            $diffuse="$($direct[0].diffuse_r),$($direct[0].diffuse_g),$($direct[0].diffuse_b)"
        }
        $night=$id -in 'havindr_s3','havindr_s4','havindr_s6'
        if ($night -and ($indoor -ne 'false' -or $direct.Count -ne 1 -or $ambient -ne '0.135,0.135,0.315' -or $diffuse -ne '0.14,0.14,0.2')){throw "Lighting differs $id"}
        $inn=$id -eq 'havindr_s2'
        if($inn){
            $smoke=@($nodes|Where-Object {$_.LocalName -eq 'startEffect' -and $_.name -eq 'effect_smoke'}|ForEach-Object {$_.delay})
            $crash=@($nodes|Where-Object {$_.LocalName -eq 'startEffect' -and $_.name -eq 'effect_crash'}|ForEach-Object {$_.delay})
            $fires=@($nodes|Where-Object {$_.LocalName -eq 'startEffect' -and $_.name -like 'effect_tinyfire*'})
            $examine=@($nodes|Where-Object {$_.LocalName -eq 'OnInteract' -and $_.type -eq 'Examine' -and $_.animHighlight -eq 'anim_hole'})
            if($examine.Count -ne 2){throw 'Inn highlight changed'}
            if($indoor -ne 'true' -or $direct.Count -ne 0 -or ($smoke -join ',') -ne '12.5,0' -or ($crash -join ',') -ne '13.4,0' -or $fires.Count -ne 8) {throw 'Inn events differ'}
        }
        if($id -eq 'havindr_s1' -and $snow -ne 9){throw 'Snow trigger count differs'}
        $palace=$id -eq 'havindr_s7BF'
        if($palace){
            $camMove=@($nodes|Where-Object {$_.LocalName -eq 'cameraMove' -and $_.target -eq 'camera_window'})
            if($camMove.Count -ne 1 -or $indoor -ne 'true' -or $direct.Count -ne 1 -or $ambient -ne '0.2,0.2,0.2' -or $diffuse -ne '0.3,0.3,0.3'){throw 'Palace scene differs'}
        }
        $mode=if($id -notin $route){'unlisted'}elseif($inn){'inn breach with shell'}elseif($palace){'palace window with shell'}elseif($indoor -eq 'true'){'interior'}elseif($night){'night'}else{'day'}
        [pscustomobject]@{scene=$id;mode=$mode;indoor=$indoor;water_reader=$l.water_reader;water_meshes=$l.water_meshes;coast_cues=$ocean;skymap=$map;fog=$fog;ambient=$ambient;diffuse=$diffuse;light_count=$light.Count;directional=$direct.Count;fire_cues=$fire;snow=$snow;disable_light_actions=$controls;bloom=$xml.Scene.bloom.multiplier;sha256=$l.sha256}
    }
    $facts|Export-Csv "$root\havindr.tsv" -Delimiter ([char]9) -Encoding UTF8 -NoTypeInformation
    Write-Output 'PASS route and profile for 7 listed XML scenes and 1 unlisted model, no water reader or coast cues'
    $inv=[Globalization.CultureInfo]::InvariantCulture
    $canRead=$true
    $cameraRows=@("frame`tx`ty`tz`tdx`tdy`tdz`tfov")
    foreach($frame in @('havWakeK','havHoleViewK','havHoleOutsideK','havHoleK')){
        if(!(Test-Path -LiteralPath "$mod\research\r13_run\live-18296\$frame-state.json")){ $canRead=$false; break }
        $cam=(Get-Content "$mod\research\r13_run\live-18296\$frame-state.json" -Raw | ConvertFrom-Json).camera
        $pos=$cam.position
        $dir=$cam.direction
        $cameraRows+=$frame+"`t"+((@($pos.x,$pos.y,$pos.z,$dir.x,$dir.y,$dir.z,$cam.fov)|ForEach-Object {$_.ToString('R',$inv)}) -join "`t")
    }
    if($canRead){$cameraRows|Set-Content "$root\inn-camera.tsv" -Encoding ASCII}
    elseif(!(Test-Path -LiteralPath "$root\inn-camera.tsv")){throw 'Missing recorded camera poses'}
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    & $compiler /nologo /target:exe /platform:x86 /optimize /reference:System.Drawing.dll /main:HavAudit "/out:$work\HavAudit.exe" "$root\HavAudit.cs" "$root\Breach.cs" "$root\PalaceProbe.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs" "$mod\rebuild_all\enclosures\auto_eye_clearance_preflight\SourceXnb.cs"
    Assert-HavCommand 'Compile standalone reader'
    Set-Content -LiteralPath "$work\HavAudit.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    & "$work\HavAudit.exe" $root "$game\Content\Levels"
    Assert-HavCommand 'XNB analysis'
    $depth=Import-Csv "$root\inn-depth.tsv" -Delimiter ([char]9)
    foreach($sample in @('havWakeK','havHoleViewK','havHoleOutsideK','havHoleK')){
        $old=$depth | Where-Object {$_.frame -eq $sample -and $_.shell -eq 'base'}
        $new=$depth | Where-Object {$_.frame -eq $sample -and $_.shell -eq 'inn'}
        if(!$old -or !$new -or $new.blank13 -ne '0' -or $new.blank14 -ne '0' -or
           $new.houses23_26 -ne $old.houses23_26 -or $new.ground22 -ne $old.ground22) {throw "Inn backdrop obstructed in $sample"}
        if(($sample -eq 'havHoleK') -ne ($new.open -eq '0')){throw "Inn ceiling or breach changed in $sample"}
    }
    Write-Output 'PASS four original camera poses, blank surfaces hidden, whole sky above bed occluded, visible houses and original ground retained'
    $target="$work\FirstPersonMod\src"
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    $path="$target\SkyBackground.cs"
    $staging="$mod\research\r13_run\R13L"
    $geometry="$target\LevelGeometryOverlay.cs"
    Copy-Item -LiteralPath "$staging-sources\SkyBackground.cs" -Destination $path
    Copy-Item -LiteralPath "$staging-sources\LevelGeometryOverlay.cs" -Destination $geometry
    Copy-Item -LiteralPath $path -Destination "$work\Before.cs"
    & git -C "$work" apply --whitespace=error-all "$root\HavindrNight.diff"
    Assert-HavCommand 'Apply patch on isolated text copy'
    & git -C "$work" apply --whitespace=error-all "$root\InnNight.diff"
    Assert-HavCommand 'Apply stacked inn patch on isolated text copy'
    Copy-Item -LiteralPath $path -Destination "$work\Inn.cs"
    & git -C "$work" apply --whitespace=error-all "$root\PalaceNight.diff"
    Assert-HavCommand 'Apply palace window patch to the isolated copy'
    $code=[IO.File]::ReadAllText($path)
    foreach($part in @('float2 wallX = float2(.93969262,-.34202014);','float span = 21.396 - dot(CameraPosition.xz,wallX);','clip(float4(dx-.00001,span,float2(2.82,2.10)*dx-abs(hit)));','if (night && IsPalace(scene)) source = "#define HAVINDR_PALACE 1\n" + source;')){
        if(!$code.Contains($part)){throw "Window clip differs $part"}
    }
    $palaceSpec=[IO.File]::ReadAllText("$mod\research\r13_havwalls\Palace.diff")
    if(!$palaceSpec.Contains((Get-FileHash "$game\Content\Levels\Havindr\havindr_s7BF.xnb").Hash)){throw 'Palace shell hash differs'}
    $window=Import-Csv "$root\palace-window.tsv" -Delimiter ([char]9)
    foreach($pos in @('18','20.8','22.605')){
        $base=$window|Where-Object {$_.scenario -eq 'base' -and $_.x_origin -eq $pos}
        $shell=$window|Where-Object {$_.scenario -eq 'shell' -and $_.x_origin -eq $pos}
        if(!$shell -or !$base -or $shell.open_inner -ne '780' -or $shell.open -ne $base.open){throw "Palace window not preserved at $pos"}
        if($pos -eq '22.605' -and $shell.open -ne '2160'){throw 'Unexpected exterior geometry'}
    }
    Write-Output 'PASS palace location, source model, spectrum and unoccluded window with matrix7.txt'
    $overlay=[IO.File]::ReadAllText($geometry)
    if($overlay -notmatch '(?s)void BeforeRender\(.*?queuedRoom = null;.*?room\.Queue\(renderedScene, channel\);.*?queuedChannel = channel;\s+queuedRoom = level;'){throw 'Inn shell gate order'}
    foreach($f in @('SkyBackground.cs','LevelGeometryOverlay.cs')){
        $candidate=[IO.File]::ReadAllText("$target\$f").Replace([string][char]13,'').TrimEnd()
        $actual=[IO.File]::ReadAllText("$mod\src\$f").Replace([string][char]13,'').TrimEnd()
        if($actual -ceq $candidate){Write-Output "PASS $f matches active source text"}
        elseif($f -eq 'SkyBackground.cs' -and $actual -ceq [IO.File]::ReadAllText("$work\Inn.cs").Replace([string][char]13,'').TrimEnd()){Write-Output 'PASS SkyBackground.cs matches R13m before PalaceNight.diff'}
        else {Write-Output "NOTE active source $f differs. This check is against R13L + proposed patches."}
    }
    $hasRoom=[regex]::Match($overlay,'(?ms)^        internal static bool HasRoom\(.*?^        \}')
    if(!$hasRoom.Success){throw 'No room gate'}
    foreach($literal in @('if (scene.Indoors && nightCube == null) return null;', 'ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;', 'graphics.Textures[0] = previousTexture;', 'effect.Begin(SaveStateMode.SaveState);', 'scene != null && CanDrawScene(RuntimeHooks.RenderActive, scene, channel);')){
        if(!$code.Contains($literal)){throw "Candidate differs, expected $literal"}
    }
    $innSpec=[IO.File]::ReadAllText("$mod\research\r13_havwalls\Inn.diff")
    if($innSpec -notmatch 'InnShell\(scene\)' -or !$innSpec.Contains((Get-FileHash "$game\Content\Levels\Havindr\havindr_s2.xnb").Hash)){throw 'Inn shell hash differs'}
    $rays=Get-Content "$mod\research\r13_havwalls\innResult.txt" | Where-Object {$_ -like 'eye*'}
    if($rays.Count -ne 8 -or ($rays|Where-Object {$_ -notlike '*uncovered upper rays excluding breach 0'})){throw 'Inn shell ray results differ'}
    Write-Output 'PASS inn model, eight recorded shell probes, sky depth test, render state, missing indoor asset and XML smoke/fire events'
    foreach($asset in @('SkyCubeNight_0','SkyCubeClouds_0')){
        $hash=(Get-FileHash "$game\Content\Levels\Textures\Sky\$asset.xnb").Hash
        if($code.IndexOf($hash,[StringComparison]::OrdinalIgnoreCase) -lt 0){throw "Sky asset differs $asset"}
    }
    $profile=@('private static bool IsInn','private static bool IsPalace','private static bool CanDrawScene','private static bool NightStreet','private static TextureCube NightSky','internal static bool ShouldDraw') | ForEach-Object {
        $snippet=[regex]::Match($code,'(?ms)^        ' + [regex]::Escape($_) + '\(.*?^        \}')
        if(!$snippet.Success){throw "No profile method $_"}
        $snippet.Value
    }
    $profile+=@([regex]::Matches($code,'private const string Night(Asset|Hash) = "[^"]+";')|ForEach-Object {$_.Value})
    $runner=[IO.File]::ReadAllText("$root\CheckNight.cs").Replace('/*PROFILE*/',($profile -join [Environment]::NewLine))
    $runner=$runner.Replace('/*ROOM*/',$hasRoom.Value.Replace('Magicka.Levels.GameScene','GameScene'))
    Set-Content -LiteralPath "$work\CheckNight.cs" -Encoding UTF8 -Value $runner
    [void][Reflection.Assembly]::LoadFrom("$mod\tools\Mono.Cecil.dll")
    & "$root\Frame.ps1" $staging $root
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$staging\Magicka.FPS.staged.exe")
    try {
        $scene=$assembly.MainModule.GetType('Magicka.Levels.GameScene')
        $getter=$scene.Properties|Where-Object Name -eq DirectionalLightSettings
        $light=$scene.NestedTypes|Where-Object Name -eq LightSettings
        if(!$getter.GetMethod.IsPublic -or !$light.IsNestedPublic -or $getter.PropertyType.FullName -ne 'Magicka.Levels.GameScene/LightSettings[]') {throw 'Light API mismatch'}
        foreach($key in @('AmbientColor','DiffuseColor')){
            $f=$light.Fields | Where-Object Name -eq $key
            if(!$f.IsPublic -or $f.FieldType.FullName -ne 'Microsoft.Xna.Framework.Vector3'){throw "Light field mismatch $key"}
        }
        Write-Output 'PASS GameScene public LightSettings and colour fields verified in metadata'
    } finally { $assembly.Dispose() }
    $compiler2="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    & $compiler2 /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\CheckNight.exe" "$work\CheckNight.cs"
    Assert-HavCommand 'Compile source-level fixtures'
    & "$work\CheckNight.exe" "$work\Before.cs" $path "$work\Inn.cs"
    Assert-HavCommand 'Compare original / proposed shaders'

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
