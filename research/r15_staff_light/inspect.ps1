param([string]$Build='R15q')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$mod=Join-Path $root FirstPersonMod
$run=Join-Path $mod "research\r13_run\$Build"
Add-Type -Path "$mod\tools\Mono.Cecil.dll"
function Read-LocalImage([string]$Path) {
  $cfg=New-Object Mono.Cecil.ReaderParameters
  $cfg.InMemory=$true
  [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Path,$cfg)
}
function Check-Image([bool]$ok,[string]$why) {
  if(-not $ok){throw $why}
  "ok $why"
}
function Get-MethodIl($image,[string]$name,[string]$method) {
  $image.MainModule.GetType($name).Methods | Where-Object {$_.Name -eq $method} | ForEach-Object {$_.Body.Instructions}
}
function Read-StaffUsers($image) {
  $read=0
  $write=0
  $direct=0
  $types=0
  foreach($type in $image.MainModule.GetTypes()){
    $types++
    foreach($method in $type.Methods){
      if(-not $method.HasBody){continue}
      foreach($op in $method.Body.Instructions){
        $r=$op.Operand
        if($r -is [Mono.Cecil.MemberReference] -and $r.Name -in 'get_StaffLight','set_StaffLight','mPlayerStaffLight'){
          "$($method.FullName) $op"
          if($r.Name -eq 'get_StaffLight'){$read++}
          if($r.Name -eq 'set_StaffLight'){$write++}
          if($r.Name -eq 'mPlayerStaffLight' -and $op.OpCode.Name -in 'ldfld','ldflda' -and $method.Name -ne 'get_StaffLight'){$direct++}
        }
      }
    }
  }
  Check-Image (($read+$direct) -eq 0) "$($image.Name.Name) $types types including nested, StaffLight getter calls $read, other direct reads $direct, setter calls $write"
}
$mag=Read-LocalImage "$root\Magicka.exe.before_firstperson_v11042"
$ph=Read-LocalImage "$root\PolygonHead.dll.before_firstperson_v11042"
try{
  Read-StaffUsers $mag
  Read-StaffUsers $ph
  $sceneIl=@(Get-MethodIl $ph 'PolygonHead.Scene' 'DrawLights')
  $cull=$sceneIl|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'set_CullMode'}
  Check-Image ($cull.Previous.OpCode.Name -eq 'ldc.i4.3') "Scene.DrawLights starts with CullCounterClockwiseFace"
  $dir=@(Get-MethodIl $ph 'PolygonHead.Lights.LightHelper' 'CreateSphere')
  $numeric=@($dir | Where-Object {$_.Offset -ge 0x54 -and $_.Offset -lt 0x53e})
  Check-Image ($numeric[0].Operand -eq 42 -and $numeric[-1].OpCode.Name -eq 'blt.s') 'PointLight helper entry and exit for CPU sphere'
  $numeric|ForEach-Object {$_.ToString()}|Set-Content -Encoding ASCII -LiteralPath "$PSScriptRoot\sphere-math.txt"
}finally{
  $mag.Dispose()
  $ph.Dispose()
}
foreach($test in @('R15p',$Build)){
  $dir=Join-Path $mod "research\r13_run\$test"
  $hook=Read-LocalImage "$dir\MagickaFirstPerson.dll"
  $ph=Read-LocalImage "$dir\PolygonHead.FPS.staged.dll"
  try{
    "$test"
    $a=Get-MethodIl $ph 'PolygonHead.RenderManager' 'RenderScene'
    $clear=@($a|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'ClearLightBuffer'})
    $draw=@($a|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'DrawLights'})
    Check-Image ($clear.Count -eq 1 -and $draw.Count -eq 1 -and $clear[0].Offset -lt $draw[0].Offset) "one light clear before DrawLights"
    foreach($t in 'PointLight','SpotLight'){
      $a=Get-MethodIl $ph ("PolygonHead.Lights."+$t) 'Draw'
      $c=@($a|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'DrawLocalLight'})
      # Only the optional lab configuration replaces spotlight draws.
      Check-Image ($c.Count -eq [int]($t -eq 'PointLight')) "$t release local-light draw count $($c.Count)"
    }
    $a=Get-MethodIl $hook 'MagickaFirstPerson.RuntimeHooks' 'ClearLightBuffer'
    $c=@($a|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'Niflheim'})
    Check-Image ($c.Count -eq [int]($test -ne 'R15p')) "$test Niflheim light pass calls $($c.Count)"
    $b=Get-MethodIl $hook 'MagickaFirstPerson.RuntimeHooks' 'DrawLocalLight'
    $c=@($b|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'set_CullMode'})
    Check-Image ($c.Count -eq 2) 'draw sets then restores CullMode'
    if($test -ne 'R15p'){
      Read-StaffUsers $hook
      $exe=Read-LocalImage "$dir\Magicka.FPS.staged.exe"
      try { Read-StaffUsers $exe } finally { $exe.Dispose() }
    }
  }finally{$hook.Dispose();$ph.Dispose()}
}
