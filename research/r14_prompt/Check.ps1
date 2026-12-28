# Standalone offline interaction tests. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-PromptCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $staged=Join-Path $work 'FirstPersonMod'
    New-Item -ItemType Directory -Path "$staged\src","$staged\tools" | Out-Null
    $base="$mod\research\r13_run\R14h-sources"
    Copy-Item -LiteralPath "$base\RuntimeHooks.cs" -Destination "$staged\src"
    Copy-Item -LiteralPath "$base\PatchMagicka.cs" -Destination "$staged\tools"
    Copy-Item -LiteralPath "$base\FpsButtons.cs" -Destination "$staged\src"
    & git -C "$work" apply --whitespace=error-all "$root\..\r14_storm\BlizzardSky.diff"
    Assert-PromptCommand 'Apply BlizzardSky on R14h copy'
    & git -C "$work" apply --whitespace=error-all "$root\RearTrigger.diff"
    Assert-PromptCommand 'Apply diff on separate R14h text copy'
    $source=Get-Content "$staged\src\RuntimeHooks.cs" -Raw
    $patcher=Get-Content "$staged\tools\PatchMagicka.cs" -Raw
    $gate=[regex]::Match($source,'(?ms)^        public static bool RouteButton\(.*?^        public static bool ResolveRearPress\(.*?^        \}')
    if(!$gate.Success -or !$source.Contains('sRearTrigger = false;') -or !$patcher.Contains('Missing rear trigger guards')){throw 'Missing hook/reset'}
    Set-Content -LiteralPath "$work\PromptProbe.cs" -Encoding UTF8 -Value ((Get-Content "$root\PromptProbe.cs" -Raw).Replace('// INSERT_RUNTIME',$gate.Value))
    $patch=@()
    foreach($name in 'GetMethod','GetHook','EnsureUnmodified','AimCall','AimField','TriggerPicker','InstallInputHooks','InstallNativeMouseRouting','InstallRearTrigger'){
        $piece=[regex]::Match($patcher,'(?ms)^    private static \w+ '+$name+'\(.+?^    \}')
        if(!$piece.Success){throw "Missing $name"}
        $patch+=$piece.Value
    }
    Set-Content -LiteralPath "$work\ILProbe.cs" -Encoding UTF8 -Value ((Get-Content "$root\ILProbe.cs" -Raw).Replace('// INSERT_PATCH',($patch -join [Environment]::NewLine)))
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $compiler4="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    Copy-Item -LiteralPath "$game\JigLibX.dll" -Destination $work
    & $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/reference:$work\JigLibX.dll" "/out:$work\Probe.exe" "$work\PromptProbe.cs" "$staged\src\FpsButtons.cs"
    Assert-PromptCommand 'Compile attack route simulation'
    & "$work\Probe.exe"
    Assert-PromptCommand 'Test interaction picker'
    foreach ($assembly in 'Mono.Cecil.dll','Mono.Cecil.Rocks.dll') {Copy-Item -LiteralPath "$mod\tools\cecil\lib\net40\$assembly" -Destination $work}
    & $compiler4 /nologo /target:exe /platform:x86 "/reference:$work\Mono.Cecil.dll" "/reference:$work\Mono.Cecil.Rocks.dll" "/out:$work\ILProbe.exe" "$work\ILProbe.cs"
    Assert-PromptCommand 'Compile metadata checks'
    & "$work\ILProbe.exe" $stock "$work\Probe.exe"
    Assert-PromptCommand 'Check hook order on stock IL in memory'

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
