# Static checks for the installed build. No reads from any save slot.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
[void][System.Reflection.Assembly]::LoadFrom("$root\FirstPersonMod\tools\cecil\lib\net40\Mono.Cecil.dll")
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$root\Magicka.exe.before_firstperson_v11042")
$types=@{}
foreach($t in $assembly.MainModule.GetTypes()) { $types[$t.FullName]=$t }
$gs='Magicka.Levels.GameScene'
$tr='Magicka.Levels.Triggers'
$play='Magicka.GameLogic.GameStates.PlayState'
$entities='Magicka.GameLogic.Entities'
$level='Magicka.Levels.Level'
function Confirm-Sequence([string]$type,[string]$method,[string[]]$fragments){
    $matchesList=@($types[$type].Methods | Where-Object {$_.Name -ceq $method -and $_.HasBody})
    foreach($md in $matchesList) {
        $j=0; $where=@()
        foreach($il in $md.Body.Instructions) {
            if ($il.ToString().Contains($fragments[$j])) {
                $where+=('{0:X4} {1}'-f $il.Offset,$fragments[$j])
                $j++
                if($j -eq $fragments.Count) {
                    Write-Output ("PASS $type.$method  "+($where -join ' > '))
                    return
                }
            }
        }
    }
    throw "Not confirmed $type.$method  $fragments"
}
try {
    Confirm-Sequence "$tr.Trigger" 'Update' @('::mAutoRun','Trigger::Execute','Action::Update')
    Confirm-Sequence "$tr.Trigger" 'Execute' @('::mHasTriggered','::mRepeat','Condition::IsMet','stfld System.Boolean Magicka.Levels.Triggers.Trigger::mHasTriggered','Action::OnTrigger')
    Confirm-Sequence "$tr.Actions.Action" 'Update' @('stfld System.Int32 Magicka.Levels.Triggers.Actions.Action::mQueue','Action::Execute','GameScene::ActionExecute')
    Confirm-Sequence "$tr.Actions.TriggerCheckpoint" 'Execute' @('::mIgnoreList','::mSaveToDisk','PlayState::UpdateCheckPoint')
    Confirm-Sequence $play 'UpdateCheckPoint' @('PlayState/State::UpdateState','::mLevelHash','::mDialogHash','PlayState/State::Write','SaveData::set_Checkpoint')
    Confirm-Sequence "$play/State" 'UpdateState' @('::mIgnoredTriggers','Level/State::UpdateState')
    Confirm-Sequence "$level/State" 'UpdateState' @('Level/State::mCounters','Level::mCounters','::get_Key','::get_Value','::set_Item','GameScene/State::UpdateState')
    Confirm-Sequence "$level/State" 'Write' @('Level/State::mCounters','::get_Key','BinaryWriter::Write','::get_Value','BinaryWriter::Write','GameScene/State::Write')
    Confirm-Sequence "$level/State" 'Read' @('Level/State::mCounters','::Clear','::ReadInt32','::ReadInt32','::ReadInt32','::set_Item','GameScene/State::Read')
    Confirm-Sequence $play 'ReloadFromCheckpoint' @('::mLevelHash','Helper::ArrayEquals','::mDialogHash','Helper::ArrayEquals','::AddLoadTask','::Restart')
    Confirm-Sequence $play '<RestartAtCheckPoint>b__0_0' @('::mCheckpointState','PlayState::ApplyState')
    Confirm-Sequence "$play/State" 'ApplyState' @('BossFight::Reset','EntityManager::Clear','AudioManager::PlayMusic','Level/State::ApplyState')
    Confirm-Sequence "$level/State" 'ApplyState' @('GameScene/State::ApplyState','GameScene::Initialize','GameScene::RunStartupActions','Level::mCounters','::Clear','Level/State::mCounters','::get_Key','::get_Value','::set_Item')
    Confirm-Sequence "$gs/State" 'ApplyState' @('::Contains','Trigger/State::ResetState','Trigger/State::ApplyState','GameScene::mStartupActions')
    Confirm-Sequence "$tr.Trigger/State" 'UpdateState' @('Trigger::mHasTriggered','Trigger/State::mHasTriggered','Action/State::.ctor')
    Confirm-Sequence "$tr.Trigger/State" 'ApplyState' @('Trigger/State::mHasTriggered','Trigger::mHasTriggered','Action/State::AssignToAction')
    Confirm-Sequence "$tr.Trigger/State" 'Write' @('Trigger/State::mHasTriggered','BinaryWriter::Write(System.Boolean)')
    Confirm-Sequence "$tr.Trigger/State" 'Read' @('::ReadBoolean','Trigger/State::mHasTriggered')
    Confirm-Sequence $gs 'RunStartupActions' @('::mStartupActions','Action::QuickExecute')
    Confirm-Sequence "$tr.Actions.SpawnBoss" 'QuickExecute' @('Action::Execute')
    Confirm-Sequence "$tr.Actions.SpawnBoss" 'Execute' @('BossFight::Initialize','BossFight::Start')
    foreach ($name in 'Counter','TriggerCheckpoint','SpawnGenericBoss') {
        $md=$types["$tr.Actions.$name"].Methods | Where-Object {$_.Name -eq 'QuickExecute'}
        if ($md.Body.Instructions.Count -ne 1 -or $md.Body.Instructions[0].OpCode.Name -ne 'ret') {throw "$name.QuickExecute expected empty"}
        Write-Output "PASS $name.QuickExecute empty"
    }
    Confirm-Sequence "$tr.Conditions.Present" 'InternalMet' @('GameScene::GetTriggerArea','TriggerArea::GetCount','::mIgnoreInvisibility','::mCompareMethod')
    Confirm-Sequence $gs 'Update' @('::mTriggers','Trigger::Update','GameScene::ClearTriggerAreas')
    Confirm-Sequence $gs 'ClearTriggerAreas' @('TriggerArea::Reset','AnyTriggerArea::Count')
    Confirm-Sequence "$tr.AnyTriggerArea" 'Count' @('::get_Entities','Avatar::get_IgnoreTriggers','Entity::get_Dead','CharacterTemplate::get_Undying','::mTypeCount','Character::get_Type','::set_Item')
    Confirm-Sequence "$tr.TriggerArea" 'AddEntity' @('Avatar::get_IgnoreTriggers','Entity::get_Dead','CharacterTemplate::get_Undying','::mTypeCount','Character::get_Type','::set_Item')
    Confirm-Sequence "$entities.Bosses.BossFight" 'Update' @('IBoss::get_Dead','IBoss::get_HitPoints','Math::Max','::mDead','::set_Destroy','::OnBossFightEnded')
    Confirm-Sequence "$entities.Character" 'get_Dead' @('::mCannotDieWithoutExplicitKill','::mDead','and')
    Confirm-Sequence "$entities.Character" 'Die' @('::mOnDeathTrigger','stfld System.Boolean Magicka.GameLogic.Entities.Character::mDead')
    Confirm-Sequence $play 'Initialize' @('::mCheckpointStream','::mLevelHash','Helper::ArrayEquals','::mDialogHash','Helper::ArrayEquals','PlayState/State::Read','PlayState::ApplyState')
    Confirm-Sequence "$entities.CharacterStates.BaseState" 'UpdateBloatDeath' @('::get_HitPoints','::get_CannotDieWithoutExplicitKill','DeadState::get_Instance')
    Confirm-Sequence "$entities.CharacterStates.DeadState" 'Update' @('AnimationController::get_HasFinished','Entity::get_Dead','Character::Die')
    Confirm-Sequence "$entities.Character" 'OverKill' @('stfld System.Boolean Magicka.GameLogic.Entities.Character::mDead','stfld System.Boolean Magicka.GameLogic.Entities.Character::mOverkilled')
    Confirm-Sequence "$entities.Character" 'Update' @('Character::mLastDraw','Character::mForceAnimationUpdate','::get_IsInvisibile','Character::UpdateAnimationController')
    Confirm-Sequence "$entities.Character" 'UpdateAnimationController' @('AnimationController::Update')
    $animations=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$root\XNAnimation.dll")
    try {
        $type=$animations.MainModule.GetType('XNAnimation.Controllers.AnimationController')
        $types[$type.FullName]=$type
        Confirm-Sequence $type.FullName 'Update' @('::isPlaying','::UpdateAnimationTime','ldarg.3','::UpdateChannelPoses','ldarg.3','::UpdateAbsoluteBoneTransforms')
    } finally {$animations.Dispose()}
} finally {$assembly.Dispose()}
