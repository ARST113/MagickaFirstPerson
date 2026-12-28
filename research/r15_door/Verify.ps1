# R15n source copy only. Never executes Magicka, its patcher or the compiled library.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$base="$mod\research\r13_run\R15n-sources"
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $src=Join-Path $work 'FirstPersonMod\src'
    New-Item -ItemType Directory -Path $src | Out-Null
    foreach($file in Get-ChildItem "$base" -Filter '*.cs' | Where-Object {$_.Name -ne 'PatchMagicka.cs'}){
        Copy-Item -LiteralPath $file.FullName -Destination $src
    }
    $tools=Join-Path $work 'FirstPersonMod\tools'
    New-Item -ItemType Directory -Path $tools | Out-Null
    Copy-Item -LiteralPath "$base\PatchMagicka.cs" -Destination $tools
    & git -C "$work" apply --whitespace=error-all "$root\Door.diff"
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
    Write-Output 'PASS R15n copy, patch application, CLR 2 x86, stock game/XNA 3.1 references'
    $hooks=Get-Content -LiteralPath "$src\RuntimeHooks.cs" -Encoding UTF8 -Raw
    $gate=[regex]::Match($hooks,'(?ms)^        public static Vector3 DoorReachPoint\(.*?^        \}')
    if(!$gate.Success){throw 'Missing projected point'}
    function Write-VectorLiteral($v) {
        $nums=@($v.x,$v.y,$v.z) | ForEach-Object {([single]$_).ToString('R',[Globalization.CultureInfo]::InvariantCulture)+'f'}
        return 'new Vector3('+($nums -join ',')+')'
    }
    $captures=''
    foreach($n in 13..23){
        $sample=Get-Content "$mod\research\r13_run\live-27432\moorN$n-state.json" -Raw -Encoding UTF8 | ConvertFrom-Json
        $pos=Write-VectorLiteral $sample.camera.position
        $dir=Write-VectorLiteral $sample.camera.direction
        $player=Write-VectorLiteral $sample.player.position
        $captures+="player[$n]=$player;ray[$n]=new Segment($pos,$dir*100f);"
    }
    $part=(Get-Content "$root\ReachProbe.cs" -Raw -Encoding UTF8).Replace('// INSERT_HOOK',$gate.Value).Replace('// CAPTURES',$captures)
    [IO.File]::WriteAllText("$work\Probe.cs",$part)
    Copy-Item -LiteralPath "$game\JigLibX.dll" -Destination $work
    & $compiler /nologo /target:exe /platform:x86 /nowarn:0649,0414 "/reference:$xna" "/reference:$work\JigLibX.dll" "/out:$work\Probe.exe" "$work\Probe.cs"
    if($LASTEXITCODE){throw 'Isolated test compile failed'}
    & "$work\Probe.exe"
    if($LASTEXITCODE){throw 'Door reach regression failed'}
    $compiler4="$fw\v4.0.30319\csc.exe"
    foreach ($assembly in 'Mono.Cecil.dll','Mono.Cecil.Rocks.dll') {Copy-Item -LiteralPath "$mod\tools\cecil\lib\net40\$assembly" -Destination $work}
    $patcher=(Get-Content "$tools\PatchMagicka.cs" -Raw -Encoding UTF8).Replace('internal static class PatchMagicka','internal static partial class PatchMagicka')
    [IO.File]::WriteAllText("$work\PatcherProbe.cs",$patcher)
    & $compiler4 /nologo /target:exe /platform:x86 /main:DoorProbe "/reference:$work\Mono.Cecil.dll" "/reference:$work\Mono.Cecil.Rocks.dll" "/out:$work\ILProbe.exe" "$work\PatcherProbe.cs" "$root\ILProbe.cs"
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
