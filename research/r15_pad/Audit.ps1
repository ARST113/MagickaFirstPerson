$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$src="$root/research/r13_run/R15t-sources"
[void][Reflection.Assembly]::LoadFrom("$root/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll")
$g=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$root/../Magicka.exe.before_firstperson_v11042").Path)
$x=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$env:WINDIR/assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll")
try {
 $map=@{}
 $x.MainModule.GetType("Microsoft.Xna.Framework.Input.Keys").Fields|Where-Object HasConstant|ForEach-Object {$map[[int]$_.Constant]=$_.Name}
 $events=foreach($type in $g.MainModule.GetTypes()){
  foreach($m in $type.Methods){
   if(!$m.HasBody){continue}
   foreach($op in $m.Body.Instructions){
    $f=$op.Operand
    if($f -isnot [Mono.Cecil.MethodReference]){continue}
    if($f.DeclaringType.Name -eq 'KeyboardState' -or ($f.Name -in 'IsPressed','IsDown','IsReleased' -and $f.Parameters.Count -and $f.Parameters[0].ParameterType.Name -eq 'Keys') -or ($f.DeclaringType.Name -eq 'MouseState' -and $f.Name -match 'ScrollWheel|Button')){
     $p=$op.Previous
     if($f.DeclaringType.Name -ne 'KeyboardState' -and $f.Parameters.Count -gt 1){$p=$p.Previous}
     $n=if($p.OpCode.Name -in 'ldc.i4.s','ldc.i4'){$map[[int]$p.Operand]}else{'-'}
     [pscustomobject]@{ Type=$type.FullName; Method=$m.Name; IL=$op.Offset.ToString("X4"); Call=$f.Name; Key=$n; Prev=$p.ToString() }
    }
   }
  }
 }
 $events |Export-Csv "$PSScriptRoot/keys.csv" -NoTypeInformation -Encoding utf8
 $events | Where-Object Key -ne '-' | Group-Object Key | ForEach-Object {"$($_.Name): $($_.Count)"}
 $keys=Get-Content "$src/*.cs" | Select-String '(?-i:\bKeys\.(\w+))' -AllMatches |ForEach-Object {$_.Matches} | ForEach-Object {$_.Groups[1].Value} | Sort-Object -Unique
 "R15t Keys: "+($keys -join ',')
} finally {$g.Dispose();$x.Dispose()}
$x=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$env:WINDIR/assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll")
$g=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$root/../Magicka.exe.before_firstperson_v11042").Path)
try{
 $km=$g.MainModule.GetType('Magicka.GameLogic.Controls.KeyboardMouseController')
 $on=($km.Methods|Where-Object Name -eq OnKeyDown).Body.Instructions
 $mask=$on|Where-Object {$_.Offset -eq 0xF5}
 if($mask.Operand -ne 27 -or $mask.Next.OpCode.Name -ne 'and' -or $mask.Next.Next.OpCode.Name -notlike 'brtrue*'){throw 'OnKeyDown changed'}
 $dbg=($g.MainModule.GetType('Magicka.GameLogic.UI.Debug.DebugSystem').Methods|Where-Object Name -eq ControllerSpecial).Body.Instructions
 $debug=@($dbg |Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'IsKeyReleased'} | ForEach-Object {[int]$_.Previous.Previous.Previous.Operand})
 $free=@('T','Y','H','B','N','J','U')
 foreach($f in $x.MainModule.GetType('Microsoft.Xna.Framework.Input.Keys').Fields |Where-Object {$_.Name -in ($free+@('LeftControl','LeftAlt','RightAlt','LeftShift','RightShift','OemTilde','G','V','Tab','X','Z','C'))}){
   $vk=[int]$f.Constant
   $hint=($vk -band 27) -eq 0
   $inmod=$f.Name -in $keys
   $direct=$f.Name -in $events.Key
   if($f.Name -in $free -and ($hint -or $inmod -or $direct -or $vk -in $debug)){throw "Conflict $($f.Name)"}
   "$($f.Name) VK=$vk OnKeyDownHint=$hint R15t=$inmod direct=$direct debug=$($vk -in $debug)"
 }
}finally{$g.Dispose();$x.Dispose()}


