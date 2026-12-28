param()
$ErrorActionPreference="Stop"
$r = $PSScriptRoot
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    $code = Get-Content -LiteralPath 'FirstPersonMod\src\CastleDungeon.cs' -Raw -Encoding UTF8
    if ($code.Contains('Matrix foot = Matrix.CreateTranslation(-111.89381f')) {
        git apply --reverse --check "$r\SquareMarket.diff"
    } else {
        git apply --check "$r\SquareMarket.diff"
    }
    if ($LASTEXITCODE) {throw "Patch does not match the current source"}
    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"

    & "$compiler" /nologo /target:library /platform:x86 "/reference:$xna" "/reference:$xnaGame" "/reference:.\Magicka.exe.before_firstperson_v11042" "/reference:.\PolygonHead.dll" "/reference:.\JigLibX.dll" "/reference:.\XNAnimation.dll" "/out:$r\MarketLink.dll" "$r\MarketTest.cs" "$r\MarketMethods.cs"

    if ($LASTEXITCODE){throw "C# 2.0 compile failed"}
    $compiler="$framework\v3.5\csc.exe"
    if(!(Test-Path $compiler)){ $compiler="$framework\v4.0.30319\csc.exe" }
    & "$compiler" /nologo /platform:x86 /define:FAKE /nostdlib /noconfig "/reference:$framework\v2.0.50727\mscorlib.dll" "/reference:$framework\v2.0.50727\System.dll" "/reference:$xna" "/out:$r\MarketTest.exe" "$r\MarketTest.cs" "$r\MarketMethods.cs"
    if ($LASTEXITCODE) {throw "Matrix capture build failed"}
    & "$r\MarketTest.exe" | Set-Content -Encoding ASCII "$r\matrix3market.txt"
    if ($LASTEXITCODE) {throw "XNA matrix capture failed"}
    uv run --no-project --offline --with numpy --with pillow python -B "$r\marketcheck.py"
    if ($LASTEXITCODE) {throw "Geometry checks failed"}
} finally {
    Pop-Location
}

