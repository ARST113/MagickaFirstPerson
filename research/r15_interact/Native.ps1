# Verify original IL only via Cecil. No game methods executed, no changes to assemblies.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$run="$mod\research\r13_run\live-30436"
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
    $source=Get-Content "$mod\src\RuntimeHooks.cs" -Encoding UTF8 -Raw
    Require-Hint ($source.Contains('(usable ? cursor : -cursor)') -and $source.Contains('new Segment(origin, direction * 100f)')) 'Changed target bridge'
    Write-Output 'PASS native trigger ray vs reach, active target identity, localization, Avatar.Interact, item/NPC range, signed cursor'
} finally {$assembly.Dispose()}

$rows=@(Import-Csv "$root\on-interact.tsv" -Delimiter ([char]9))
$points=@($rows|Where-Object {$_.checkpoint -eq '1'})
Require-Hint ($rows.Count -eq 286 -and $points.Count -eq 22) 'Unexpected source inventory'
Require-Hint (@($points|Where-Object {$_.radius -eq '3'}).Count -eq 20) 'Checkpoints radius 3'
Require-Hint (@($points|Where-Object {$_.radius -eq '2.5'}).Count -eq 2) 'Checkpoints radius 2.5'
$target=$rows|Where-Object {$_.scene -eq 'mi_s1' -and $_.locator -eq 'checkpoint1_activate'}
Require-Hint ($target.radius -eq '3' -and $target.kind -eq 'Activate') 'Wrong mine trigger'
$xml=[xml](Get-Content "$game\Content\Levels\Mines\mi_s1.xml" -Encoding UTF8 -Raw)
$trigger=$xml.Scene.OnInteract|Where-Object {$_.locator -eq $target.locator}
Require-Hint ($trigger.triggerCheckpoint.spawnPoint -eq 'cp1_' -and $trigger.disablePoi.id -eq $target.locator) 'Activation did not disable own trigger'
function Test-PointReach([double]$horizontal,[double]$radius){
    return (($horizontal*$horizontal -le .75*.75) -or ($horizontal*$horizontal -le $radius*$radius))
}
foreach($item in $rows){
    $radius=[double]$item.radius
    $reach=[Math]::Max(.75,$radius)
    Require-Hint ((Test-PointReach ($reach-.001) $radius) -and (Test-PointReach $reach $radius) -and !(Test-PointReach ($reach+.001) $radius)) "Inclusive reach $($item.locator)"
}
Write-Output 'PASS 286 locator boundaries (inside, on edge, outside), 20+2 checkpoint radii, mi_s1 XML actions'
foreach($suffix in 'a','b','c','d'){
    $state=Get-Content "$run\mines15z$suffix-state.json" -Raw |ConvertFrom-Json
    $origin=$state.camera.position
    $dir=$state.camera.direction
    $dx=[double]$target.x-$origin.x
    $dz=[double]$target.z-$origin.z
    $dy=[double]$target.y-$origin.y
    $along=[Math]::Max(0.0,[Math]::Min(100.0,$dx*$dir.x+$dy*$dir.y+$dz*$dir.z))
    $rx=$dx-$along*$dir.x
    $ry=$dy-$along*$dir.y
    $rz=$dz-$along*$dir.z
    $ray=[Math]::Sqrt($rx*$rx+$ry*$ry+$rz*$rz)
    $dx=[double]$target.x-$state.player.position.x
    $dz=[double]$target.z-$state.player.position.z
    $distance=[Math]::Sqrt($dx*$dx+$dz*$dz)
    $reach=Test-PointReach $distance 3.0
    Require-Hint ($ray -lt 3 -and $reach -eq ($suffix -eq 'd')) "Unexpected geometric selection in $suffix"
    $left=[Math]::Max(0.0,$distance-3.0)
    Write-Output ([string]::Format($CI,'mines15z{0} xz={1:F4} ray={2:F4} inside={3} toEdge={4:F4} (geometry before disablePoi)',[object[]]@($suffix,$distance,$ray,$reach,$left)))
}
$labels=@()
foreach($dir in Get-ChildItem "$game\Content\Languages" -Directory){
    $loc=Get-Content "$($dir.FullName)\UI.loctable.xml" -Encoding UTF8 -Raw
    $label=[regex]::Match($loc,'(?s)#INTERACT_10</Data>.*?<Data[^>]*>([^<>]*)</Data>').Groups[1].Value
    Require-Hint (![string]::IsNullOrEmpty($label)) "Missing original #INTERACT_10 in $($dir.Name)"
    $labels+=$dir.Name+'='+$label
}
Require-Hint ($labels.Count -eq 8 -and $labels -contains 'rus=Активировать') 'Localized label'
Write-Output ('PASS UI.loctable.xml #INTERACT_10 '+($labels -join ', '))
