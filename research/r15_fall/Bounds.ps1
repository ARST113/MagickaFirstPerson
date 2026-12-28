$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$TMP0=$env:TMP
$TEMP0=$env:TEMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    Copy-Item "$game\JigLibX.dll" -Destination $work
    & $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/reference:$work\JigLibX.dll" "/out:$work\BoundsProbe.exe" "$root\BoundsProbe.cs"
    if($LASTEXITCODE){throw 'Isolated bounds test failed to compile.'}
    & "$work\BoundsProbe.exe" "$mod\research\r8_native_collision_all\collider_obj_y_up\98986A10062B3F25_mi_s4.obj"
    if($LASTEXITCODE){throw 'Bounds test failed'}
} finally {
    $env:TEMP=$TEMP0
    $env:TMP=$TMP0
    if(Test-Path -LiteralPath $work -PathType Container){
        $resolved=(Resolve-Path -LiteralPath $work).ProviderPath
        if($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
           [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$'){
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
