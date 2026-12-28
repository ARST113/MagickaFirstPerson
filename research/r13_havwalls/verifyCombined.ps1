param()
$ErrorActionPreference="Stop"
$r = $PSScriptRoot
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    $code = Get-Content -LiteralPath 'FirstPersonMod\src\CastleDungeon.cs' -Raw -Encoding UTF8
    $a=$code.IndexOf('        private static void InnWall(')
    $b=$code.IndexOf('        private CastleDungeon(GameScene scene, bool classroom')
    if ($a -lt 0 -or $b -lt $a) {throw "Cannot isolate current Havindr methods"}
    $g=$code.IndexOf('        private CastleDungeon(GameScene scene)')
    if ($g -lt 0){throw "Missing gate constructor"}
    $end=$code.IndexOf("`n        }",$g)+10
    $body="        private readonly Surface[] surfaces;`n"+$code.Substring($g,$end-$g)+"`n"+$code.Substring($a,$b-$a)
    $header="using System; using Magicka.Levels; using Microsoft.Xna.Framework; using PolygonHead; using PolygonHead.Models; namespace MagickaFirstPerson { internal sealed partial class CastleDungeon {"
    Set-Content -LiteralPath "$r\CombinedMethods.cs" -Encoding UTF8 -Value ($header+"`n"+$body+"} }")
    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"

    & "$compiler" /nologo /target:library /platform:x86 "/reference:$xna" "/reference:$xnaGame" "/reference:.\Magicka.exe.before_firstperson_v11042" "/reference:.\PolygonHead.dll" "/reference:.\JigLibX.dll" "/reference:.\XNAnimation.dll" "/out:$r\CombinedLink.dll" "$r\CombinedTest.cs" "$r\CombinedMethods.cs"

    if ($LASTEXITCODE){throw "C# 2.0 compile failed"}
    $compiler="$framework\v3.5\csc.exe"
    if(!(Test-Path $compiler)){ $compiler="$framework\v4.0.30319\csc.exe" }
    & "$compiler" /nologo /platform:x86 /define:FAKE /nostdlib /noconfig "/reference:$framework\v2.0.50727\mscorlib.dll" "/reference:$framework\v2.0.50727\System.dll" "/reference:$xna" "/out:$r\CombinedTest.exe" "$r\CombinedTest.cs" "$r\CombinedMethods.cs"
    if ($LASTEXITCODE) {throw "Matrix capture build failed"}
    & "$r\CombinedTest.exe" | Set-Content -Encoding ASCII "$r\combined.txt"
    if ($LASTEXITCODE) {throw "XNA matrix capture failed"}
    uv run --no-project --offline --with numpy --with pillow python -B "$r\combined.py"
    if ($LASTEXITCODE) {throw "Geometry checks failed"}
} finally {
    Pop-Location
}

