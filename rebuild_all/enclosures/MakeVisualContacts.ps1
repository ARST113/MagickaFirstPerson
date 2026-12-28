param([Parameter(Mandatory=$true)][string]$AuditDir)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$root=[IO.Path]::GetFullPath($AuditDir)
$contact=Join-Path $root 'contacts'
New-Item -ItemType Directory -Force -Path $contact | Out-Null
$reports=@(Get-ChildItem -LiteralPath $root -Directory | Where-Object Name -ne 'contacts' | ForEach-Object {Join-Path $_.FullName 'render_report.json'} | Where-Object {Test-Path -LiteralPath $_})
$font=New-Object Drawing.Font('Segoe UI',16)
$brush=[Drawing.Brushes]::White
try {
    foreach($file in $reports) {
        $report=Get-Content -LiteralPath $file -Raw -Encoding UTF8|ConvertFrom-Json
        $folder=Split-Path -Parent $file
        $bitmap=New-Object Drawing.Bitmap(2304,850)
        $graphics=[Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.Clear([Drawing.Color]::FromArgb(25,25,25))
            $graphics.DrawString([string]$report.scene,$font,$brush,10,3)
            for($eye=0;$eye -lt 2;$eye++) {
                $column=0
                foreach($variant in @('original','rooms_v2','r16_full')) {
                    $imageFile=Join-Path $folder ('panorama_p'+$eye+'_'+$variant+'.png')
                    $image=[Drawing.Image]::FromFile($imageFile)
                    try {
                        $graphics.DrawString(('eye '+$eye+' | '+$variant),$font,$brush,$column*768+8,32+$eye*408)
                        $graphics.DrawImage($image,$column*768,58+$eye*408,768,384)
                    } finally {$image.Dispose()}
                    $column++
                }
            }
            $out=Join-Path $contact ((Split-Path -Leaf $folder)+'.png')
            $bitmap.Save($out,[Drawing.Imaging.ImageFormat]::Png)
        } finally {$graphics.Dispose();$bitmap.Dispose()}
    }
} finally {$font.Dispose()}
Write-Output ('CONTACT_SHEETS='+$reports.Count+' folder='+$contact)
