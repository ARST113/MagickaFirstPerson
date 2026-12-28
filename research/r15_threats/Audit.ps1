# PowerShell 5+, read-only Mono.Cecil inspection. No game code is executed.
$ErrorActionPreference='Stop'
$root=(Resolve-Path $PSScriptRoot).ProviderPath
$mod=(Resolve-Path "$root\..\..").ProviderPath
$game=(Resolve-Path "$mod\..").ProviderPath
[void][System.Reflection.Assembly]::LoadFrom("$mod\tools\cecil\lib\net40\Mono.Cecil.dll")
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$game\Magicka.exe.before_firstperson_v11042")
$types=@{}
$old=[Threading.Thread]::CurrentThread.CurrentCulture
[Threading.Thread]::CurrentThread.CurrentCulture=[Globalization.CultureInfo]::InvariantCulture
$script:passed=0
function Confirm-Observation($ok,[string]$why) {
    if(!$ok){ throw "FAIL $why" }
    $script:passed++
}
function Confirm-Body([string]$id,[hashtable]$tests){
    $class,$method,$argc=$id.Split(' ')
    if($class -notmatch '^Magicka\.'){$class="Magicka.GameLogic.Entities.Bosses.$class"}
    $body=$types[$class].Methods | Where-Object {$_.Name -eq $method -and $_.Parameters.Count -eq [int]$argc} |
          Sort-Object -Descending -Property @{Expression={$_.Body.Instructions.Count}} | Select-Object -First 1
    Confirm-Observation ($null -ne $body) $id
    $cache=@{}
    foreach($ins in $body.Body.Instructions){
        $cache[$ins.Offset.ToString('x')]=($ins.OpCode.Name+' '+$ins.Operand).Trim()
    }
    foreach($entry in $tests.GetEnumerator()){
        $k=$entry.Key
        Confirm-Observation ($cache[$k] -match $entry.Value) "$id IL_$k -> $($cache[$k]) expected $($entry.Value)"
    }
}
try {
    foreach($type in $assembly.MainModule.GetTypes()){$types[$type.FullName]=$type}
    foreach($field in 'Magicka.DamageResult Deflected 256','Magicka.GameLogic.Spells.MagickType Corporealize 22','Magicka.Elements Life 64','Magicka.AttackProperties Damage 1','Magicka.Elements Steam 512','Magicka.Elements Arcane 32','Magicka.Elements Lightning 16','Magicka.Elements Shield 128'){
        $t,$f,$v=$field.Split(' ')
        Confirm-Observation (($types[$t].Fields|Where-Object Name -eq $f).Constant -eq [int]$v) $field
    }
    Confirm-Body 'Death get_MaxHitPoints 0' @{'0'='10000$'}
    Confirm-Body 'Death Damage 5' @{'1'='mDraw';'1b'='mIsFakeAttack';'39'='get_IsEthereal';'45'='AttackProperty';'4a'='ldc.i4.1$';'54'='Element';'59'='64$';'127'='::Abs';'12c'='^sub$';'12d'='mHitPoints';'17a'=' 256'}
    Confirm-Body 'Death/PrepState PositionDeath 2' @{'12'='get_Direction';'1c'='Negate';'21'=' 5$';'26'=' 10$';'63'='GetNearestPosition';'68'=' 7$'}
    Confirm-Body 'Death/MoveState OnUpdate 2' @{'9d'=' 2.5$';'a6'='ChangeState'}
    Confirm-Body 'Death/MoveState OnExit 1' @{'6'='ldc.i4.0';'7'='set_IsEthereal'}
    Confirm-Body 'Death/AttackState OnEnter 1' @{'13'='ldc.i4.2';'1b'='CrossFade';'2b'='SCYTHE_SWING_SOUND';'36'='PlayCue'}
    Confirm-Body 'Death OnScytheCollision 4' @{'62'='mIsHit';'72'='get_AnimationClip';'7d'='ldc.i4.1';'f9'='get_HitPoints';'100'='Damage';'140'='Kill'}
    Confirm-Body 'Death/PreMultiDeathState OnEnter 1' @{'137'='ldc.i4.8';'154'=' 12$';'15e'=' 16$';'1a9'=' 0.2$';'1ae'='Flash::Execute'}
    Confirm-Body 'Death/MultiDeathState OnUpdate 2' @{'eb'='mIsFakeAttack';'3a1'='mIsFakeAttack';'3af'='set_IsEthereal';'3f8'='mIsVisibleMultiDeath';'629'=' 2.5$';'64a'='ldc.i4.2';'652'='CrossFade'}
    Write-Output 'PASS Death, ethereal gate, life, rear entry, scythe, multi attack'
    Confirm-Body 'Fafnir get_MaxHitPoints 0' @{'0'='35000$'}
    Confirm-Body 'Fafnir .ctor 1' @{'80b'='ldc.i4.0';'82c'='mHeadZone';'85d'='ldc.i4.1';'85e'=' 3.2$';'87b'='mBodyZone';'8a9'='ldc.i4.2';'8c9'='mRightHeelZone';'8f7'='ldc.i4.2';'917'='mRightWristZone'}
    Confirm-Body 'Fafnir Damage 5' @{'6'='SleepState';'13'='IntroState';'1b'='BossDamageZone';'2e'='ldarg.1';'2f'='ldc.i4.1';'30'='ceq';'4a'='Damage'}
    Confirm-Body 'Fafnir UpdateBoss 3' @{'53'='mHitPoints';'91'='mConfusedTimer';'ce'='Invert';'9d6'='mSpineBaseIndex';'a02'='mBodyZone';'a0b'='SetOrientation'}
    Confirm-Body 'Fafnir Initialize 1' @{'4d1'=' 10$';'4e8'=' 2$';'54b'=' -3$'}
    Confirm-Body 'Fafnir/ConfuseState OnEnter 1' @{'4a'='mRightEyeOrientation';'66'='mLeftEyeOrientation'}
    Confirm-Body 'Fafnir/ConfuseState OnUpdate 2' @{'c8'='Invert';'df'=' 20$';'e4'='mConfusedTimer'}
    Confirm-Body 'Fafnir/CeilingState OnUpdate 2' @{'13f'=' 0.5$';'15c'='mTarget';'170'=' 50$';'194'=' 6$';'1b9'=' 6$';'1cc'=' -22$';'1ff'='mDebrisModel'}
    Confirm-Body 'Fafnir/EarthQuakeState OnUpdate 2' @{'87'='LEVEL_PARTS';'8c'='FLOOR_GROUPS';'d4'='LAVA_EFFECTS';'fc'='StartEffect';'12c'='SetEarthQuakeThreshold';'1a1'='CameraShake'}
    Confirm-Body 'Fafnir SetEarthQuakeThreshold 0' @{'7'='ldc.i4.5';'a'='mNrOfEarthquakes';'13'=' 0.2$';'25'=' 2$'}
    Write-Output 'PASS Fafnir, body index, confusion, debris, floor animation, lava, quake thresholds'
    Confirm-Body 'Vlad Initialize 1' @{'7'='boss_vlad_swamp';'9f'='set_CannotDieWithoutExplicitKill'}
    Confirm-Body 'Vlad ScriptMessage 1' @{'16'='set_CannotDieWithoutExplicitKill';'21'='Kill'}
    Confirm-Body 'Grimnir2 get_MaxHitPoints 0' @{'0'='35000$'}
    Confirm-Body 'Grimnir2 Damage 5' @{'0'='ldarg.1';'1'='brtrue';'11'='mAssaturHeal';'57'=' 3500$';'60'='mAssaturHeal';'66'=' 3500$';'6b'='mHitPoints'}
    Confirm-Body 'Grimnir2 UpdateBoss 3' @{'ca3'='mAssaturAlpha';'ca9'=' 0.25$';'cb0'=' 1$';'cc0'='mAssaturAlpha';'cef'='ASSATUR_APPEARS_TRIGGER';'cf6'='ExecuteTrigger'}
    Confirm-Body 'Grimnir2 ScriptMessage 1' @{'96'='mCorporeal';'b4'=' 35000$';'b9'='mHitPoints';'d9'='mAssaturHeal';'111'='ASSATUR_HEAL_EFFECT'}
    Confirm-Body 'Grimnir2 Corporealize 0' @{'4e'='mAssaturHeal';'6d'='ASSATUR_TALKS_TRIGGER';'95'='ExecuteTrigger';'ba'='mCorporeal'}
    Confirm-Body 'Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Corporealize Execute 2' @{'3c'=' 30$';'42'='GetEntities';'96'='Grimnir2::Corporealize'}
    Confirm-Body 'Magicka.GameLogic.Spells.SpellManager .ctor 0' @{'527'=' 22$';'534'=' 32$';'53a'=' 512$';'543'=' 16$';'549'=' 128$';'552'=' 32$'}
    Confirm-Body 'Magicka.GameLogic.UI.Message .ctor 1' @{'20'='ldc.i4.1';'21'='mForceOnScreen'}
    Confirm-Body 'Magicka.Graphics.TextBox/RenderData PreRenderUpdate 5' @{'196'='mForceOnScreen';'1b1'=' 0.05$';'1cc'=' 0.05$'}
    Write-Output 'PASS Vlad, Grimnir2, corporealization, native message clamp'
    Confirm-Body 'Assatur get_MaxHitPoints 0' @{'0'='50000$'}
    Confirm-Body 'Assatur Damage 5' @{'31'='CastLife';'39'='ldc.i4.0';'3a'='ChangeState'}
    Confirm-Body 'Assatur/CastLife OnUpdate 2' @{'85'='StartEffect';'ae'=' -1000$';'b3'=' 64$';'b5'='Damage';'c1'=' 0.25$'}
    Confirm-Body 'Assatur/CastShield OnUpdate 2' @{'98'=' 5$';'be'=' 5000$';'c3'='set_HitPoints';'142'=' 15$'}
    Confirm-Body 'Assatur UpdateBoss 3' @{'71'='mHitPoints';'83'='DeathState';'23b'=' 0.2$';'24c'=' 100$';'251'='Damage'}
    Confirm-Body 'Magicka.GameLogic.GameStates.PlayState EndCutscene 1' @{'1'='ldc.i4.1';'2'='set_UIEnabled'}
    Write-Output 'PASS Assatur, shield, life interruption, end cutscene'
    Confirm-Body 'BossFight Update 2' @{'34'='mRunning';'7b'='get_HitPoints';'8f'='get_MaxHitPoints';'dd'='mNormalizedHealth';'10f'='SetNormalizedHealth';'137'='BossHealthBar::Update'}
    Confirm-Body 'Magicka.GameLogic.UI.BossHealthBar Update 2' @{'1e'=' 0.5$';'7d'=' 10$';'c5'='AddRenderableGUIObject'}
    Confirm-Body 'Magicka.GameLogic.UI.BossHealthBar CreateVertices 3' @{'49'=' 32$';'4e'='::Y';'b8'=' 8$';'bd'='::Y'}
    foreach($n in 'BossSpellCasterZone','BossDamageZone','BossCollisionZone'){
        $t=$types["Magicka.GameLogic.Entities.Bosses.$n"]
        do {Confirm-Observation ($t.Name -ne 'Character') "Character-only HUD $n";$t=$types[$t.BaseType.FullName]}while($t)
    }
    foreach($name in 'Death','Fafnir','Grimnir2','Vlad','Assatur'){
        $prefix="Magicka.GameLogic.Entities.Bosses.$name"
        $set=$types.Values|Where-Object {$_.FullName -eq $prefix -or $_.FullName.StartsWith($prefix+'/')}
        $refs=$set.Methods|Where-Object HasBody|ForEach-Object {$_.Body.Instructions.Operand}|Where-Object {
            $_ -is [Mono.Cecil.MethodReference] -and $_.Name -match 'AddRenderableGUIObject|Threat|WarningMarker|Indicator'
        }
        Confirm-Observation (!$refs) "native marker calls $name"
    }
    Write-Output "PASS native health bar, source classes and direct UI calls. $script:passed metadata checks"
} finally {
    [Threading.Thread]::CurrentThread.CurrentCulture=$old
    $assembly.Dispose()
}
