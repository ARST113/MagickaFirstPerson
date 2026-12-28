# Tests the isolated timing decision and in-memory renderer order, never builds or runs the mod/game.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-TimeWarpCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $staged=Join-Path $work 'FirstPersonMod'
    New-Item -ItemType Directory -Path "$staged\src","$staged\tools" | Out-Null
    Copy-Item -LiteralPath "$mod\src\RuntimeHooks.cs" -Destination "$staged\src"
    Copy-Item -LiteralPath "$mod\tools\PatchPolygonHead.cs" -Destination "$staged\tools"
    if(!(Get-Content "$staged\src\RuntimeHooks.cs" -Raw).Contains('bool DrawSlowViewmodel(')){
        & git -C "$work" apply --whitespace=error-all "$root\TimeWarp.diff"
        Assert-TimeWarpCommand 'Apply diff on separate text copy'
    }
    $source=Get-Content "$staged\src\RuntimeHooks.cs" -Raw
    $patcher=Get-Content "$staged\tools\PatchPolygonHead.cs" -Raw
    $gate=[regex]::Match($source,'(?ms)^        public static bool DrawSlowViewmodel\(.*?^        \}')
    $patch=[regex]::Match($patcher,'(?ms)^    private static void PatchIndoorFill\(.*?^    \}')
    if(!$gate.Success -or !$patch.Success){throw 'Missing hook'}
    Set-Content -LiteralPath "$work\ViewmodelProbe.cs" -Encoding UTF8 -Value ((Get-Content "$root\ViewmodelProbe.cs" -Raw).Replace('// INSERT_RUNTIME',$gate.Value))
    Set-Content -LiteralPath "$work\ILProbe.cs" -Encoding UTF8 -Value ((Get-Content "$root\ILProbe.cs" -Raw).Replace('// INSERT_PATCH',$patch.Value))
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $compiler4="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $polygon="$game\PolygonHead.dll.before_firstperson_v11042"
    & $compiler /nologo /target:library /platform:x86 /define:API "/reference:$xna" "/reference:$stock" "/reference:$polygon" "/reference:$game\JigLibX.dll" "/out:$work\API.dll" "$work\ViewmodelProbe.cs"
    Assert-TimeWarpCommand 'Check isolated signature against original .NET 2 and XNA'
    & $compiler /nologo /target:exe /platform:x86 "/out:$work\Gate.exe" "$work\ViewmodelProbe.cs"
    Assert-TimeWarpCommand 'Compile simulation'
    & "$work\Gate.exe"
    Assert-TimeWarpCommand 'Check simulated frames'
    foreach ($assembly in 'Mono.Cecil.dll','Mono.Cecil.Rocks.dll') {Copy-Item -LiteralPath "$mod\tools\$assembly" -Destination $work}
    & $compiler4 /nologo /target:exe /platform:x86 "/reference:$work\Mono.Cecil.dll" "/reference:$work\Mono.Cecil.Rocks.dll" "/out:$work\ILProbe.exe" "$work\ILProbe.cs"
    Assert-TimeWarpCommand 'Compile metadata checks'
    & "$work\ILProbe.exe" $stock $polygon "$work\API.dll"
    Assert-TimeWarpCommand 'Check hook order on stock IL in memory'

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
