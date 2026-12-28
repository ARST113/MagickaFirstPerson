# Isolated pulse math, owner gating and stock IL checks. No game entry point or mod build.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-PulseCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work

    $staged=Join-Path $work 'FirstPersonMod'
    New-Item -ItemType Directory -Path "$staged\src","$staged\tools" | Out-Null
    Copy-Item -LiteralPath "$mod\src\RuntimeHooks.cs" -Destination "$staged\src"
    Copy-Item -LiteralPath "$mod\tools\PatchMagicka.cs" -Destination "$staged\tools"
    if(!(Get-Content "$staged\src\RuntimeHooks.cs" -Raw).Contains('void ThunderCastVisual(')){
        & git -C "$work" apply --whitespace=error-all "$root\ThunderCast.diff"
        Assert-PulseCommand 'Apply diff on separate text copy'
    }
    $source=Get-Content "$staged\src\RuntimeHooks.cs" -Raw
    $patcher=Get-Content "$staged\tools\PatchMagicka.cs" -Raw
    $gate=[regex]::Match($source,'(?ms)^        private static string sThunderCast;.*?^        public static void ThunderPulse\(.*?^        \}')
    if(!$gate.Success -or !$patcher.Contains('InstallThunderPulse(original,mod);') -or !$patcher.Contains('VerifyAim(verified,ThunderType,"Execute",3,"ThunderPulse",1);')){throw 'Missing hook'}
    Set-Content -LiteralPath "$work\RuntimeProbe.cs" -Encoding UTF8 -Value ((Get-Content "$root\CastProbe.cs" -Raw).Replace('// INSERT_RUNTIME',$gate.Value))
    $patch=@([regex]::Match($patcher,'(?m)^    private const string ThunderType = [^\r\n]+').Value)
    $patch+=[regex]::Match($patcher,'(?m)^    private const string CastEffectType = [^\r\n]+').Value
    foreach($name in 'GetMethod','GetHook','EnsureUnmodified','AimCall','AimField','AimMode','VerifyAim','InstallThunderPulse','InstallThunderCast'){
        $piece=[regex]::Match($patcher,'(?ms)^    private static \w+ '+$name+'\(.+?^    \}')
        if(!$piece.Success){throw "Missing $name"}
        $patch+=$piece.Value
    }
    Set-Content -LiteralPath "$work\ILProbe.cs" -Encoding UTF8 -Value ((Get-Content "$root\CastIL.cs" -Raw).Replace('// INSERT_PATCH',($patch -join [Environment]::NewLine)))
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $compiler4="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $polygon="$game\PolygonHead.dll.before_firstperson_v11042"
    $code=Get-Content "$mod\research\r13_chill\BladeData.cs" -Raw
    $payload=[regex]::Match($code,'(?ms)^    static byte\[\] Payload\(.*?^    \}').Value
    (Get-Content "$root\SpellScanner.cs" -Raw).Replace('// PAYLOAD',$payload)|Set-Content "$work\SpellScanner.cs" -Encoding UTF8
    & $compiler4 /nologo /target:exe /platform:x86 "/out:$work\SpellScanner.exe" "$work\SpellScanner.cs"
    Assert-PulseCommand 'Compile XNB metadata test'
    Set-Content -LiteralPath "$work\SpellScanner.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    & "$work\SpellScanner.exe" "$game\Content\Data\Characters\Wizard.xnb" "$game\Content\Models\Characters\Wizard\wizard_animation_0.xnb"
    Assert-PulseCommand 'Verify clip and effect timing'
    & $compiler /nologo /target:library /platform:x86 /define:API /nowarn:0649 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$polygon" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/out:$work\API.dll" "$work\RuntimeProbe.cs"
    Assert-PulseCommand 'Isolated hook against .NET 2 stock API'
    Write-Output 'PASS isolated .NET 2 runtime hook against stock game metadata'
    Copy-Item -LiteralPath $polygon -Destination "$work\PolygonHead.dll"
    Set-Content -LiteralPath "$work\Gate.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    & $compiler4 /nologo /target:exe /platform:x86 "/reference:$xna" "/reference:$work\PolygonHead.dll" "/out:$work\Gate.exe" "$work\RuntimeProbe.cs"
    Assert-PulseCommand 'Compile simulation'
    & "$work\Gate.exe" "$game\Content\Effects\Spells\Magicks"
    Assert-PulseCommand 'Check timer and gates'
    foreach ($assembly in 'Mono.Cecil.dll','Mono.Cecil.Rocks.dll') {Copy-Item -LiteralPath "$mod\tools\cecil\lib\net40\$assembly" -Destination $work}
    & $compiler4 /nologo /target:exe /platform:x86 "/reference:$work\Mono.Cecil.dll" "/reference:$work\Mono.Cecil.Rocks.dll" "/out:$work\ILProbe.exe" "$work\ILProbe.cs"
    Assert-PulseCommand 'Compile metadata checks'
    & "$work\ILProbe.exe" $stock "$work\API.dll"
    Assert-PulseCommand 'Check hook order on stock IL in memory'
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
