# Header-only inspection, Windows PowerShell x86 and XNA 3.1. No texture output.
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::Load('Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d')
$ds=$asm.GetType('Microsoft.Xna.Framework.Content.DecompressStream',$true)
$file=[IO.File]::OpenRead((Resolve-Path "$PSScriptRoot/../../../Content/UI/Boss/CountryDefense.xnb").Path)
try {
    $b=[IO.BinaryReader]::new($file)
    $file.Position=6
    $size=$b.ReadInt32()
    $un=$b.ReadInt32()
    $s=[Activator]::CreateInstance($ds,[Reflection.BindingFlags]'Public,NonPublic,Instance',$null,[object[]]@($file,($size-14),$un),$null)
    try {
        $r=[IO.BinaryReader]::new($s)
        if ($r.ReadByte() -ne 1 -or $r.ReadString() -notmatch 'Texture3DReader') {throw 'Expected Texture3DReader'}
        $null=$r.ReadInt32()
        if ($r.ReadByte() -ne 0 -or $r.ReadByte() -ne 1) {throw 'Unexpected object header'}
        $format=$r.ReadInt32()
        $w=$r.ReadInt32()
        $h=$r.ReadInt32()
        $d=$r.ReadInt32()
        "CountryDefense $w $h $d format=$format"
    } finally { $s.Dispose() }
} finally { $file.Dispose() }
