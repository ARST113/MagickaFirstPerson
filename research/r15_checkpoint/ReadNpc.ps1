$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::Load('Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d')
$ds=$asm.GetType('Microsoft.Xna.Framework.Content.DecompressStream',$true)
$content=Join-Path $PSScriptRoot '../../../Content'
foreach($n in 'Necromancer','Skeleton_Wight','Ghoul','Ghoul_flamer'){
  if (!(Test-Path "$content/Data/Characters/$n.xnb")) {continue}
  $file=[IO.File]::OpenRead((Resolve-Path "$content/Data/Characters/$n.xnb").Path)
  try {
    $b=[IO.BinaryReader]::new($file)
    $file.Position=6
    $size=$b.ReadInt32()
    $un=$b.ReadInt32()
    $s=[Activator]::CreateInstance($ds,[Reflection.BindingFlags]'Public,NonPublic,Instance',$null,[object[]]@($file,($size-14),$un),$null)
    $memory=[IO.MemoryStream]::new()
    $s.CopyTo($memory)
    $s.Dispose()
    $memory.Position=0
    $r=[IO.BinaryReader]::new($memory)
    $count=$r.ReadByte()
    for ($i=0;$i -lt $count;$i++) {$reader=$r.ReadString();$null=$r.ReadInt32()}
    $share=$r.ReadByte(); $index=$r.ReadByte()
    $id=$r.ReadString();$display=$r.ReadString()
    $faction=$r.ReadInt32();$memory.Position+=11
    $num=$r.ReadInt32()
    for($i=0;$i -lt $num;$i++) {$null=$r.ReadString();$memory.Position+=4}
    $num=$r.ReadInt32()
    for($i=0;$i -lt $num;$i++) {$null=$r.ReadString();$memory.Position+=8}
    $num=$r.ReadInt32()
    for($i=0;$i -lt $num;$i++) {$null=$r.ReadString();$memory.Position+=41}
    $life=$r.ReadSingle();$bars=$r.ReadInt32()
    $undying=$r.ReadBoolean();$undieTime=$r.ReadSingle();$undieHP=$r.ReadSingle();$memory.Position+=62
    $null=$r.ReadString()
    $count=$r.ReadInt32()
    if($count -lt 0 -or $count -gt 11) {throw "bad resistance count $id $count"}
    "$id $display Factions=$faction HP=$life bars=$bars Undying=$undying UndieTime=$undieTime UndieHP=$undieHP resistanceCount=$count"
    for($k=0;$k -lt $count;$k++) {"  $($r.ReadInt32()) x$($r.ReadSingle()) add=$($r.ReadSingle()) statusResist=$($r.ReadBoolean())"}
    if ($n -eq 'Necromancer') {
        # Template animation entry, names then speed, blend seconds, loop and actions.
        $raw=$memory.ToArray()
        $str=[System.Text.Encoding]::ASCII.GetString($raw)
        $key=(([char]4)+'die0'+([char]11)+'common_die0')
        $pos=$str.IndexOf($key,[StringComparison]::Ordinal)
        if ($pos -lt 0) {throw 'Expected necromancer death animation entry was not found'}
        $memory.Position=$pos
        $name=$r.ReadString();$clip=$r.ReadString()
        $speed=$r.ReadSingle();$blend=$r.ReadSingle();$loop=$r.ReadBoolean();$count=$r.ReadInt32()
        "$name clip=$clip speed=$speed blend=$blend loop=$loop actions=$count"
        if ($speed -le 0 -or $loop -or $undying -or $life -ne 3000) {throw 'Check death clip properties'}
    }
  } finally {$file.Dispose()}
}
