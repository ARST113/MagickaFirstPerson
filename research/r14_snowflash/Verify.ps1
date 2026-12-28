$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=(Resolve-Path "$root/../..").Path
$work="$root/check-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
$game=(Resolve-Path "$mod/..").Path
$env:TMP=$env:TEMP=$env:TMPDIR=$work
function Assert-PulseCommand([string]$phase) {if ($LASTEXITCODE -ne 0){throw $phase}}
New-Item -ItemType Directory -Force "$work/FirstPersonMod/src","$work/FirstPersonMod/tools" | Out-Null
Copy-Item "$mod/research/r13_run/R14h-sources/RuntimeHooks.cs" "$work/FirstPersonMod/src" -Force
Copy-Item "$mod/research/r13_run/R14h-sources/PatchMagicka.cs" "$work/FirstPersonMod/tools" -Force
Push-Location $work
git apply --no-index --check "$root/../r14_storm/BlizzardSky.diff"
if($LASTEXITCODE){throw 'prior check'}
git apply --no-index "$root/../r14_storm/BlizzardSky.diff"
if($LASTEXITCODE){throw 'prior patch'}
Pop-Location
$code=Get-Content "$mod/research/r13_chill/BladeData.cs" -Raw
$payload=[regex]::Match($code,'(?ms)^    static byte\[\] Payload\(.*?^    \}').Value
(Get-Content "$root/Scanner.cs" -Raw).Replace('// PAYLOAD',$payload)|Set-Content "$work/Scanner.cs" -Encoding UTF8
$compiler4="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
& $compiler4 /nologo /target:exe /platform:x86 "/out:$work\Scanner.exe" "$work\Scanner.cs"
if($LASTEXITCODE){throw 'metadata test compile'}
Set-Content "$work/Scanner.exe.config" '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
& "$work/Scanner.exe" "$mod/../Content/Data/Characters/Wizard.xnb" "$mod/../Content/Models/Characters/Wizard/wizard_animation_0.xnb"
if($LASTEXITCODE){throw 'metadata test'}

$staged="$work/FirstPersonMod"
Push-Location $staged
try {
 git apply --no-index --check "$root/SnowFlash.diff"
 Assert-PulseCommand 'diff mismatch'
 git apply --no-index "$root/SnowFlash.diff"
 Assert-PulseCommand 'diff failed'
} finally {Pop-Location}
$oldCase="$root/../r14_lighting"
$source=Get-Content "$staged/src/RuntimeHooks.cs" -Raw
$patcher=Get-Content "$staged/tools/PatchMagicka.cs" -Raw
$gate=[regex]::Match($source,'(?ms)^        private static string sThunderCast;.*?^        public static void ThunderPulse\(.*?^        \}')
$probe=(Get-Content "$oldCase/CastProbe.cs" -Raw).Replace('// INSERT_RUNTIME',$gate.Value)
$probe=$probe.Replace('public class Thunderbolt{}','public class Thunderbolt{} public class Blizzard{}').Replace('return hash==17;', 'return hash==17 || hash==896624534;')
$probe=$probe.Replace('Run(args);return 0;', 'Run(args);ValidateSnow(args[0]);return 0;').Replace('        static void ValidateCast(string root)',(Get-Content "$root/Blizzard.inc" -Raw)+[Environment]::NewLine+'        static void ValidateCast(string root)')
$probe | Set-Content "$work/RuntimeProbe.cs" -Encoding UTF8
    $patch=@([regex]::Match($patcher,'(?m)^    private const string ThunderType = [^\r\n]+').Value)
    $patch+=[regex]::Match($patcher,'(?m)^    private const string CastEffectType = [^\r\n]+').Value
    foreach($name in 'GetMethod','GetHook','EnsureUnmodified','AimCall','AimField','AimMode','VerifyAim','InstallThunderPulse','InstallThunderCast'){
        $piece=[regex]::Match($patcher,'(?ms)^    private static \w+ '+$name+'\(.+?^    \}')
        if(!$piece.Success){throw "Missing $name"}
        $patch+=$piece.Value
    }
    Set-Content -LiteralPath "$work\ILProbe.cs" -Encoding UTF8 -Value ((Get-Content "$oldCase\CastIL.cs" -Raw).Replace('// INSERT_PATCH',($patch -join [Environment]::NewLine)))
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $compiler4="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $polygon="$game\PolygonHead.dll.before_firstperson_v11042"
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
