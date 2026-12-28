# Reads assembly as data. Does not launch Magicka or load character state.
$ErrorActionPreference='Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$root/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll").Path)
$exe = Join-Path $root '../Magicka.exe'
$sha = (Get-FileHash $exe).Hash
"Magicka.exe: $sha"
if ($sha -ne (Get-FileHash "$exe.before_firstperson_v11042").Hash){throw 'Version mismatch with baseline'}
$a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path $exe).Path)
function Test-NativeSequence($type,$method,$sequence) {
  $t=$a.MainModule.GetType("Magicka.GameLogic.$type")
  $m=@($t.Methods|Where-Object Name -eq $method)
  if($m.Count -ne 1){throw "Method ambiguity $method"}
  "[$type.$method]"
  $after=-1
  foreach ($expected in $sequence) {
    $ins=@($m[0].Body.Instructions|Where-Object {$_.Offset -gt $after -and $_.ToString().Contains($expected)})
    if(!$ins.Count){throw "Missing $expected in $method"}
    $after=$ins[0].Offset
    $ins[0].ToString()
  }
}
try {
 Test-NativeSequence 'Player' 'get_SpellQueue' @('Character::get_SpellQueue')
 Test-NativeSequence 'Entities.Avatar' 'ForcePressed' @('::set_CastType','stfld Magicka.GameLogic.Spells.CastType Magicka.GameLogic.Entities.Avatar::mCastButtonPressed')
 Test-NativeSequence 'Entities.Character' 'set_CastType' @('::CombineSpell','stfld Magicka.GameLogic.Spells.CastType')
 Test-NativeSequence 'Entities.Avatar' 'CombineSpell' @('IconRenderer::Clear','Player::get_SpellQueue','SpellManager::Combine','Character::mSpell','Player::get_SpellQueue','::Clear')
 Test-NativeSequence 'Spells.SpellManager' 'Combine' @('::op_Addition')
 Test-NativeSequence 'Entities.Character' 'CastSpell' @('::Cast(','Character::mSpell','initobj Magicka.GameLogic.Spells.Spell')
 Test-NativeSequence 'Entities.Avatar' 'Boost' @('ChargeState','::CombineMagick','::set_CastType')
 Test-NativeSequence 'Spells.SpellManager' 'CombineMagick' @('::Clear','65535','Magick::Element','::Add')
 Test-NativeSequence 'Entities.Avatar' 'HandleCombo' @('ChargeState','::TryAddToQueue')
 Test-NativeSequence 'Entities.CharacterStates.ChargeState' 'OnExit' @('::CastSpell')
 Test-NativeSequence 'Entities.CharacterStates.CastState' 'OnExit' @('::set_CurrentSpell','::set_CastType')
 Test-NativeSequence 'Controls.KeyboardMouseController' 'Update' @('::ForcePressed','::Boost','::ConjureWater','::ConjureFire')
 $names=@('Earth','Water','Cold','Fire','Lightning','Arcane','Life','Shield','Ice','Steam')
 $fields=$a.MainModule.GetType("Magicka.Elements").Fields
 $bits=@{}
 for($i=0;$i -lt 10;++$i) {
   $v=($fields|Where-Object Name -eq $names[$i]).Constant
   if($v -ne (1 -shl $i)){throw "wrong bit $i"}
   $bits[$v]=$i+1
 }
 function Get-PackedSlots([int[]]$entries) {
   $p=0
   if(!$entries.Length -or $entries.Length -gt 5){return 0}
   for ($i=0;$i -lt $entries.Length;++$i) {
     if(!$bits.ContainsKey($entries[$i])){return 0}
     $p = $p -bor ($bits[$entries[$i]] -shl (4*$i))
   }
   return $p
 }
 foreach($case in @(
   @{slots=@(512);pack=0xA}, @{slots=@(256);pack=9},
   @{slots=@(256,256,256,256,256);pack=0x99999},
   @{slots=@(16,32,16);pack=0x565}, @{slots=@(32,16,16);pack=0x556},
   @{slots=@(1,1,1,1,1);pack=0x11111}, @{slots=@(32,512,16,128,32);pack=0x685A6},
   @{slots=@(65535);pack=0}, @{slots=@(0);pack=0}, @{slots=@();pack=0},
   @{slots=@(16,32,0);pack=0}, @{slots=@(1024);pack=0}, @{slots=@(17);pack=0},
   @{slots=@(1,2,4,8,16,32);pack=0}
 )) {
   $r=Get-PackedSlots $case.slots
   if($r -ne $case.pack){throw "Unexpected pack $r"}
   "$($case.slots -join ',') -> 0x$($r.ToString('X'))"
 }
 "PASS"
} finally { $a.Dispose() }
