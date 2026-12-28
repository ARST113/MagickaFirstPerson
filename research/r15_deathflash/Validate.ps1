# R15r source copy only. Never executes Magicka, its patcher or the compiled library.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$base="$mod\research\r13_run\R15r-sources"
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $src=Join-Path $work 'FirstPersonMod\src'
    New-Item -ItemType Directory -Path $src | Out-Null
    foreach($file in Get-ChildItem "$base" -Filter '*.cs' | Where-Object {$_.Name -notin 'PatchMagicka.cs','PatchPolygonHead.cs'}){
        Copy-Item -LiteralPath $file.FullName -Destination $src
    }
    $tools=Join-Path $work 'FirstPersonMod\tools'
    New-Item -ItemType Directory -Path $tools | Out-Null
    Copy-Item -LiteralPath "$base\PatchMagicka.cs" -Destination $tools
    & git -C "$work" apply --whitespace=error-all "$root\DeathRing.diff"
    if($LASTEXITCODE){throw 'Isolated diff failed'}
    $fw="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$fw\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $core=Join-Path (Get-Item 'Env:ProgramFiles(x86)').Value 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $files=@(Get-ChildItem "$src\*.cs"|ForEach-Object {$_.FullName})
    & $compiler /nologo /target:library /platform:x86 /define:R7_NATIVE_RENDER_PROBE /reference:System.Drawing.dll /nowarn:0649 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$game\PolygonHead.dll" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/reference:$core" "/out:$work\Isolated.dll" @files
    if($LASTEXITCODE){throw 'Isolated compile failed'}
    Write-Output 'PASS R15r copy, patch application, CLR 2 x86, stock game/XNA 3.1 references'
    $hooks=Get-Content -LiteralPath "$src\RuntimeHooks.cs" -Encoding UTF8 -Raw
    $gate=[regex]::Match($hooks,'(?ms)^        private static WeakReference sWeatherRoom, sDeathRingRoom;.*?^        public static float WeatherBrightness\(float stock\).*?^        \}')
    if(!$gate.Success){throw 'Missing pulse hooks'}
    $part=(Get-Content "$root\RingProbe.cs" -Raw -Encoding UTF8).Replace('// INSERT_HOOK',$gate.Value)
    [IO.File]::WriteAllText("$work\Probe.cs",$part)
    & $compiler /nologo /target:exe /platform:x86 /nowarn:0649,0414 "/out:$work\Probe.exe" "$work\Probe.cs"
    if($LASTEXITCODE){throw 'Isolated test compile failed'}
    & "$work\Probe.exe"
    if($LASTEXITCODE){throw 'Brightness tests failed'}
    $compiler4="$fw\v4.0.30319\csc.exe"
    foreach ($assembly in 'Mono.Cecil.dll','Mono.Cecil.Rocks.dll') {Copy-Item -LiteralPath "$mod\tools\cecil\lib\net40\$assembly" -Destination $work}
    $patcher=(Get-Content "$tools\PatchMagicka.cs" -Raw -Encoding UTF8).Replace('internal static class PatchMagicka','internal static partial class PatchMagicka')
    [IO.File]::WriteAllText("$work\PatcherProbe.cs",$patcher)
    & $compiler4 /nologo /target:exe /platform:x86 /main:RingProbe "/reference:$work\Mono.Cecil.dll" "/reference:$work\Mono.Cecil.Rocks.dll" "/out:$work\ILProbe.exe" "$work\PatcherProbe.cs" "$root\ILProbe.cs"
    if($LASTEXITCODE){throw 'Metadata test compile failed'}
    & "$work\ILProbe.exe" $stock "$work\Isolated.dll"
    if($LASTEXITCODE){throw 'Metadata checks failed'}
} finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    if(Test-Path -LiteralPath $work -PathType Container){
        $resolved=(Resolve-Path -LiteralPath $work).ProviderPath
        if($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
           [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$'){
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
