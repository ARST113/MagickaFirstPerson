# Offline only. Compare the candidate and the R13j reference with Cecil, never load the game.
param(
    [string] $Reference = "$PSScriptRoot/../r13_run/R13j/Magicka.FPS.staged.exe",
    [string] $Candidate = "$PSScriptRoot/armor.offline.bin"
)
$ErrorActionPreference = 'Stop'
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot/../../tools/cecil/lib/netstandard2.0/Mono.Cecil.dll").Path)
function Test-ArmorCondition($ok,[string] $why) { if (!$ok) { throw $why } }
function Get-ArmorIL($assembly, [string] $type, [string] $method) {
    $methodDef = $assembly.MainModule.GetType($type).Methods | Where-Object Name -eq $method
    return ,$methodDef.Body.Instructions
}
function ConvertTo-ArmorIL($arr, [int] $skip=-1) {
    $map = @{}
    $index = 0
    for ($i=0; $i -lt $arr.Count; $i++) {
        if ($skip -ge 0 -and $i -ge $skip -and $i -lt $skip+4) { continue }
        $map[$arr[$i].Offset] = $index++
    }
    foreach ($inst in $arr) {
        if (!$map.ContainsKey($inst.Offset)) { continue }
        $operand = $inst.Operand
        if ($operand -is [Mono.Cecil.Cil.Instruction]) { $operand = 'to'+$map[$operand.Offset] }
        elseif ($operand -is [Mono.Cecil.Cil.Instruction[]]) { $operand=($operand | ForEach-Object {$map[$_.Offset]}) -join ',' }
        "$($inst.OpCode) $operand"
    }
}
$ref = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path $Reference).Path)
$test = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path $Candidate).Path)
try {
    $char = 'Magicka.GameLogic.Entities.Character'
    $shell = "$char/BarrierSkinRenderData"
    $draw = Get-ArmorIL $test $shell Draw
    $update = Get-ArmorIL $test $char UpdateRenderData
    $marker = @($update | Where-Object { $_.Operand -is [Mono.Cecil.FieldReference] -and $_.Operand.Name -eq 'HideFpsShell' })
    Test-ArmorCondition ($marker.Count -eq 1) 'Expected exactly one write'
    $n = $update.IndexOf($marker[0])-3
    $pattern = ($update[($n-3)..($n+4)] | ForEach-Object { $_.OpCode.Name }) -join ' '
    Test-ArmorCondition ($pattern -eq 'ldfld ldarg.1 ldelem.ref dup ldarg.0 call stfld stloc.s') $pattern
    Test-ArmorCondition ($update[$n-3].Operand.Name -eq 'mBarrierSkinRenderData') 'Wrong channel'
    Test-ArmorCondition ($update[$n+2].Operand.FullName -eq 'System.Boolean MagickaFirstPerson.RuntimeHooks::HideThirdPersonBody(System.Object)') 'Wrong predicate'
    Test-ArmorCondition ($draw[1].Operand.FullName -eq $marker[0].Operand.FullName -and !$marker[0].Operand.Resolve().IsStatic) 'Flag ownership'
    Test-ArmorCondition ((($draw[0..3] | ForEach-Object { $_.OpCode.Name }) -join ' ') -eq 'ldarg.0 ldfld brfalse.s ret' -and $draw[2].Operand -eq $draw[4]) 'Draw guard'
    foreach ($method in @('UpdateRenderData','Draw','DrawShadow')) {
        $type = if ($method -eq 'UpdateRenderData') { $char } else { $shell }
        $skip = switch ($method) { UpdateRenderData { $n } Draw { 0 } default { -1 } }
        $expected = ConvertTo-ArmorIL (Get-ArmorIL $ref $type $method)
        $result = ConvertTo-ArmorIL (Get-ArmorIL $test $type $method) $skip
        Test-ArmorCondition (($expected -join '|') -ceq ($result -join '|')) "Unexpected IL delta in $method"
        "PASS  $method   original instructions=$($expected.Count)"
    }
} finally {
    $ref.Dispose()
    $test.Dispose()
}
