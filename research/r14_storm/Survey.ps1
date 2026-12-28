# Standalone offline shader-parameter survey. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-StormCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    & $compiler /nologo /target:exe /platform:x86 "/out:$work\ShaderInfo.exe" "$root\ShaderInfo.cs"
    Assert-StormCommand 'Compile XNA metadata check'
    Set-Content -LiteralPath "$work\ShaderInfo.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    $s="$game\Content\Shaders"
    & "$work\ShaderInfo.exe" "$s\FogEffect.xnb" "$s\ClearEffect.xnb" "$s\RestoreDepthEffect.xnb" "$s\SkyMapEffect.xnb" "$s\BasicPostProcessingEffect.xnb"
    Assert-StormCommand 'Inspect fog, clear, restore, map'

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
