$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$mod=Join-Path $root FirstPersonMod
$compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
Push-Location -LiteralPath $PSScriptRoot
try {
& $compiler /nologo /target:library /platform:x86 /optimize /codepage:65001 /reference:System.Drawing.dll "/reference:$xna" /out:FavoriteCheck.dll FavoriteView.cs "$mod\src\SpellSlots.cs"
if ($LASTEXITCODE){throw 'CLR2 compile failed'}
& $compiler /nologo /target:exe /platform:x86 /optimize /out:Jit.exe Jit.cs
if ($LASTEXITCODE){throw 'CLR2 probe failed'}
& .\Jit.exe
if ($LASTEXITCODE){throw 'CLR2 JIT failed'}
$view=(Get-Content FavoriteView.cs -Raw -Encoding UTF8).Replace('using Microsoft.Xna.Framework.Graphics;','using Sim;')
$view|Set-Content FavoriteSim.cs -Encoding UTF8
$plate=Get-Content "$mod\src\SpellQueueView.cs" -Raw -Encoding UTF8
$a=$plate.IndexOf('        private const int WeaponTop')
$b=$plate.IndexOf('        private static void DrawWeapon')
if($a -lt 0 -or $b -le $a){throw 'Plate source missing'}
(Get-Content Preview.in -Raw -Encoding UTF8).Replace('// QUEUE_INSERT',$plate.Substring($a,$b-$a))|Set-Content Preview.cs -Encoding UTF8
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:exe /platform:x86 /optimize /codepage:65001 /reference:System.Drawing.dll "/reference:$xna" /out:Preview.exe /main:Sim.FavoritePreview FavoriteSim.cs Preview.cs "$mod\src\SpellSlots.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs"
if ($LASTEXITCODE){throw 'Preview compile failed'}
Set-Content -LiteralPath 'Preview.exe.config' -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
& .\Preview.exe "$root\Content\UI\HUD\hud.xnb"
if ($LASTEXITCODE){throw 'Preview failed'}
}finally{Pop-Location}
