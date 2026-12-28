# Standalone offline terrain and lighting survey. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-LavaCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $decoder=[IO.File]::ReadAllText("$mod\research\r8_native_collision_all\r8_fail3_decode_20261124\SequentialLevelModelDecoder.cs")
    $decoder=$decoder.Replace("internal static class SequentialLevelModelDecoder","internal static partial class SequentialLevelModelDecoder")
    Set-Content -LiteralPath "$work\Decoder.cs" -Encoding UTF8 -Value $decoder
    & $compiler /nologo /target:exe /platform:x86 /optimize /main:LavaProgram "/out:$work\Survey.exe" "$root\Survey.cs" "$work\Decoder.cs" "$mod\rebuild_all\enclosures\auto_eye_clearance_preflight\SourceXnb.cs"
    Assert-LavaCommand 'Compile standalone reader'
    Set-Content -LiteralPath "$work\Survey.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    $levels=@("$game\Content\Levels\Ruins\ru_s5.xnb","$game\Content\Levels\Ruins\ru_s6BF.xnb")
    & "$work\Survey.exe" $root @levels
    Assert-LavaCommand 'Read level models'
    $d=[IO.File]::ReadAllText("$mod\rebuild_all\textures\XnbTextureDecode.cs")
    $d=$d.Replace("    sealed class Texture","    internal sealed class Texture").Replace("    static Texture ReadTexture(","    internal static Texture ReadTexture(")
    Set-Content "$work\TextureDecode.cs" -Value $d -Encoding UTF8
    & $compiler /nologo /target:exe /platform:x86 /optimize /reference:System.Drawing.dll /main:Rock "/out:$work\Rock.exe" "$root\Rock.cs" "$work\TextureDecode.cs"
    Assert-LavaCommand 'Compile texture statistics'
    Copy-Item -LiteralPath "$work\Survey.exe.config" -Destination "$work\Rock.exe.config"
    & "$work\Rock.exe" "$game\Content\Levels\Textures\Surface\Nature\Ground\lavarock00_0.xnb" "$game\Content\Levels\Textures\Surface\Nature\Rock\cliff03_0.xnb"
    Assert-LavaCommand 'Read textures'

}
finally {
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
    $env:TMPDIR = $oldTmpDir
    if (Test-Path -LiteralPath $work -PathType Container) {
        $resolved = (Resolve-Path -LiteralPath $work).ProviderPath
        if ($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
            [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
