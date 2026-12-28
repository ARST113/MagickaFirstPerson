# Isolated camera checks on R15a. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-SpireCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $staged=Join-Path $work 'FirstPersonMod'
    New-Item -ItemType Directory -Path "$staged\src","$staged\tools" | Out-Null
    $base="$mod\research\r13_run\R15a-sources"
    Copy-Item -LiteralPath "$base\RuntimeHooks.cs" -Destination "$staged\src"
    & git -C "$work" apply --whitespace=error-all "$root\SpireView.diff"
    Assert-SpireCommand 'Apply diff on separate R15a text copy'
    $source=Get-Content "$staged\src\RuntimeHooks.cs" -Raw
    $turn=[regex]::Match($source,'(?ms)^        internal static float CutsceneTurn\(.*?^        \}')
    $frame=[regex]::Match($source,'(?ms)^        private static class SpireView.*?^        \}')
    if(!$turn.Success -or !$frame.Success -or
       $source.IndexOf('SpireView.Resume(current, avatar);') -lt $source.IndexOf('sPausedAvatar = null;') -or
       $source.IndexOf('SpireView.Resume(current, avatar);') -gt $source.IndexOf('sInputAllowedAtStart = true;') -or
       $source.IndexOf('SpireView.Frame(state, ref position, ref shot, deltaTime);') -lt $source.IndexOf('FrameCutscene(state, fpsCamera, ref position, deltaTime, ref shot);')){ throw "Missing or misplaced camera hooks" }
    if ($frame.Value -match 'CollisionEnabled|\.Position\s*=|\.Movement\s*=|\.Direction\s*=|Teleport|ChangeScene\(') { throw 'Unexpected gameplay write' }
    Set-Content -LiteralPath "$work\Probe.cs" -Encoding UTF8 -Value ((Get-Content "$root\Probe.cs" -Raw).Replace('// INSERT_RUNTIME',$turn.Value + [Environment]::NewLine + $frame.Value))
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $polygon="$game\PolygonHead.dll.before_firstperson_v11042"
    & $compiler /nologo /target:library /platform:x86 /define:API /nowarn:0649,0414 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$polygon" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/out:$work\API.dll" "$work\Probe.cs"
    Assert-SpireCommand 'Isolated hook against .NET 2 stock API'
    Write-Output 'PASS isolated .NET 2 camera class against stock game metadata'
    & $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\Probe.exe" "$work\Probe.cs"
    Assert-SpireCommand 'Compile simulation'
    & "$work\Probe.exe"
    Assert-SpireCommand 'Run camera lifecycle tests'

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
