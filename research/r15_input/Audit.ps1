# Static metadata only. No game code is loaded or invoked.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$root/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll").Path)
$stock = (Resolve-Path "$root/../Magicka.exe.before_firstperson_v11042").Path
$a = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($stock)
try {
    $km = $a.MainModule.GetType('Magicka.GameLogic.Controls.KeyboardMouseController')
    $update = @($km.Methods | Where-Object { $_.Name -eq 'Update' -and $_.Parameters.Count -eq 2 })
    if ($update.Count -ne 1) {throw 'Update signature changed'}
    $bindings = $a.MainModule.GetType('Magicka.KeyboardBindings')
    $names = @{}
    foreach ($f in $bindings.Fields) { if ($f.HasConstant) { $names[[int]$f.Constant] = $f.Name } }
    $ids = @()
    $buttons = 0
    foreach ($i in $update[0].Body.Instructions) {
        $m = $i.Operand
        if ($m -isnot [Mono.Cecil.MethodReference] -or $m.DeclaringType -ne $km -or
            $m.Name -notin 'IsPressed','IsDown','IsReleased' -or $m.Parameters.Count -ne 2 -or
            $m.Parameters[0].ParameterType.FullName -ne 'Magicka.KeyboardBindings') { continue }
        $arg = $i.Previous.Previous
        $id = if ($arg.OpCode.Name -match '^ldc\.i4\.([0-8])$') { [int]$Matches[1] }
              elseif ($arg.OpCode.Name -in 'ldc.i4.s','ldc.i4') { [int]$arg.Operand }
              else { throw "Nonliteral binding at $i" }
        if ($id -in 8,9,11,13) { $buttons++ }
        if ($id -gt 7) { continue }
        if ($m.Name -ne 'IsPressed' -or $i.Previous.OpCode.Name -notin 'ldloca.s','ldloca' -or
            $i.Next.OpCode.Name -notin 'brfalse.s','brfalse') { throw "Unexpected query at $i" }
        $calls = @()
        for ($j=$i.Next; $j -ne $i.Next.Operand; $j=$j.Next) {
            if (!$j) {throw "Unexpected branch target at $i"}
            if ($j.OpCode.Name -in 'br','br.s' -and $j.Operand -eq $i.Next.Operand) {break}
            if ($j.Operand -is [Mono.Cecil.MethodReference]) { $calls += $j.Operand.Name }
        }
        if (($calls -join '/') -ne "CanCast/Conjure$($names[$id])/Cooldown") {throw "Unexpected route $calls"}
        $ids += $id
        'IL_{0:X4}  {1} {2,-10} {3}' -f $i.Offset, $id, $names[$id], ($calls -join ' -> ')
    }
    if ($buttons -ne 12 -or ($ids -join ',') -ne '0,4,1,5,2,6,3,7') { throw "Unexpected buttons or order $buttons $ids" }
    "PASS 8 element checks, 12 existing action checks. Stock SHA256 $((Get-FileHash $stock).Hash)"
}
finally { $a.Dispose() }
