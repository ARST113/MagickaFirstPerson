$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::Load('Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d')
$ds=$asm.GetType('Microsoft.Xna.Framework.Content.DecompressStream',$true)
foreach($n in 'Beastman_chieftain','Beastman_torcher','Druid','Treespirit','Boss_Warlord','Boss_Machine_Warlock','Warlock','Daemon_Lord','Daemon_Lesser'){
  if (!(Test-Path "../Content/Data/Characters/$n.xnb")) {continue}
  $file=[IO.File]::OpenRead((Resolve-Path "../Content/Data/Characters/$n.xnb").Path)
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
    $memory.Position+=15
    $num=$r.ReadInt32()
    for($i=0;$i -lt $num;$i++) {$null=$r.ReadString();$memory.Position+=4}
    $num=$r.ReadInt32()
    for($i=0;$i -lt $num;$i++) {$null=$r.ReadString();$memory.Position+=8}
    $num=$r.ReadInt32()
    for($i=0;$i -lt $num;$i++) {$null=$r.ReadString();$memory.Position+=41}
    $life=$r.ReadSingle();$bars=$r.ReadInt32()
    $memory.Position+=71
    $null=$r.ReadString()
    $count=$r.ReadInt32()
    if($count -lt 0 -or $count -gt 11) {throw "bad resistance count $id $count"}
    "$id $display HP=$life bars=$bars resistanceCount=$count"
    for($k=0;$k -lt $count;$k++) {"  $($r.ReadInt32()) x$($r.ReadSingle()) add=$($r.ReadSingle()) statusResist=$($r.ReadBoolean())"}
  } finally {$file.Dispose()}
}

