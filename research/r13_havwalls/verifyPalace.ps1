param()
$ErrorActionPreference="Stop"
$r = $PSScriptRoot
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    $code = Get-Content -LiteralPath 'FirstPersonMod\src\CastleDungeon.cs' -Raw -Encoding UTF8
    if ($code.Contains('Surface[] PalaceShell(')) {
        git apply --reverse --check "$r\Palace.diff"
    } else {
        git apply --check "$r\Palace.diff"
    }
    if ($LASTEXITCODE) {throw "Patch does not match the current source"}
    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"

    & "$compiler" /nologo /target:library /platform:x86 "/reference:$xna" "/reference:$xnaGame" "/reference:.\Magicka.exe.before_firstperson_v11042" "/reference:.\PolygonHead.dll" "/reference:.\JigLibX.dll" "/reference:.\XNAnimation.dll" "/out:$r\PalaceLink.dll" "$r\PalaceTest.cs" "$r\PalaceMethods.cs"

    if ($LASTEXITCODE){throw "C# 2.0 compile failed"}
    $compiler="$framework\v3.5\csc.exe"
    if(!(Test-Path $compiler)){ $compiler="$framework\v4.0.30319\csc.exe" }
    & "$compiler" /nologo /platform:x86 /define:FAKE /nostdlib /noconfig "/reference:$framework\v2.0.50727\mscorlib.dll" "/reference:$framework\v2.0.50727\System.dll" "/reference:$xna" "/out:$r\PalaceTest.exe" "$r\PalaceTest.cs" "$r\PalaceMethods.cs"
    if ($LASTEXITCODE) {throw "Matrix capture build failed"}
    & "$r\PalaceTest.exe" | Set-Content -Encoding ASCII "$r\matrix7.txt"
    if ($LASTEXITCODE) {throw "XNA matrix capture failed"}
    uv run --no-project --offline --with numpy --with pillow python -B "$r\palacecheck.py"
    if ($LASTEXITCODE) {throw "Geometry checks failed"}
} finally {
    Pop-Location
}

