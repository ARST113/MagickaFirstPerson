param([string]$Variant='Proposed')
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    $source="$r\$Variant.cs"

    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnaGame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $hooks="namespace MagickaFirstPerson { internal static class RuntimeHooks { internal const float EnclosureEmissive = 0.075f; public static bool RenderActive {get{return true;}} } internal static class LevelGeometryOverlay { internal static bool HasRoom(Magicka.Levels.GameScene level, PolygonHead.DataChannel channel){return true;} } }"
    Set-Content -LiteralPath "$r\Stub.cs" -Encoding ASCII -Value $hooks
    & "$compiler" /nologo /target:library /platform:x86 "/reference:$xna" "/reference:$xnaGame" "/reference:.\Magicka.exe.before_firstperson_v11042" "/reference:.\PolygonHead.dll" "/reference:.\JigLibX.dll" "/reference:.\XNAnimation.dll" "/out:$r\SceneLink$Variant.dll" "$r\Stub.cs" 'FirstPersonMod\src\CastleRuins.cs' "FirstPersonMod\src\CastleMarsh.cs" $source 'FirstPersonMod\src\CastleHallWalls.cs' 'FirstPersonMod\src\SceneEnclosureSource.cs'
    if ($LASTEXITCODE){throw "C# 2.0 isolated compile failed"}
    Write-Output 'Isolated CastleDungeon with CastleRuins, CastleMarsh, CastleHallWalls and SceneEnclosureSource compiles against game/XNA 3.1.'
} finally {Pop-Location}



