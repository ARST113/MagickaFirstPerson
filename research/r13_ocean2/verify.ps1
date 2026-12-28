param()
$ErrorActionPreference="Stop"
$r = $PSScriptRoot
$m = (Resolve-Path "$r\..\..").Path
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    $sky = Get-Content -LiteralPath "$m\src\SkyBackground.cs" -Encoding UTF8 -Raw
    if ($sky.Contains("HIGHLANDS_AIRSHIP")) {
        git apply --reverse --check "$r\FlightSea.diff"
    } else {
        git apply --check "$r\FlightSea.diff"
    }
    if ($LASTEXITCODE) {throw "Patch does not match the current source"}
    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"

    & "$compiler" /nologo /target:library /platform:x86 "/reference:$xna" "/reference:$xnaGame" "/reference:.\Magicka.exe.before_firstperson_v11042" "/reference:.\PolygonHead.dll" "/reference:.\JigLibX.dll" "/reference:.\XNAnimation.dll" "/out:$r\OceanLink.dll" "$r\SkyBackground.cs" "$m\research\r13_ocean\OfflineHooks.cs" "$m\src\RenderResourceSlot.cs" "$m\src\SceneEnclosureSource.cs"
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
    & "$compiler" /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$r\WaterProbe.exe" "$m\research\r13_ocean\WaterProbe.cs"
    if ($LASTEXITCODE) {throw "Native payload probe build failed"}
    & "$r\WaterProbe.exe" ".\Content\Levels\Highlands\hl_s1.xnb" "4150647" ".\Content\Levels\Textures\Liquids\WaterNormals_0.xnb" "$r\coast.dat"
    if ($LASTEXITCODE) {throw "Water geometry read failed"}
    foreach ($offset in @(1230912,5493588)) {
        & "$r\WaterProbe.exe" ".\Content\Levels\Highlands\hl_s2.xnb" "$offset" ".\Content\Levels\Textures\Liquids\WaterNormals_0.xnb" "$r\w$offset.dat"
        if ($LASTEXITCODE) {throw "Airship water geometry read failed"}
    }
    & "$compiler" /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$r\AirMotion.exe" "$r\AirMotion.cs"
    if ($LASTEXITCODE) {throw "Motion probe failed"}
    & "$r\AirMotion.exe" ".\Content\Levels\Highlands\hl_s2.xnb" | Set-Content "$r\anim.txt" -Encoding ASCII
    if ($LASTEXITCODE) {throw "Airship frames read failed"}
    [void][System.Reflection.Assembly]::LoadFrom("$m\tools\Mono.Cecil.dll")
    $mg = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path .\Magicka.exe.before_firstperson_v11042).Path)
    $type = $mg.MainModule.GetType("Magicka.Levels.Water")
    $field = $type.Fields | Where-Object {$_.Name -eq "mRenderData"}
    $frame = $type.NestedTypes | Where-Object {$_.Name -eq "RenderData"}
    $material = $frame.Fields | Where-Object {$_.Name -eq "mMaterial" -and $_.IsPublic}
    $time = $frame.Fields | Where-Object {$_.Name -eq "mTime" -and $_.IsPublic}
    if ($field.FieldType.FullName -ne "Magicka.Levels.Water/RenderData[]" -or
        $material.FieldType.FullName -ne "PolygonHead.Effects.RenderDeferredLiquidMaterial" -or
        $time.FieldType.FullName -ne "System.Single") {throw "Channel layout mismatch"}
    Write-Output "Verified per-channel frame fields in the installed native assembly"
    uv run --no-project --offline --with numpy --with pillow python -B "$r\check.py"
    if ($LASTEXITCODE) {throw "Geometry checks failed"}
} finally {
    foreach ($temporary in @("$r\coast.dat","$r\w1230912.dat","$r\w5493588.dat","$r\anim.txt")) {
        if (Test-Path -LiteralPath $temporary) {Remove-Item -LiteralPath $temporary}
    }
    Pop-Location
}

