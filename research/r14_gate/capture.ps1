param()
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $header="using System; using Magicka.Levels; using Microsoft.Xna.Framework; using PolygonHead; using PolygonHead.Models; namespace MagickaFirstPerson { internal sealed partial class CastleDungeon {"
    $body = Get-Content -LiteralPath "$r\StrongholdPassage.cs" -Raw
    Set-Content -LiteralPath "$r\Wrapped.cs" -Encoding ASCII -Value ($header+"`n"+$body+"`n}}")
    & "$compiler" /nologo /target:library /platform:x86 "/reference:$xna" "/reference:$xnaGame" "/reference:.\Magicka.exe.before_firstperson_v11042" "/reference:.\PolygonHead.dll" "/reference:.\JigLibX.dll" "/reference:.\XNAnimation.dll" "/out:$r\WarLink.dll" "$r\WarTest.cs" "$r\Wrapped.cs"
    if ($LASTEXITCODE){throw "C# 2.0 isolated compile failed"}
    $compiler="$framework\v3.5\csc.exe"
    if(!(Test-Path $compiler)){ $compiler="$framework\v4.0.30319\csc.exe" }
    & "$compiler" /nologo /platform:x86 /define:FAKE /nostdlib /noconfig "/reference:$framework\v2.0.50727\mscorlib.dll" "/reference:$framework\v2.0.50727\System.dll" "/reference:$xna" "/out:$r\WarTest.exe" "$r\WarTest.cs" "$r\Wrapped.cs"
    if ($LASTEXITCODE) {throw "Matrix capture build failed"}
    & "$r\WarTest.exe" | Set-Content -Encoding ASCII "$r\matrix.txt"
    if ($LASTEXITCODE) {throw "XNA matrix capture failed"}
} finally {
    Pop-Location
}

