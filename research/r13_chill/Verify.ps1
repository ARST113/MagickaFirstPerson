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
    if(!(Get-Content "$staged\SwordStroke.cs" -Raw).Contains('static SwordStroke Chill(')){
        & git -C "$work" apply --whitespace=error-all "$root\Chill.diff"
        Assert-ChillCommand 'Apply diff to isolated text copy'
    }
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $drawSource=Get-Content "$staged\NativeStaffTrial.cs" -Encoding UTF8 -Raw
    $handSource=Get-Content "$staged\NativeHandsCandidate.cs" -Encoding UTF8 -Raw
    if (($drawSource -notmatch 'part.ChillEdge && device.RenderState.ColorWriteChannels != ColorWriteChannels.None') -or
        ($drawSource -notmatch 'part.ChillEdge = IsChillEdge\(originalItem.Name, mesh.Name, meshPart,\s+sourceEffect.DiffuseTexture0\);') -or
        ([regex]::Matches($handSource,'BladeMotion\(weapon,').Count -ne 3)) {throw 'Chill hooks missing'}
    $snippets=foreach($signature in 'private static bool IsChillEdge','private void DrawChill','private static SwordStroke BladeMotion'){
        $source=if($signature -match 'BladeMotion'){$handSource}else{$drawSource}
        $code=[regex]::Match($source,'(?ms)^        '+[regex]::Escape($signature)+'\(.*?^        \}')
        if(!$code.Success){throw "Missing $signature"}
        $code.Value
    }
    $probe=(Get-Content "$root\DrawProbe.cs" -Raw).Replace('// METHODS',($snippets -join [Environment]::NewLine))
    Set-Content -LiteralPath "$work\DrawProbe.cs" -Value $probe -Encoding UTF8
    $compiler35="$env:WINDIR\Microsoft.NET\Framework\v3.5\csc.exe"
    & $compiler35 /nologo /target:library /define:API /nowarn:0649 /platform:x86 "/reference:$xna" "/reference:$game\Magicka.exe.before_firstperson_v11042" "/reference:$game\JigLibX.dll" "/reference:$game\PolygonHead.dll.before_firstperson_v11042" "/out:$work\DrawProbe.dll" "$work\DrawProbe.cs" "$staged\SwordStroke.cs"
    Assert-ChillCommand 'Compile XNA 3.1 signatures'
    & $compiler35 /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\DrawProbe.exe" "$work\DrawProbe.cs" "$staged\SwordStroke.cs"
    Assert-ChillCommand 'Compile draw fixture'
    & "$work\DrawProbe.exe"
    Assert-ChillCommand 'Check draw ranges'
    & $compiler35 /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\Baseline.exe" "$mod\research\r13_spear\SwordStroke.Tests.cs" "$staged\SwordStroke.cs"
    Assert-ChillCommand 'Compile sword regression'
    & "$work\Baseline.exe"
    Assert-ChillCommand 'Check original sword behaviour'
    & $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /main:BladeProbe "/reference:$xna" "/out:$work\Probe.exe" "$root\BladeData.cs" "$root\BladeProbe.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs" "$staged\SwordStroke.cs" "$mod\src\NativeFirstPersonAnimation.cs"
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
