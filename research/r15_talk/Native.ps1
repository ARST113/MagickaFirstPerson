# Verify original IL only via Cecil. No game methods executed, no changes to assemblies.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath

$CI=[Globalization.CultureInfo]::InvariantCulture
function Require-Hint([bool]$ok,[string]$why){if(!$ok){throw $why}}
[void][System.Reflection.Assembly]::LoadFrom("$mod\tools\cecil\lib\net40\Mono.Cecil.dll")
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$game\Magicka.exe.before_firstperson_v11042")
function Read-HintIl([string]$class,[string]$name,[int]$count=-1){
    $type=$assembly.MainModule.Types|Where-Object {$_.Name -eq $class}
    $list=$type.Methods|Where-Object {$_.Name -eq $name -and ($count -lt 0 -or $_.Parameters.Count -eq $count)}
    return (($list|ForEach-Object {$_.Body.Instructions}|ForEach-Object {$_.ToString()}) -join ' ')
}
try{
    $target=Read-HintIl Avatar FindInteractable 1
    $use=Read-HintIl Avatar Interact 0
    $controller=Read-HintIl KeyboardMouseController Update 2
    $rays=Read-HintIl KeyboardMouseController FindInteractable 1
    $entities=Read-HintIl EntityManager GetEntities 4
    $set=Read-HintIl Game SetCursor 2
    Require-Hint ($target -match 'get_Enabled.*get_Position.*Vector3::Y.*get_Locator.*get_Translation.*Vector3::Y.*Vector3::DistanceSquared.*get_Capsule.*get_Radius.*mul.*bgt.un.*ret.*Locator::Radius.*Locator::Radius.*mul.*bgt.un.*ldarg.1.*brfalse.*Vector3::Dot') 'Avatar reach formula'
    Require-Hint ($use -match 'CastState.*ChargeState.*AwaitingInput.*HoldoffInput.*KeyboardMouseController.*ldc.i4.0.*ceq.*Avatar::FindInteractable.*Interactable::Interact') 'Native interaction blockers'
    Require-Hint ($rays -match 'get_Locator.*PointSegmentDistanceSq.*Locator::Radius.*Locator::Radius.*mul.*bgt.un.*get_Threat.*get_InteractType') 'Ray picker'
    Require-Hint ($controller -match 'FindInteractable\(JigLibX.Geometry.Segment&\).*V_33.*Avatar::FindInteractable.*V_35.*Interactable::Highlight.*V_35.*V_33.*ceq.*V_30.*V_22.*INTERACTSTRINGS.*Interactable::get_InteractType.*LanguageManager::GetString.*NotifierButton::Show.*Avatar::Interact.*Game::SetCursor') 'Cursor and caption semantics'
    Require-Hint ($set -match 'stfld Boolean Magicka.Game::mCursorActive|stfld System.Boolean Magicka.Game::mCursorActive') 'Cursor active flag'
    Require-Hint ((Read-HintIl Avatar FindCharacter 1) -match 'ldc.r4 3 .*EntityManager::GetEntities.*Vector3::LengthSquared') 'NPC search'
    Require-Hint ((Read-HintIl Avatar FindPickUp 2) -match 'ldc.r4 2[.,]5.*EntityManager::GetEntities.*get_IsPickable') 'Pickup search'
    Require-Hint ($entities -match 'DistanceSquared.*get_Radius.*add.*mul.*bgt.un') 'Entity radius contribution'
    $source=Get-Content "$mod\research\r13_run\R15j-sources\RuntimeHooks.cs" -Encoding UTF8 -Raw
    Require-Hint ($source.Contains('(usable ? cursor : -cursor)') -and $source.Contains('new Segment(origin, direction * 100f)')) 'Changed target bridge'
    Write-Output 'PASS native trigger ray vs reach, active target identity, localization, Avatar.Interact, item/NPC range, signed cursor'
    Require-Hint ($rays -match 'Interactable::get_Enabled.*Interactable::get_Locator.*PointSegmentDistanceSq.*AudioManager::get_Threat.*get_InteractType.*ldc.i4.8.*bne.un.*ldnull') 'Disabled trigger and threat gates'
    $talk=($assembly.MainModule.Types|Where-Object {$_.Name -eq 'InteractType'}).Fields|Where-Object {$_.Name -eq 'Talk'}
    Require-Hint ($talk.Constant -eq 8) 'Talk enum'
    Require-Hint ((Read-HintIl Action Read 3) -match 'XmlNode::get_Value.*String::ToLowerInvariant.*PropertyInfo::SetValue') 'Action XML case'
    Require-Hint ((Read-HintIl Spawn set_ID 1) -match 'mUniqueName.*GetHashCodeCustom.*mUniqueID') 'Spawn hash'
    Require-Hint ((Read-HintIl Spawn Execute) -match 'mUniqueID.*Character::Initialize') 'Spawn registration'
    Require-Hint ((Read-HintIl Character Initialize 4) -match 'iUniqueID.*Entity::Initialize') 'NPC registration'
    Require-Hint ((Read-HintIl Entity Initialize 1) -match 'mUniqueEntities.*set_Item') 'Unique actor registration'
    Require-Hint ((Read-HintIl Entity GetByID 1) -match 'mUniqueEntities.*TryGetValue') 'Unique actor lookup'
    Require-Hint ((Read-HintIl Character GetOrientation 0) -match 'Body::get_Orientation.*Body::get_Position.*mHeightOffset.*mStaticTransform.*Matrix::Multiply') 'NPC world transform'
    Require-Hint ((Read-HintIl Helper GetHashCodeCustom 1) -match '352654597.*ldc.i4.5.*shl.*27.*shr.*xor.*1566083941') 'Game string ID algorithm'
    Write-Output 'PASS disabled and combat gates, NPC registration, XML case, mesh placement, game string IDs'
} finally {$assembly.Dispose()}

[xml]$level=Get-Content "$game\Content\Levels\Swamp\sw_s1.xml" -Encoding UTF8 -Raw
$npc=$level.SelectSingleNode("//spawn[@type='murray' and @area='spawn_murray']")
$locator=$level.SelectSingleNode("//OnInteract[@locator='poi_murray' and @type='Talk']")
Require-Hint ($npc.id -ceq '#Her_Murray' -and $locator.startDialog.dialog -eq 'murray') 'Swamp XML'
$rows=@(Import-Csv "$root\..\r15_interact\on-interact.tsv" -Delimiter ([char]9))
$target=$rows|Where-Object {$_.scene -eq 'sw_s1' -and $_.locator -eq 'poi_murray'}
Require-Hint ($target.radius -eq '1.25' -and $target.kind -eq 'Talk') 'Unexpected native range'
$changes=Get-Content "$root\Murray.diff" -Raw
Require-Hint ($changes -match 'MurrayDistance' -and $changes -notmatch '\+.*(SetCursor|Interact\(|FindInteractable|RouteUse|CastState|sYaw|sPitch|sAimCursor|IsInAEvent)') 'Scope regression'
Write-Output 'PASS sw_s1 XML, map locator, reach = 1.25 m, isolated patch scope'
