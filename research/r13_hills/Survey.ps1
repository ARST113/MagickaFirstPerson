# Standalone offline terrain and lighting survey. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
$oldCapture=$env:HILLS_CAPTURES
function Assert-HillsCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $decoder=[IO.File]::ReadAllText("$mod\research\r8_native_collision_all\r8_fail3_decode_20261124\SequentialLevelModelDecoder.cs")
    $decoder=$decoder.Replace("internal static class SequentialLevelModelDecoder","internal static partial class SequentialLevelModelDecoder")
    Set-Content -LiteralPath "$work\Decoder.cs" -Encoding UTF8 -Value $decoder
    & $compiler /nologo /target:exe /platform:x86 /optimize /reference:System.Drawing.dll /main:HillsProgram "/out:$work\Survey.exe" "$root\Survey.cs" "$root\RimColour.cs" "$work\Decoder.cs" "$mod\rebuild_all\enclosures\auto_eye_clearance_preflight\SourceXnb.cs"
    Assert-HillsCommand 'Compile standalone reader'
    Set-Content -LiteralPath "$work\Survey.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    $run="$mod\research\r13_run"
    $shots=@("$run\live-30396\coastSeaI4-state.json")
    $shots+=@(Get-ChildItem "$run\live-18296" -Filter '*-state.json' -File | Where-Object {Select-String -Quiet -LiteralPath $_.FullName -Pattern '"scene_name": "hl_s5BF"'} | Select-Object -ExpandProperty FullName)
    $cam=foreach($shot in $shots){
        $s=Get-Content $shot -Raw -Encoding UTF8|ConvertFrom-Json
        $c=$s.camera
        $png=$shot.Replace('-state.json','.png')
        if(!$c.render_active -or !(Test-Path -LiteralPath $png -PathType Leaf)){continue}
        $nums=@($c.position.x,$c.position.y,$c.position.z,$c.direction.x,$c.direction.y,$c.direction.z,$c.fov)
        $row=@($s.scene.scene_name,$png)+@($nums|ForEach-Object {$_.ToString('R',[Globalization.CultureInfo]::InvariantCulture)})
        $row -join [char]9
    }
    $env:HILLS_CAPTURES="$work\capture.tsv"
    Set-Content -LiteralPath $env:HILLS_CAPTURES -Encoding UTF8 -Value $cam
    $levels=@(Get-ChildItem "$game\Content\Levels\Highlands","$game\Content\Levels\Havindr" -Filter '*_s*.xnb' -File | Select-Object -ExpandProperty FullName)
    & "$work\Survey.exe" $root @levels
    Assert-HillsCommand 'Read level models'

}
finally {
    $env:HILLS_CAPTURES=$oldCapture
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
