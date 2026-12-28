param()
$ErrorActionPreference="Stop"
$r = $PSScriptRoot
$m = (Resolve-Path "$r\..\..").Path
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    $sky = Get-Content -LiteralPath "$m\src\SkyBackground.cs" -Encoding UTF8 -Raw
    if ($sky.Contains("HIGHLANDS_COAST")) {
        git apply --reverse --check "$r\Ocean.diff"
    } else {
        git apply --check "$r\Ocean.diff"
    }
    if ($LASTEXITCODE) {throw "Patch does not match the current source"}
    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"

    & "$compiler" /nologo /target:library /platform:x86 "/reference:$xna" "/reference:$xnaGame" "/reference:.\Magicka.exe.before_firstperson_v11042" "/reference:.\PolygonHead.dll" "/reference:.\JigLibX.dll" "/reference:.\XNAnimation.dll" "/out:$r\OceanLink.dll" "$r\SkyBackground.cs" "$r\OfflineHooks.cs" "$m\src\RenderResourceSlot.cs" "$m\src\SceneEnclosureSource.cs"
    if ($LASTEXITCODE) {throw "Isolated sky C# 2.0 link failed"}
    & "$compiler" /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$r\ShaderCheck.exe" "$r\ShaderCheck.cs"
    if ($LASTEXITCODE) {throw "Shader test build failed"}
    & "$r\ShaderCheck.exe" "$r\SkyBackground.cs"
    if ($LASTEXITCODE) {throw "HLSL check failed"}
    $code = Get-Content -LiteralPath "$r\SkyBackground.cs" -Encoding UTF8 -Raw
    $methods = $code.IndexOf("internal static bool ShouldDraw(")
    $end = $code.IndexOf("// Injected at Scene.DrawAdditive")
    if ($methods -lt 0 -or $end -le $methods) {throw "Projection functions not found"}
    $probe = "using Microsoft.Xna.Framework;namespace MagickaFirstPerson { internal class SkyBackground {" + $code.Substring($methods, $end-$methods) + "}}"
    Set-Content -LiteralPath "$r\SkyMath.cs" -Encoding UTF8 -Value $probe
    & "$compiler" /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$r\Projection.exe" "$r\SkyMath.cs" "$m\research\runtime_mesh\SkyBackground.Tests.cs"
    if ($LASTEXITCODE) {throw "Projection test build failed"}
    & "$r\Projection.exe"
    if ($LASTEXITCODE) {throw "Projection regression failed"}
    & "$compiler" /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$r\WaterProbe.exe" "$r\WaterProbe.cs"
    if ($LASTEXITCODE) {throw "Native payload probe build failed"}
    & "$r\WaterProbe.exe" ".\Content\Levels\Highlands\hl_s1.xnb" "4150647" ".\Content\Levels\Textures\Liquids\WaterNormals_0.xnb" "$r\w.dat"
    if ($LASTEXITCODE) {throw "Water geometry read failed"}
    uv run --no-project --offline --with numpy --with pillow python -B "$r\check.py"
    if ($LASTEXITCODE) {throw "Geometry checks failed"}
} finally {
    if (Test-Path -LiteralPath "$r\w.dat") {Remove-Item -LiteralPath "$r\w.dat"}
    Pop-Location
}

