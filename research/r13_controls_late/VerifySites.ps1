$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
[void][Reflection.Assembly]::LoadFrom("$root/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll")
$asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$root/../Magicka.exe").Path)
$sp="Magicka.GameLogic.Entities.Abilities.SpecialAbilities."
$camera="Magicka.Graphics.MagickCamera"
try {
  foreach($name in 'get_GroundPosition','get_Position') {
    if($name -eq "get_GroundPosition" -and !($asm.MainModule.GetType($camera).Methods | Where-Object Name -eq $name).IsPublic){throw $name}
  }
  if(!($asm.MainModule.GetType($camera).Fields|Where-Object Name -eq "CAMERAOFFSET").IsPublic){throw "offset"}
  foreach($spec in @("Magicka.GameLogic.GameStates.PlayState BeginCutscene 3","Magicka.GameLogic.Entities.Bosses.Grimnir UpdateBoss 3","${sp}SummonDeath Execute 1","${sp}Rain Execute 0","${sp}Rain Update 2","${sp}HealingRain Execute 0","${sp}HealingRain Update 2")) {
    $type,$method,$argc=$spec.Split(' ')
    $m=@($asm.MainModule.GetType($type).Methods|Where-Object {$_.Name -eq $method -and $_.Parameters.Count -eq [int]$argc})
    if($m.Count -ne 1){throw $spec}
    $code=$m[0].Body.Instructions
    $o=@($code|Where-Object {$_.OpCode.Code -eq 'Ldsfld' -and $_.Operand.FullName -eq "Microsoft.Xna.Framework.Vector3 ${camera}::CAMERAOFFSET"})
    $r=@($code|Where-Object {$_.OpCode.Code -eq 'Callvirt' -and $_.Operand.FullName -eq "Microsoft.Xna.Framework.Vector3 PolygonHead.Camera::get_Position()"})
    if($o.Count -ne 1 -or $r.Count -ne 1 -or [Math]::Abs($r[0].Offset-$o[0].Offset) -gt 24){throw $spec}
    $prev=$r[0].Previous
    if($prev.OpCode.Code -eq 'Ldfld'){$receiver=$prev.Operand.FieldType.FullName}
    elseif($prev.OpCode.Code -eq 'Callvirt'){$receiver=$prev.Operand.ReturnType.FullName}
    else{throw $spec}
    if($receiver -ne $camera){throw $spec}
    "{0}.{1}/{2}  get_Position IL_{3:x4}  CAMERAOFFSET IL_{4:x4}" -f $type.Split('.')[-1],$method,$argc,$r[0].Offset,$o[0].Offset
  }
}finally{$asm.Dispose()}
