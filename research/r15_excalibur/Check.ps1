# Tests isolated view-model math on installed XNBs, never builds or runs the mod/game.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-StoneCommand([string]$phase) {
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
    if(!(Get-Content "$staged\SwordStroke.cs" -Raw).Contains('static SwordStroke Excalibur(')){
        & git -C "$work" apply --whitespace=error-all "$root\Excalibur.diff"
        Assert-StoneCommand 'Apply diff to isolated text copy'
    }
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $handSource=Get-Content "$staged\NativeHandsCandidate.cs" -Encoding UTF8 -Raw
    $code=[regex]::Match($handSource,'(?ms)^        private static SwordStroke BladeMotion\(.*?^        \}')
    if(!$code.Success){throw "Missing BladeMotion"}
    $probe=(Get-Content "$root\Probe.cs" -Raw).Replace('// BLADE_MOTION',$code.Value)
    Set-Content -LiteralPath "$work\Probe.cs" -Value $probe -Encoding UTF8
    & $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /main:BladeProbe "/reference:$xna" "/out:$work\Probe.exe" "$mod\research\r13_chill\BladeData.cs" "$work\Probe.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs" "$staged\SwordStroke.cs" "$mod\src\NativeFirstPersonAnimation.cs"
    Assert-StoneCommand 'Compile XNB and pose tests'
    Set-Content -LiteralPath "$work\Probe.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    & "$work\Probe.exe" "$game\Content" $root
    Assert-StoneCommand 'Run checks'
    Copy-Item -LiteralPath "$mod\research\r13_hammer\warhammer_0.bin" -Destination $work
    Push-Location -LiteralPath $work
    try {
        foreach ($suite in 'Sword','Hammer') {
            $test = if ($suite -eq 'Sword') {"$mod\research\r12_sword\SwordStroke.Tests.cs"} else {"$mod\research\r13_hammer\HammerTest.cs"}
            & $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\$suite.exe" "$staged\SwordStroke.cs" $test
            Assert-StoneCommand "Compile $suite regression"
            Copy-Item -LiteralPath "$work\Probe.exe.config" -Destination "$work\$suite.exe.config"
            & "$work\$suite.exe"
            Assert-StoneCommand "Run $suite regression"
            Write-Output "PASS $suite regression"
        }
    } finally { Pop-Location }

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
