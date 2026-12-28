function Get-CueMethod($asm,$type,$name){
    return $asm.MainModule.GetType($type).Methods | Where-Object Name -eq $name
}
function Get-CueIL($m,$extras) {
    $ins=$m.Body.Instructions
    $map=@{}
    $n=0
    foreach($i in $ins){
        if($i.Offset -notin $extras){$map[$i.Offset]=$n++}
    }
    foreach($i in $ins){
        if($i.Offset -in $extras){continue}
        $operand=$i.Operand
        if($operand -is [Mono.Cecil.Cil.Instruction]){
            if(!$map.ContainsKey($operand.Offset)){throw 'Unexpected branch into hook'}
            $operand='to'+$map[$operand.Offset]
        }
        if($operand -is [Mono.Cecil.Cil.Instruction[]]){
            $operand=($operand | ForEach-Object {$map[$_.Offset]}) -join ','
        }
        "$($i.OpCode.Name -replace '\.s$','') $operand"
    }
}
$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot/../../tools/cecil/lib/netstandard2.0/Mono.Cecil.dll").Path)
$old=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$PSScriptRoot/../r13_run/R15s/Magicka.FPS.staged.exe").Path)
$new=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Get-ChildItem "$PSScriptRoot/test-*.bin"|Sort-Object LastWriteTime -Descending|Select-Object -First 1).FullName)
try {
 foreach($name in 'Update','TryAddToQueue','RetrieveSpell'){
   $t='Magicka.GameLogic.Entities.Items.Item'
   $a=Get-CueMethod $old $t $name
   $b=Get-CueMethod $new $t $name
   $code=$b.Body.Instructions
   $calls=@($code | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'HideHandCharge'})
   $count=@{'Update'=2;'TryAddToQueue'=1;'RetrieveSpell'=0}
   if($calls.Count -ne $count[$name]){throw 'Wrong number of guards'}
   $omit=@()
   foreach($call in $calls){
     $i=$code.IndexOf($call)
     if($call.Previous.OpCode.Name -ne 'ldarg.0' -or $call.Next.OpCode.Name -notlike 'brtrue*'){throw 'Invalid guard'}
     if($name -eq 'TryAddToQueue'){
       if($code[$i-2].Operand.Name -ne 'Stop' -or $call.Next.Operand.Previous.Previous.Operand.Name -ne 'StartEffect'){throw 'Guard outside effect'}
     }elseif ($code[$i-2].OpCode.Name -like 'bne.un*') {
       if($code[$i-2].Operand -ne $call.Next.Operand){throw 'Wrong cleanup target'}
     }elseif($code[$i-2].Operand.Name -ne 'Color' -or $call.Next.Operand.Previous.Operand.Name -ne 'AddRenderableAdditiveObject'){
       throw 'Wrong ribbon target'
     }
     $omit+=@($code[($i-1)..($i+1)].Offset)
   }
   $prev=Get-CueIL $a @()
   $next=Get-CueIL $b $omit
   if(($prev -join '|') -cne ($next -join '|')){throw "Changed $name beyond guards"}
   "PASS $name, $($prev.Count) original R15s instructions and branch targets, $($omit.Count) additions"
 }
} finally {$old.Dispose();$new.Dispose()}
