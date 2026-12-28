# Tests isolated view-model math on installed XNBs, never builds or runs the mod/game.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-ScytheCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work

    $staged=Join-Path $work 'FirstPersonMod\src'
    New-Item -ItemType Directory -Path $staged | Out-Null
    Copy-Item -LiteralPath "$mod\src\NativeHandsCandidate.cs" -Destination $staged
    $path=Join-Path $staged 'NativeHandsCandidate.cs'
    $hands=Get-Content -LiteralPath $path -Raw -Encoding UTF8
    if ($hands.Contains('static Matrix OrientScythe(')) {
        & git -C "$work" apply -R --whitespace=error-all "$root\Scythe.diff"
        Assert-ScytheCommand 'Reverse already integrated diff on copy only'
    }
    & git -C "$work" apply --whitespace=error-all "$root\Scythe.diff"
    Assert-ScytheCommand 'Apply diff to isolated copy'
    $hands=Get-Content -LiteralPath $path -Raw -Encoding UTF8
    Write-Output 'Source = staged copy + Scythe.diff'
    if ($hands -notmatch 'grip\.Translation = staffVisual\.Translation;\s+staffVisual = OrientScythe\(staff\.Name, staffVisual, grip, projection\.M11\);\s+leftView = sLeft\.GripSpace \* grip;\s+RememberTip\(avatar,staff,staffVisual,projection\);') {throw 'Unexpected scythe integration'}
    if ([regex]::Matches($hands, 'OrientScythe\(').Count -ne 2) {throw 'Unexpected OrientScythe call count'}
    $probe=Get-Content -LiteralPath "$root\ScytheProbe.cs" -Raw -Encoding UTF8
    foreach($name in @('AimAxis','OrientScythe','HeldItem')) {
        $code=[regex]::Match($hands,'(?ms)^        private static Matrix '+$name+'\(.+?^        \}')
        if (!$code.Success) {throw "Missing $name"}
        $probe=$probe.Replace('// TEST_'+$name,$code.Value)
    }
    Set-Content -LiteralPath "$work\ScytheProbe.cs" -Value $probe -Encoding UTF8

    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    & $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /main:BladeProbe "/reference:$xna" "/out:$work\Probe.exe" "$work\ScytheProbe.cs" "$mod\research\r13_chill\BladeData.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs" "$mod\src\SwordStroke.cs" "$mod\src\NativeFirstPersonAnimation.cs"
    Assert-ScytheCommand 'Compile XNB and pose tests'
    Set-Content -LiteralPath "$work\Probe.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    & "$work\Probe.exe" "$game\Content" $root
    Assert-ScytheCommand 'Run checks'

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
