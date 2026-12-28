# Record actual render call sites from R13L. No game code is executed.
param([string]$Staging, [string]$OutDir)
$ErrorActionPreference='Stop'
function Test-HavOrder($method,[string[]]$expected) {
    $calls=@($method.Body.Instructions | Where-Object {$_.OpCode.Name -in 'call','callvirt'})
    $last=-1
    foreach($wanted in $expected) {
        $site=$calls | Where-Object {$_.Offset -gt $last -and ($_.Operand.DeclaringType.Name+'::'+$_.Operand.Name) -eq $wanted} | Select-Object -First 1
        if (!$site) { throw "Missing or out-of-order $wanted in $method" }
        $last=$site.Offset
        [pscustomobject]@{caller=$method.DeclaringType.FullName+'::'+$method.Name; il='IL_{0:X4}' -f $site.Offset; target=$wanted}
    }
}
$g=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$Staging\Magicka.FPS.staged.exe")
$p=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$Staging\PolygonHead.FPS.staged.dll")
try {
    $gd=$g.MainModule.GetType('Magicka.Game').Methods|Where-Object Name -eq Draw
    $rs=$p.MainModule.GetType('PolygonHead.RenderManager').Methods|Where-Object {$_.Name -eq 'RenderScene' -and $_.Body.Instructions.Count -gt 100}
    $scene=$p.MainModule.GetType('PolygonHead.Scene')
    $draw=$scene.Methods|Where-Object Name -eq Draw
    $add=$scene.Methods|Where-Object Name -eq DrawAdditive
    $sites=@(
        Test-HavOrder $gd @('RuntimeHooks::BeforeSceneRender','RenderManager::RenderScene')
        Test-HavOrder $rs @('Scene::DrawDepth','Scene::Draw','Scene::DrawProjection','RuntimeHooks::ClearLightBuffer','Scene::DrawLights','RenderManager::PostProcess','SkyMapEffect::set_Color','RenderManager::PostProcess','Scene::DrawAdditive','ParticleSystem::Draw','Scene::DrawPost','RuntimeHooks::DrawViewmodel','Scene::DrawGui','RenderManager::Bloom')
        Test-HavOrder $draw @('RuntimeHooks::BeginOpaque','IRenderableObject::Draw')
        Test-HavOrder $add @('SkyBackground::Draw','IRenderableAdditiveObject::Draw')
    )
    if ($sites[-2].il -ne 'IL_0002') {throw 'Unexpected entry to DrawAdditive'}
    $interactive=$g.MainModule.GetType('Magicka.Levels.Triggers.Interactable').Methods|Where-Object Name -eq Highlight
    $part=$g.MainModule.GetType('Magicka.Levels.AnimatedLevelPart')
    $update=$part.Methods|Where-Object Name -eq Update
    $hd=($part.NestedTypes|Where-Object Name -eq HighlightRenderData).Methods|Where-Object Name -eq Draw
    $highlight=@(
        Test-HavOrder $interactive @('LevelModel::GetAnimatedLevelPart','AnimatedLevelPart::Highlight')
        Test-HavOrder $update @('Scene::AddRenderableAdditiveObject','Scene::AddRenderableAdditiveObject')
        Test-HavOrder $hd @('RenderDeferredEffect::set_DiffuseColor0','RenderDeferredEffect::set_FresnelPower','GraphicsDevice::DrawIndexedPrimitives')
    )
    $constants=@($hd.Body.Instructions|Where-Object {$_.OpCode.Name -eq 'ldc.r4' -and $_.Operand -eq 1})
    if($constants.Count -lt 2){throw 'Highlight strength differs'}
    $highlight|Export-Csv "$OutDir\interaction.tsv" -NoTypeInformation -Encoding UTF8 -Delimiter ([char]9)
    Write-Output 'PASS R13L animated interaction highlighting, additive white pass with Fresnel'
    $sites|Export-Csv "$OutDir\order.tsv" -NoTypeInformation -Encoding UTF8 -Delimiter ([char]9)
    Write-Output 'PASS R13L metadata, room before scene, depth and lights before sky, additive draws, particles and GUI after'
}
finally {
    $g.Dispose()
    $p.Dispose()
}
$integrated=Join-Path (Split-Path -Parent $Staging) 'R13m'
if(Test-Path "$integrated\MagickaFirstPerson.dll"){
    foreach($file in @('Magicka.FPS.staged.exe','PolygonHead.FPS.staged.dll')){
        if((Get-FileHash "$Staging\$file").Hash -ne (Get-FileHash "$integrated\$file").Hash){throw "Frame order requires fresh check $file"}
    }
    $release=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$integrated\MagickaFirstPerson.dll")
    try{
        $sky=$release.MainModule.GetType('MagickaFirstPerson.SkyBackground')
        $room=$release.MainModule.GetType('MagickaFirstPerson.LevelGeometryOverlay')
        $hooks=$release.MainModule.GetType('MagickaFirstPerson.RuntimeHooks')
        $castle=$release.MainModule.GetType('MagickaFirstPerson.CastleDungeon')
        $calls=@(
            Test-HavOrder ($hooks.Methods|Where-Object Name -eq BeforeSceneRender) @('LevelGeometryOverlay::BeforeRender')
            Test-HavOrder ($room.Methods|Where-Object Name -eq BeforeRender) @('CastleDungeon::Queue')
            Test-HavOrder ($castle.Methods|Where-Object Name -eq '.ctor') @('CastleDungeon::InnShell')
            Test-HavOrder ($sky.Methods|Where-Object Name -eq Draw) @('SkyBackground::CanDrawScene')
            Test-HavOrder ($sky.Methods|Where-Object Name -eq CanDrawScene) @('SkyBackground::IsInn','LevelGeometryOverlay::HasRoom')
            Test-HavOrder ($sky.Methods|Where-Object Name -eq NightSky) @('SkyBackground::NightStreet','SkyBackground::IsInn')
        )
        $calls|Export-Csv "$OutDir\R13m.tsv" -NoTypeInformation -Encoding UTF8 -Delimiter ([char]9)
        Write-Output 'PASS R13m staged game and PolygonHead identical to R13L, new sky calls and room gate present in MagickaFirstPerson metadata'
    }finally{$release.Dispose()}
}
$integrated=Join-Path (Split-Path -Parent $Staging) 'R13n'
if(Test-Path "$integrated\MagickaFirstPerson.dll"){
    $file='PolygonHead.FPS.staged.dll'
    if((Get-FileHash "$Staging\$file").Hash -ne (Get-FileHash "$integrated\$file").Hash){throw 'R13n engine differs'}
    $release=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$integrated\MagickaFirstPerson.dll")
    $gameN=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$integrated\Magicka.FPS.staged.exe")
    try{
        $sky=$release.MainModule.GetType('MagickaFirstPerson.SkyBackground')
        $room=$release.MainModule.GetType('MagickaFirstPerson.LevelGeometryOverlay')
        $hooks=$release.MainModule.GetType('MagickaFirstPerson.RuntimeHooks')
        $castle=$release.MainModule.GetType('MagickaFirstPerson.CastleDungeon')
        $calls=@(
            Test-HavOrder ($gameN.MainModule.GetType('Magicka.Game').Methods|Where-Object Name -eq Draw) @('RuntimeHooks::BeforeSceneRender','RenderManager::RenderScene')
            Test-HavOrder ($hooks.Methods|Where-Object Name -eq BeforeSceneRender) @('LevelGeometryOverlay::BeforeRender')
            Test-HavOrder ($room.Methods|Where-Object Name -eq BeforeRender) @('CastleDungeon::Queue')
            Test-HavOrder ($castle.Methods|Where-Object Name -eq '.ctor') @('CastleDungeon::PalaceShell')
            Test-HavOrder ($sky.Methods|Where-Object Name -eq Draw) @('SkyBackground::CanDrawScene')
            Test-HavOrder ($sky.Methods|Where-Object Name -eq CanDrawScene) @('SkyBackground::IsInn','SkyBackground::IsPalace','LevelGeometryOverlay::HasRoom')
            Test-HavOrder ($sky.Methods|Where-Object Name -eq NightSky) @('SkyBackground::NightStreet','SkyBackground::IsInn','SkyBackground::IsPalace')
            Test-HavOrder ($sky.Methods|Where-Object Name -eq '.ctor') @('SkyBackground::IsPalace')
        )
        $calls|Export-Csv "$OutDir\R13n.tsv" -NoTypeInformation -Encoding UTF8 -Delimiter ([char]9)
        Write-Output 'PASS R13n staged game order, identical PolygonHead, palace shell and gated window selection'
    }finally{$release.Dispose();$gameN.Dispose()}
}
