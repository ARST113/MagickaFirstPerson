# Tests isolated view-model math on installed XNBs, never builds or runs the mod/game.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-ChillCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $staged=Join-Path $work 'FirstPersonMod\src'
    New-Item -ItemType Directory -Path $staged | Out-Null
    foreach($name in 'NativeHandsCandidate.cs','SwordStroke.cs','NativeStaffTrial.cs'){
        Copy-Item -LiteralPath "$mod\src\$name" -Destination $staged
    }
    if(!(Get-Content "$staged\SwordStroke.cs" -Raw).Contains('static SwordStroke LongBlade(')){
        & git -C "$work" apply --whitespace=error-all "$root\LongBlades.diff"
        Assert-ChillCommand 'Apply diff to isolated text copy'
    }
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $handSource=Get-Content "$staged\NativeHandsCandidate.cs" -Encoding UTF8 -Raw
    $code=[regex]::Match($handSource,'(?ms)^        private static SwordStroke BladeMotion\(.*?^        \}')
    if(!$code.Success){throw "Missing BladeMotion"}
    $probe=(Get-Content "$root\LongProbe.cs" -Raw).Replace('// BLADE_MOTION',$code.Value)
    Set-Content -LiteralPath "$work\LongProbe.cs" -Value $probe -Encoding UTF8
    & $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /main:BladeProbe "/reference:$xna" "/out:$work\Probe.exe" "$root\BladeData.cs" "$work\LongProbe.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs" "$staged\SwordStroke.cs" "$mod\src\NativeFirstPersonAnimation.cs"
    Assert-ChillCommand 'Compile XNB and pose tests'
    Set-Content -LiteralPath "$work\Probe.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    & "$work\Probe.exe" "$game\Content" $root
    Assert-ChillCommand 'Run checks'

} finally {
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
