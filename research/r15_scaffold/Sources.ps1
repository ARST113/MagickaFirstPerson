# Inspect only the managed metadata. No gameplay assembly is executed.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
[void][System.Reflection.Assembly]::LoadFrom("$mod\tools\cecil\lib\net40\Mono.Cecil.dll")
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$game\Magicka.exe.before_firstperson_v11042")
function Find-ScaffoldOps([string]$owner,[string]$method,[string[]]$required,[string[]]$forbidden=@()){
    $type=$assembly.MainModule.Types|Where-Object {$_.Name -eq $owner}
    $list=@($type.Methods|Where-Object {$_.Name -eq $method -and $_.HasBody})
    if($list.Count -eq 0){throw "Method absent: $owner.$method"}
    $body=($list|ForEach-Object {$_.Body.Instructions}|ForEach-Object {$_.ToString()}) -join '|'
    foreach($name in $required){if(!$body.Contains($name)){throw "$owner.$method missing $name"}}
    foreach($name in $forbidden){if($body.Contains($name)){throw "$owner.$method unexpected $name"}}
    "PASS $owner.$method  "+($required -join ', ')+$(if($forbidden.Count){'  excludes '+($forbidden -join ', ')})
}
try{
    Find-ScaffoldOps 'SpawnPhys' 'Execute' @('::GetLocator(','PhysicsEntity::Initialize(','::set_OnDeath(','::AddEntity(')
    Find-ScaffoldOps 'PhysicsEntityTemplate' 'Read' @('::mMeshVertices','::mMeshIndices','::mBox')
    Find-ScaffoldOps 'PhysicsEntity' 'CorrectWithTemplateBox' @('::get_Box(','BoxInfo::Sides','::set_SideLengths(','Entity::mRadius') @('mMeshVertices')
    Find-ScaffoldOps 'DamageablePhysicsEntity' 'Initialize' @('::get_MaxHitpoints(','::get_Resistances(','::get_CanHaveStatus(')
    Find-ScaffoldOps 'DamageablePhysicsEntity' 'InternalDamage' @('::ApplyResistancesInclusive(','::FeatureDamage(','::mHitPoints','::SpawnGibs(')
    Find-ScaffoldOps 'DamageablePhysicsEntity' 'SpawnGibs' @('::mOnDeath','::ExecuteTrigger(')
    Find-ScaffoldOps 'Blast' 'BlastDamage' @('::GetEntities(','GameScene::SegmentIntersect(','::Damage(')
    Find-ScaffoldOps 'GameScene' 'SegmentIntersect' @('LevelModel::SegmentIntersect(')
    Find-ScaffoldOps 'LevelModel' 'SegmentIntersect' @('AnimatedLevelPart::SegmentIntersect(')
    Find-ScaffoldOps 'RailGunSpell' 'CastWeapon' @('::TotalMagnitude(','::GetEntities(','::ArcIntersect(','::Damage(') @('::SegmentIntersect(')
    Find-ScaffoldOps 'Entity' 'ArcIntersect' @('iHeightDifference','iRange','iAngle') @('::SegmentIntersect(')
    Find-ScaffoldOps 'Spell' 'CalculateDamage' @('::SPELL_DAMAGE_ARCANE','::SPELL_DAMAGE_LIGHTNING','::ScaleAmount(')
    Find-ScaffoldOps 'Spell' 'ScaleAmount' @('::Sqrt(')
    $defines=$assembly.MainModule.Types|Where-Object {$_.FullName -eq 'Magicka.Defines'}
    $ctor=($defines.Methods|Where-Object {$_.Name -eq '.cctor'}).Body.Instructions
    foreach($field in 'SPELL_DAMAGE_ARCANE','SPELL_DAMAGE_LIGHTNING','SPELL_DAMAGE_FIRE'){
        $set=@($ctor|Where-Object {$_.OpCode.Name -eq 'stsfld' -and $_.Operand.Name -eq $field})
        if($set.Count -ne 1){throw "Unverified field $field"}
        "Defines.$field = "+$set[0].Previous.Operand
    }
    ($assembly.MainModule.Types|Where-Object {$_.Name -eq 'AttackProperties'}).Fields|Where-Object {$_.Name -in 'Damage','Knockdown'}|ForEach-Object {"AttackProperties.$($_.Name) = $($_.Constant)"}
}finally{$assembly.Dispose()}
