param(
    [string]$GameRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
)

$ErrorActionPreference = 'Stop'
$cecil = Join-Path $GameRoot 'FirstPersonMod\tools\cecil\lib\net40\Mono.Cecil.dll'
Add-Type -Path $cecil
$assemblyPath = Join-Path $GameRoot 'Magicka.exe'
$module = [Mono.Cecil.ModuleDefinition]::ReadModule($assemblyPath)

$allTypes = New-Object 'System.Collections.Generic.List[object]'
function Add-TypeTree($type) {
    [void]$allTypes.Add($type)
    foreach ($nested in $type.NestedTypes) { Add-TypeTree $nested }
}
foreach ($type in $module.Types) { Add-TypeTree $type }

$types = $allTypes | Where-Object {
    $_.FullName -match '^Magicka\.GameLogic\.(Controls|Spells|Player$|Entities\.(Avatar|Character$|CharacterStates\.(MoveState|JumpState|CastState|IdleState|DashState)|Abilities\.Jump$|MoveAbilities\.Jump$)|GameStates\.PlayState$)' -or
    $_.FullName -match '^Magicka\.(Graphics\.MagickCamera|Physics\.CharacterBody)$' -or
    $_.FullName -match '^Magicka\.(KeyboardBindings|ControllerDirection|Elements)$'
}

$targetFile = Join-Path $PSScriptRoot 'signatures.txt'
$sb = [System.Text.StringBuilder]::new()
foreach ($type in $types) {
    [void]$sb.AppendLine(('## {0} : {1}' -f $type.FullName,$type.BaseType.FullName))
    foreach ($field in $type.Fields) { [void]$sb.AppendLine((' FIELD {0} {1}' -f $field.FieldType.FullName,$field.Name)) }
    foreach ($method in $type.Methods) { [void]$sb.AppendLine((' METHOD {0} [{1}]' -f $method.FullName,$method.Attributes)) }
}
[System.IO.File]::WriteAllText($targetFile,$sb.ToString(),[System.Text.Encoding]::UTF8)

$focus = @{
    'Magicka.GameLogic.Controls.KeyboardMouseController' = @('Update','LoadDefaults','GetDirection','SetKey','GetMousePick','FindCharacter','OnKeyDown','OnKeyUp','IsDown','IsPressed')
    'Magicka.GameLogic.Controls.ControlManager' = @('HandleInput','LockPlayerInput')
    'Magicka.GameLogic.Controls.Controller' = @('GetDirection','Update')
    'Magicka.GameLogic.Controls.XInputController' = @('Update')
    'Magicka.GameLogic.Entities.Avatar' = @('Update','UpdateMouseDirection','UpdatePadDirection','MouseMove','MouseMoveStop','ForcePressed','ForceReleased','AreaPressed','AreaReleased','CastButton','CastSpell','CombineSpell','ConjureEarth','ConjureWater','ConjureCold','ConjureFire','ConjureLightning','ConjureArcane','ConjureLife','ConjureShield','Attack','AttackRelease','Special','SpecialRelease','Boost','get_DesiredInputDirection','HandleCombo','Action')
    'Magicka.GameLogic.Entities.Character' = @('Update','UpdateCharacter','UpdatePhysics','Move','Jump','SetMovement','CastSpell','TryCast','StartCast','get_Body','get_PhysicsBody','get_Position','get_Direction')
    'Magicka.GameLogic.Player' = @('Update','get_Avatar','get_Controller')
    'Magicka.GameLogic.GameStates.PlayState' = @('Update','UpdateInput','get_Camera','get_Players')
    'Magicka.Graphics.MagickCamera' = @('.ctor','Update','Follow','AttachPlayers','GetCenterPosition','SnapPosition','SetPosition','get_EyeOfTheBeholder','get_GroundPosition','set_LockInput')
    'Magicka.Physics.CharacterBody' = @('AddJump','set_Movement','set_DesiredDirection','Turn','AddExternalForces','ProcessCollisionPoints','get_IsTouchingGround','get_IsJumping','set_IsJumping')
    'Magicka.GameLogic.Entities.CharacterStates.JumpState' = @('OnEnter','Update')
    'Magicka.GameLogic.Entities.CharacterStates.MoveState' = @('OnEnter','Update')
    'Magicka.GameLogic.Entities.Abilities.Jump' = @('InternalExecute','Update')
    'Magicka.GameLogic.Entities.MoveAbilities.Jump' = @('Execute','Update')
    'Magicka.GameLogic.Spells.SpellManager' = @('Update','CastSpell','CreateSpell')
    'Magicka.GameLogic.Spells.Spell' = @('Update','Cast','Create')
}

$il = [System.Text.StringBuilder]::new()
foreach ($type in $allTypes) {
    if (-not $focus.ContainsKey([string]$type.FullName)) { continue }
    foreach ($method in $type.Methods) {
        if ($focus[[string]$type.FullName] -cnotcontains [string]$method.Name) { continue }
        if (-not $method.HasBody) { continue }
        [void]$il.AppendLine(('## {0}' -f $method.FullName))
        foreach ($i in $method.Body.Instructions) {
            $operand = if ($null -eq $i.Operand) { '' } else { [string]$i.Operand }
            [void]$il.AppendLine(('{0}: {1} {2}' -f $i.Offset.ToString('X4'),$i.OpCode.Name,$operand))
        }
        [void]$il.AppendLine()
    }
}
[System.IO.File]::WriteAllText((Join-Path $PSScriptRoot 'selected_il.txt'),$il.ToString(),[System.Text.Encoding]::UTF8)

$calls = [System.Text.StringBuilder]::new()
foreach ($type in $allTypes) {
    foreach ($method in $type.Methods) {
        if (-not $method.HasBody) { continue }
        foreach ($i in $method.Body.Instructions) {
            if ($i.OpCode.Name -notin @('call','callvirt','newobj','stfld','ldfld')) { continue }
            $reference = [string]$i.Operand
            if ($reference -match 'Magicka\.GameLogic\.(Controls\.|Entities\.Avatar::|Entities\.Character::|Spells\.SpellManager::)|Magicka\.(Graphics\.MagickCamera::|Physics\.CharacterBody::)') {
                [void]$calls.AppendLine(("{0}`t{1}`t{2}`t{3}" -f $method.FullName,$i.Offset.ToString('X4'),$i.OpCode.Name,$reference))
            }
        }
    }
}
[System.IO.File]::WriteAllText((Join-Path $PSScriptRoot 'related_calls.tsv'),$calls.ToString(),[System.Text.Encoding]::UTF8)

Write-Output ('Scanned {0} types; selected {1}; wrote signatures, IL and call graph.' -f $allTypes.Count,@($types).Count)
