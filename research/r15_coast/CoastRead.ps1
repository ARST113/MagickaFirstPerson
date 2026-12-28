$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$reader="$PSScriptRoot\..\r15_late"
Push-Location $PSScriptRoot
try {
 & "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:exe /platform:x86 /optimize /out:CoastRead.exe "$reader\Reader.cs" CoastRead.cs
 if($LASTEXITCODE){throw 'XNB reader compile failed'}
 Copy-Item -LiteralPath "$reader\Dump.exe.config" -Destination ".\CoastRead.exe.config" -Force
 & .\CoastRead.exe "$root\Content\Levels\Niflheim\nh_s2.xnb"
 if($LASTEXITCODE){throw 'XNB read failed'}
}finally{Pop-Location}
