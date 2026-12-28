$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=(Resolve-Path "$root/../..").Path
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$mod/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll").Path)
$stock=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$mod/../Magicka.exe.before_firstperson_v11042").Path)
function Read-MethodShape($m){
    $body=$m.Body
    $index=@{}
    for($i=0;$i -lt $body.Instructions.Count;$i++) { $index[$body.Instructions[$i].Offset]=$i }
    foreach($v in $body.Variables){"local $($v.Index) $($v.VariableType.FullName)"}
    foreach($ins in $body.Instructions){
        $op=$ins.Operand
        if($op -is [Mono.Cecil.Cil.Instruction]){ $op="target "+$index[$op.Offset] }
        elseif($op -is [Mono.Cecil.Cil.Instruction[]]){ $op=($op | ForEach-Object {$index[$_.Offset]}) -join ',' }
        elseif($op -is [Mono.Cecil.MemberReference]){ $op=$op.FullName }
        "$($ins.OpCode.Name) $op"
    }
    foreach ($eh in $body.ExceptionHandlers){
        "$($eh.HandlerType) $($eh.CatchType) $($eh.TryStart.Offset) $($eh.TryEnd.Offset) $($eh.HandlerStart.Offset) $($eh.HandlerEnd.Offset)"
    }
}
$play='Magicka.GameLogic.GameStates.PlayState'
$cases=[ordered]@{
    "$play/State"='.*'
    "$play"='^(Initialize|CreatePlayer|OnExit|UpdateCheckPoint|Restart.*|<Restart.*|ChangeAllWeapons.*|ApplyState|RemoveAllWeapons|ReloadFromCheckpoint|ClearCurrentCampaignCheckPoint|set_DefaultAvatarSection|set_UnequipWeaponsSection)$'
    'Magicka.GameLogic.Entities.Avatar'='^Initialize$'
    'Magicka.GameLogic.Player'='^(get_Weapon|get_Staff|set_Weapon|set_Staff|InitializeGame)$'
    'Magicka.Levels.Triggers.Actions.TriggerCheckpoint'='.*'
    'Magicka.Storage.SaveData'='.*'
    'Magicka.Storage.PlayerSaveData'='.*'
    'Magicka.Storage.SaveManager'='^(SaveCampaign|LoadCampaign).*$'
    'Magicka.GameLogic.GameStates.Menu.Main.SubMenuCharacterSelect'='^(ChooseLevel|DeleteCheckpointCallback)$'
}
try {
    foreach ($version in 'R15a','R15c'){
        $candidate=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$root/../r13_run/$version/Magicka.FPS.staged.exe").Path)
        try {
            $count=0
            foreach($key in $cases.Keys){
                $a=$stock.MainModule.GetType($key)
                $b=$candidate.MainModule.GetType($key)
                $n=0
                foreach($m in $a.Methods){
                    if(!$m.HasBody -or $m.Name -notmatch $cases[$key]){ continue }
                    $other=$b.Methods | Where-Object FullName -ceq $m.FullName
                    if(!$other -or ((Read-MethodShape $m) -join "`n") -cne ((Read-MethodShape $other) -join "`n")) { throw "$version differs: $($m.FullName)" }
                    $n++;$count++
                }
                if(!$n){throw "No cases $key"}
                "$version $key $n matched"
            }
            "PASS $version vs original 1.10.4.2, $count identical method bodies"
        } finally { $candidate.Dispose() }
    }
} finally { $stock.Dispose() }
foreach($case in '30436/alderChest15b','30436/alderFields15g','30436/mines15a','30436/mines15zd','31184/minesLoad15C'){
    $state=Get-Content "$root/../r13_run/live-$case-state.json" -Raw | ConvertFrom-Json
    "$case $($state.scene.scene_name) $($state.player.weapon) $($state.player.staff)"
}
