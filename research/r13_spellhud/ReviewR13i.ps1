# R13L. Read-only frame and metadata review. No compiler, game entry point,
# live process, window, network, GPU, texture extraction or input is needed.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$research = (Resolve-Path "$root\..").ProviderPath
$src = (Resolve-Path "$research\..\src").ProviderPath
$run = "$research\r13_run\live-30396"
$script:verified = 0

function Assert-HudEvidence([bool]$ok, [string]$message) {
    if (-not $ok) { throw $message }
    $script:verified++
}
function Get-HudSource([string]$path) {
    return ((Get-Content -LiteralPath $path -Raw -Encoding UTF8) -replace '//[^\r\n]*','' -replace '\s','')
}
function Get-HudMethodText($type, [string]$name) {
    $method = $type.Methods | Where-Object Name -eq $name | Select-Object -First 1
    if ($null -eq $method) { throw "Missing $name" }
    return (($method.Body.Instructions | ForEach-Object { $_.ToString() }) -join ' ')
}

$card = Get-HudSource "$src\ControlCard.cs"
$combat = Get-HudSource "$src\CombatHud.cs"
$queue = Get-HudSource "$root\SpellQueue.inc.cs"
Assert-HudEvidence ($card.Contains($queue)) 'Integrated queue differs from R13i fixture'
Assert-HudEvidence ($queue.Contains('intcenterY=(int)(h*.785f+.5f);')) 'Unexpected queue height'
Assert-HudEvidence ($card.Contains('avatar=help?null:RuntimeHooks.HudAvatar;')) 'F1 must suppress the combat HUD'
Assert-HudEvidence ($card.Contains('if(avatar!=null){CombatHud.Draw(device,sprites,avatar);DrawSpellQueue(device,sprites,avatar);}')) 'Combat/queue integration changed'
Assert-HudEvidence ($combat.Contains('floats=Math.Min(device.Viewport.Width/1120f,device.Viewport.Height/720f);')) 'Combat HUD scale changed'
Assert-HudEvidence ($combat.Contains('Part(batch,s,20,y,220,32,') -and $combat.Contains('y+=35;') -and $combat.Contains('Part(sprites,s,26,y,132,24,') -and $combat.Contains('y+=26;')) 'Combat HUD rectangles changed'
$layout = @'
Magicka.GameLogic.GameStates.PlayState state=avatar.PlayState;
Magicka.GameLogic.Entities.Bosses.BossFight boss=state==null ? null : state.BossFight;
int hpY=18;
if (s>0f && boss!=null && boss.IsRunning && !boss.Dead)
{
    bool houses=state.Level!=null && state.Level.CurrentScene!=null &&
        String.Equals(state.Level.CurrentScene.Name,"hl_s5bf",StringComparison.OrdinalIgnoreCase);
    hpY=Math.Max(hpY,(int)Math.Ceiling((houses ? 100f : 40f)/s));
}
Bar(sprites,s,hpY,avatar.HitPoints,avatar.MaxHitPoints,false);
int y=hpY+35;
'@
Assert-HudEvidence ($combat.Contains(($layout -replace '\s',''))) 'Unknown R13L scene, boss guard or layout'
Assert-HudEvidence ($combat.Contains('t=(int)Math.Round(y*s);') -and $combat.Contains('b=(int)Math.Round((y+h)*s);')) 'Combat rectangle rounding changed'
Write-Output 'Integrated queue matches R13i. R13L uses 100/s for active hl_s5bf and 40/s for other bosses.'

# House texture header measured once using ReadHouseHeader.ps1 (XNA 3.1 x86).
# Pin that exact asset to avoid requiring XNA in a 64-bit shell on subsequent runs.
$xnb=Get-FileHash -Algorithm SHA256 -LiteralPath "$research\..\..\Content\UI\Boss\CountryDefense.xnb"
Assert-HudEvidence ($xnb.Hash -eq 'EED36CBCF7ED4B0CED734B4254445C3D5B8C3CD557B770CB3B9DE82F2A4E3826') 'Check CountryDefense dimensions again'
$house=Get-HudSource "$research\r13_bosses\CountryDefense.cs"
$manager=Get-HudSource "$research\graphics\PolygonHead.RenderManager.decompiled.cs"
Assert-HudEvidence ($manager.Contains('mGUIScale=(float)screenSize.Y*0.0013888889f;')) 'Native GUI scale changed'
foreach ($metric in @('Math.Min(RenderManager.Instance.GUIScale,1f)','Size=newVector2(texture3D.Width,texture3D.Height);',
    'newVector2(Size.X*num,Size.Y*num)','mHouseAnimations=newfloat[5];','floatm=(float)screenSize.X*0.1f;',
    'identity.M11=vector.X;','identity.M22=vector.Y;','identity.M41=m;','identity.M42=32f;','identity.M41+=8f+vector.X;')) {
    Assert-HudEvidence ($house.Contains($metric)) "CountryDefense metric changed $metric"
}
[xml]$village = Get-Content -LiteralPath "$research\..\..\Content\Levels\Highlands\hl_s5BF.xml" -Raw
Assert-HudEvidence ($village.SelectSingleNode('//spawnboss').boss -eq 'countrydefense') 'Wrong village boss'
Write-Output 'CountryDefense 64x64x4, five house quads, X=0.1W, Y=32, gap=8, scale=min(H/720,1).'

# Read archived game metadata with Cecil. Never run this assembly.
[void][System.Reflection.Assembly]::LoadFrom((Resolve-Path "$research\..\tools\Mono.Cecil.dll").ProviderPath)
$archive = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$research\r11_controls\baseline\Magicka.exe")
try {
    $module = $archive.MainModule
    $fight = $module.GetType('Magicka.GameLogic.Entities.Bosses.BossFight')
    $bar = $module.GetType('Magicka.GameLogic.UI.BossHealthBar')
    $act = $module.GetType('Magicka.Levels.Triggers.Actions.ActivateBoss')
    $play = $module.GetType('Magicka.GameLogic.GameStates.PlayState')
    $entity = $module.GetType('Magicka.GameLogic.Entities.Entity')
    Assert-HudEvidence ($fight.IsPublic -and $play.IsPublic) 'Boss types must be public'
    foreach ($pair in @(@($fight,'IsRunning'), @($fight,'Dead'), @($play,'BossFight'), @($entity,'PlayState'))) {
        $getter = $pair[0].Properties | Where-Object Name -eq $pair[1]
        Assert-HudEvidence ($getter.GetMethod.IsPublic) "Missing public getter for $($pair[1])"
    }
    Assert-HudEvidence ((Get-HudMethodText $fight 'get_IsRunning') -match 'mBosses.*get_Count.*ble.*mRunning') 'IsRunning contract changed'
    Assert-HudEvidence ((Get-HudMethodText $fight 'Initialize') -match 'ldc.i4.0 [^:]+: stfld System.Boolean \S+::mRunning') 'Delayed boss must start inactive'
    Assert-HudEvidence ((Get-HudMethodText $act 'Execute').Contains('BossFight::Start()')) 'ActivateBoss did not call Start'
    Assert-HudEvidence ((Get-HudMethodText $fight 'Start') -match 'ldc.i4.1 [^:]+: stfld System.Boolean \S+::mRunning') 'Start did not enable the encounter'
    Assert-HudEvidence ((Get-HudMethodText $fight 'Update') -match 'IBoss::get_Dead.*stfld System.Boolean \S+::mDead.*BossHealthBar::Update') 'Boss update contract changed'
    Assert-HudEvidence ((Get-HudMethodText $fight 'Reset') -match 'ldnull.*PlayState::set_BossFight') 'Boss reset did not detach from play state'
    $vertices = Get-HudMethodText $bar 'CreateVertices'
    foreach ($edge in @(8,32)) {
        Assert-HudEvidence ($vertices -match "ldc.r4 $edge [^:]+: stfld System.Single Microsoft.Xna.Framework.Vector3::Y") "Expected boss Y=$edge"
    }
}
finally { $archive.Dispose() }
$xmlPath = "$research\r7_native_hands\sandbox_assets\Content\Levels\MountainDale\md_s6BF.xml"
[xml]$scene = Get-Content -LiteralPath $xmlPath -Raw -Encoding UTF8
$spawn = $scene.SelectSingleNode('//spawnboss')
Assert-HudEvidence ($spawn.boss -eq 'jormungandr' -and $spawn.delayed -eq 'true' -and $spawn.generic -eq 'false' -and $spawn.healthBarWidth -eq '0.8') 'Unexpected boss setup'
Assert-HudEvidence ($null -ne $scene.SelectSingleNode('//activateBoss') -and $null -ne $scene.SelectSingleNode('//bossdead')) 'Missing activation or completion'
Write-Output 'Static metadata verified: delayed Jormungandr, ActivateBoss -> Start, running + live guard, reset, Y 8..32.'

# These recorded PNGs are thumbnails of the actual 1280x720 backbuffer.
# Fixed sample points and color ranges apply to these captures only.
$expect = [ordered]@{
    guardI='Lightning,Lightning,Arcane,Fire,Fire'
    hudCombo='Lightning,Arcane,Fire'
    hudUse=''; hudWater='Water'; hudIce='Ice'; hudSteam='Steam'
    hudCold='Water'; hudWet=''; hudDry=''; hudCancel=''; healthHelp=''; healthClosed=''
}
$rgb = @{
    Lightning=@(178,83,211); Arcane=@(184,72,77); Fire=@(221,151,50)
    Water=@(22,104,208); Ice=@(100,207,226); Steam=@(130,130,130)
}
foreach ($name in $expect.Keys) {
    $frame = Get-Content -LiteralPath "$run\$name-state.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    $elements = @($frame.player.spell_queue | Select-Object -ExpandProperty element)
    Assert-HudEvidence (($elements -join ',') -eq $expect[$name]) "$name spell state changed"
    Assert-HudEvidence ($frame.render.device.viewport_width -eq 1280 -and $frame.render.device.viewport_height -eq 720) "$name unexpected backbuffer"
    $bitmap = [System.Drawing.Bitmap]::new("$run\$name.png")
    try {
        Assert-HudEvidence ($bitmap.Width -eq 800 -and $bitmap.Height -eq 450) "$name unexpected thumbnail"
        $health = $bitmap.GetPixel(36,20)
        $shield = $bitmap.GetPixel(37,42)
        $hasHP = ($health.R -gt 160 -and $health.G -lt 65 -and $health.B -lt 65)
        $hasShield = ($shield.R -gt 145 -and $shield.G -gt 105 -and $shield.B -lt 85)
        Assert-HudEvidence ($hasHP -eq ($name -ne 'healthHelp')) "$name HP visibility"
        Assert-HudEvidence ($hasShield -eq [bool]$frame.player.is_self_shielded) "$name shield visibility"
        if ($name -eq 'hudWet') {
            Assert-HudEvidence ($frame.player.current_status_effect -eq 'Wet' -and $shield.R -eq 33 -and $shield.G -eq 27) 'Wet status label missing'
        }
        if ($name -eq 'healthClosed') {
            Assert-HudEvidence ($bitmap.GetPixel(315,380).R -lt 10 -and $bitmap.GetPixel(315,377).R -gt 18) 'Fairy panel boundary changed'
        }
        # The test captures use odd queue lengths. Inspect each disc interior
        # and the contrast of its wider rim. Do not retain or export pixels.
        foreach ($slot in 0..4) {
            $x = 346 + 27*$slot
            $q = $slot - (5-$elements.Count)/2
            $red=$green=$blue=$pixels=0
            $light=$square=$all=0
            foreach ($dx in -11..11) {
                foreach ($dy in -11..11) {
                    $radius = $dx*$dx + $dy*$dy
                    if ($radius -gt 121) { continue }
                    $c = $bitmap.GetPixel($x+$dx,353+$dy)
                    $v = ($c.R+$c.G+$c.B)/3
                    $light+=$v
                    $square+=$v*$v
                    $all++
                    if ($radius -le 64) { $red+=$c.R; $green+=$c.G; $blue+=$c.B; $pixels++ }
                }
            }
            $contrast=[Math]::Sqrt($square/$all - ($light/$all)*($light/$all))
            if ($q -ge 0 -and $q -lt $elements.Count) {
                $target=$rgb[$elements[[int]$q]]
                Assert-HudEvidence ($contrast -gt 40 -and [Math]::Abs($red/$pixels-$target[0]) -le 6 -and [Math]::Abs($green/$pixels-$target[1]) -le 6 -and [Math]::Abs($blue/$pixels-$target[2]) -le 6) "$name wrong or obscured icon in slot $slot"
            } elseif ($name -ne 'healthHelp') {
                Assert-HudEvidence ($contrast -lt 12) "$name unexpected element in unused slot $slot"
            }
        }
        Write-Output ("{0}: HP={1}, shield={2}, status={3}, icons={4}" -f $name, $hasHP, $hasShield, $frame.player.current_status_effect, $elements.Count)
    }
    finally { $bitmap.Dispose() }
}
foreach ($name in @('lakeI','lakeI2','lakeI3','lakeI4','lakeI5','lakeI6','lakeMidI','lakeI7','lakeWin')) {
    $bitmap = [System.Drawing.Bitmap]::new("$run\$name.png")
    try {
        $c = $bitmap.GetPixel(170,10)
        $redBar = $c.R -gt 200 -and $c.G -lt 20 -and $c.B -lt 20
        Assert-HudEvidence ($redBar -eq ($name -notin @('lakeI','lakeI2','lakeWin'))) "$name boss strip visibility"
        if ($name -eq 'lakeMidI') {
            $oldHP = $bitmap.GetPixel(36,20)
            Assert-HudEvidence ($oldHP.R -gt 160 -and $oldHP.G -lt 65) 'Missing baseline HP'
        }
    }
    finally { $bitmap.Dispose() }
}
Write-Output 'Observed native strip absent during lakeI/lakeI2, present in six boss combat captures, absent in lakeWin.'

# Control pair. The R13k defeat capture exposes all five glyphs. In active
# combat HP covers the first two, while slots 3..5 match the reference.
$liveK="$research\r13_run\live-18296"
foreach ($name in @('villageBossFightK2','villageDefK20')) {
    $playing=$name -eq 'villageDefK20'
    $frame=Get-Content -LiteralPath "$liveK\$name-state.json" -Raw -Encoding utf8 | ConvertFrom-Json
    Assert-HudEvidence ($frame.scene.scene_name -eq 'hl_s5bf' -and [bool]$frame.player.dead -ne $playing) "$name encounter"
    Assert-HudEvidence ($frame.render.device.viewport_width -eq 1280 -and $frame.render.device.viewport_height -eq 720) "$name backbuffer"
    $bitmap=[System.Drawing.Bitmap]::new("$liveK\$name.png")
    try {
        Assert-HudEvidence ($bitmap.Width -eq 800 -and $bitmap.Height -eq 450) "$name thumbnail"
        foreach ($slot in 0..4) {
            $x=99+45*$slot
            $roof=$bitmap.GetPixel($x,39)
            $wall=$bitmap.GetPixel($x,42)
            if ($playing -and $slot -lt 2) {
                Assert-HudEvidence ($roof.R -gt 85 -and $roof.G -lt 30 -and $roof.B -lt 35) "$name HP must cover roof $slot"
                Assert-HudEvidence ($wall.R -eq 118 -and $wall.G -eq 95 -and $wall.B -eq 60) "$name rim must cover wall $slot"
            } else {
                Assert-HudEvidence ($roof.R -eq 73 -and $roof.G -eq 62 -and $roof.B -eq 53) "$name roof $slot"
                Assert-HudEvidence ($wall.R -eq 69 -and $wall.G -eq 57 -and $wall.B -eq 48) "$name wall $slot"
            }
        }
    }
    finally { $bitmap.Dispose() }
}
Write-Output 'R13k captures: five house samples visible on defeat; HP obscures first two in active combat.'

# Replay R13L in physical viewport pixels. Match the single-precision
# multiplication followed by Math.Round(double) in CombatHud.Part.
function Get-CombatEdge([double]$units, [single]$factor) {
    return [Math]::Round([double][single]($units * $factor))
}
$dimensions = @(@(640,480),@(800,450),@(1024,768),@(1280,720),@(1366,768),@(1920,1080),@(2560,1440),@(3440,1440),@(3840,2160))
foreach ($wh in $dimensions) {
    $w=$wh[0]; $h=$wh[1]
    $scale=[single][Math]::Min($w/1120.0,$h/720.0)
    $baseY=Get-CombatEdge 18 $scale
    $centerY=[Math]::Floor($h*.785+.5)
    $side=[Math]::Floor([Math]::Min($w*.039,$h*.056)+.5)
    $step=$side+[Math]::Max(1.0,[Math]::Floor(($side+6)/12.0))
    $edge=0
    foreach ($pulse in @(0,.08)) {
        $size=$side+[Math]::Floor($side*$pulse+.5)
        $top=$centerY-[Math]::Floor($size/2)
        $edge=$top+$size
        Assert-HudEvidence ($edge -lt $h*.84) "$w x $h queue enters measured Fairy zone"
        Assert-HudEvidence ($top -gt $h*.6) "$w x $h queue near G prompt or reticle"
        Assert-HudEvidence ($size -le $step) "$w x $h adjacent pulsed icons overlap"
        foreach ($slots in 1..5) {
            $left=[Math]::Floor(($w-($slots-1)*$step-$size)/2)
            $right=$left+($slots-1)*$step+$size
            Assert-HudEvidence ([Math]::Abs($left+$right-$w) -le 1 -and $left -gt .25*$w) "$w x $h queue center or element-wheel clearance"
        }
    }
    $houseSize=64.0*[Math]::Min(1.0,[double][single]($h*[single]0.0013888889))
    $houseBottom=[Math]::Ceiling(32.0+$houseSize)
    $hpX0=Get-CombatEdge 20 $scale
    $hpX1=Get-CombatEdge 240 $scale
    $oldY=[Math]::Max(18.0,[Math]::Ceiling([double][single](40.0/$scale)))
    $oldTop=Get-CombatEdge $oldY $scale
    $oldEnd=Get-CombatEdge ($oldY+32) $scale
    $overlap=0
    foreach ($case in @('noPlayState','noFight','waiting','empty','dead','running','villageWaiting','villageDead','villageRunning')) {
        $haveBoss=$case -notin @('noPlayState','noFight')
        $running=$case -in @('running','dead','villageRunning','villageDead')
        $dead=$case -in @('dead','villageDead')
        $hpY=18
        if ($scale -gt 0 -and $haveBoss -and $running -and -not $dead) {
            $clearance=if ($case -like 'village*') {100.0} else {40.0}
            $hpY=[Math]::Max(18.0,[Math]::Ceiling([double][single]($clearance/$scale)))
        }
        $screenY=Get-CombatEdge $hpY $scale
        if ($case -eq 'villageRunning') {
            Assert-HudEvidence ($screenY -ge 100 -and $screenY-$houseBottom -ge 4) "$w x $h houses overlap HP"
            foreach ($slot in 0..4) {
                $iconX=[single]($w*[single]0.1)+$slot*($houseSize+8)
                $iconEnd=$iconX+$houseSize
                $horizontal=$hpX1 -gt $iconX -and $hpX0 -lt $iconEnd
                Assert-HudEvidence ($iconEnd -le $w -and $iconX -ge 0) "$w x $h house $slot clipped"
                Assert-HudEvidence (-not $horizontal -or $screenY -ge $houseBottom) "$w x $h house $slot obscured"
                if ($horizontal -and $oldTop -lt $houseBottom -and $oldEnd -gt 32) { $overlap++ }
            }
            if ($w -eq 1280) {
                Assert-HudEvidence ($overlap -eq 2 -and $screenY -eq 100 -and $houseBottom -eq 96) "Capture regression control overlap=$overlap screenY=$screenY houseBottom=$houseBottom oldTop=$oldTop oldEnd=$oldEnd X0=$hpX0 X1=$hpX1"
            }
        } elseif ($case -eq 'running') {
            Assert-HudEvidence ($screenY -eq $oldTop -and $screenY -ge 40 -and $screenY -ge $baseY) "$w x $h boss strip overlaps HP"
        } else {
            Assert-HudEvidence ($screenY -eq $baseY) "$w x $h inactive encounter shifted HP"
        }
        $hpEnd=Get-CombatEdge ($hpY+32) $scale
        $nextRow=Get-CombatEdge ($hpY+35) $scale
        Assert-HudEvidence ($hpEnd -le $nextRow) "$w x $h HP overlaps shield"
        foreach ($shieldHeight in @(0,35)) {
            $y=$hpY+35+$shieldHeight
            $last=if ($shieldHeight) {Get-CombatEdge ($hpY+35+32) $scale} else {$hpEnd}
            foreach ($flag in 0..7) {
                $start=Get-CombatEdge ($y+$flag*26) $scale
                Assert-HudEvidence ($start -ge $last) "$w x $h status overlap"
                $last=Get-CombatEdge ($y+$flag*26+24) $scale
            }
            Assert-HudEvidence ($last -lt $top -and [Math]::Round(240*$scale) -lt $left) "$w x $h queue/combat conflict"
        }
    }
    Write-Output ("{0}x{1} regular={2} boss={3} housesBottom={4} villageHP={5} gap={6}px R13kCovered={7} queueEnd={8}" -f $w,$h,$baseY,$oldTop,$houseBottom,$screenY,($screenY-$houseBottom),$overlap,$edge)
}
# Thumbnail from a real 1280x720 backbuffer, scaled down to 800x450.
$preview=450/720.0
$oldOverlap=([Math]::Min(32,18+32)-[Math]::Max(8,18))*$preview
$gap=(40-32)*$preview
Assert-HudEvidence ($oldOverlap -gt 8 -and $gap -eq 5) 'Regression control failed on lakeMidI'
Assert-HudEvidence ((.91*450) -gt 380 -and (.91*450) -lt 423) 'Former queue Y should hit the Fairy panel'
Write-Output ("lakeMidI before: {0}px vertical collision. Predicted after: {1}px gap in thumbnail (8px in game)." -f $oldOverlap,$gap)
Write-Output ("PASS - {0} static, capture and layout assertions. No build or game launch." -f $script:verified)
