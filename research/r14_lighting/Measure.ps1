# Source PNG measurements, no image writes. The timeline samples every ~250 ms.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$live=(Resolve-Path "$PSScriptRoot\..\r13_run\live-29780").ProviderPath
foreach($name in 'bfLakeZ2','bfLakeZ3','bfLakeZ4'){
    $photo=[System.Drawing.Bitmap]::new("$live\$name.png")
    try {
        $w=$photo.Width
        $h=$photo.Height
        $rect=[System.Drawing.Rectangle]::new(0,0,$w,$h)
        $data=$photo.LockBits($rect,[System.Drawing.Imaging.ImageLockMode]::ReadOnly,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            if ($data.Stride -ne $w*4) {throw 'Expected packed pixels'}
            $bytes=[byte[]]::new($h*$data.Stride)
            [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0,$bytes,0,$bytes.Length)
        } finally {
            $photo.UnlockBits($data)
        }
    } finally {
        $photo.Dispose()
    }
    $center=0
    $bright=0
    $white=0
    for($y=0;$y -lt $h;$y++){
        for($x=0;$x -lt $w;$x++){
            $offset=4*($x+$w*$y)
            if($bytes[$offset] -ge 245 -and $bytes[$offset+1] -ge 245 -and $bytes[$offset+2] -ge 245){
                ++$bright
                if($bytes[$offset] -eq 255 -and $bytes[$offset+1] -eq 255 -and $bytes[$offset+2] -eq 255){ ++$white }
                if($x -ge $w/2-60 -and $x -lt $w/2+60 -and $y -ge $h/2-60 -and $y -lt $h/2+60){ ++$center }
            }
        }
    }
    $stream=Get-Content "$live\$name.json" -Raw|ConvertFrom-Json
    $peaks=($stream.timeline|Where-Object mean -ge 205|ForEach-Object {$_.mean}) -join ', '
    "{0} {1}x{2}   245+ RGB {3:F2}%    pure white {4:F2}%    center 120x120 245+ RGB {5:F2}%    timeline peaks >=205 [{6}]" -f $name,$w,$h,($bright*100.0/$w/$h),($white*100.0/$w/$h),($center*100.0/14400),$peaks
}
