param([string]$Python="python")
$ErrorActionPreference='Stop'
$here=$PSScriptRoot
$research=Split-Path $here
$game=Split-Path (Split-Path $research)
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
Push-Location $here
try {
 $env:TMP=$env:TEMP=$here
 $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
 & "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe" /nologo /platform:x86 /optimize "/reference:$xna" "/out:$here\Tile.exe" "$research\r15_late\NightReader.cs"
 if($LASTEXITCODE){throw 'XNA reader'}
 & "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /optimize "/out:$here\Front.exe" "$research\r15_ch9\Front.cs"
 if($LASTEXITCODE){throw 'Mesh test'}
 & .\Tile.exe "$game\Content\Levels\Textures\Sky\SkyCubeClouds_0.xnb"
 if($LASTEXITCODE){throw 'Cube reader'}
 foreach ($script in @('Make','Verify','Coverage','Paths')) {
  & $Python -B "$here\$script.py" | Tee-Object "$here\$script.txt"
  if($LASTEXITCODE){throw $script}
 }
} finally {
 Pop-Location
 $env:TEMP=$oldTemp
 $env:TMP=$oldTmp
}
