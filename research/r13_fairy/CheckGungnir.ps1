# Tests a single isolated nested class from Gungnir.diff, never builds or runs the mod/game.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-SpearCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $lines=Get-Content -LiteralPath "$root\Gungnir.diff" -Encoding UTF8
    $glow=@($lines|Where-Object { $_ -match '^\+' -and $_ -notmatch '^\+\+\+|^\+using|^\+\s+GungnirGlow.Bind|^\+\s+if \(IsGungnir' } | ForEach-Object { $_.Substring(1) })
    $live=(Get-Content "$mod\src\RuntimeHooks.cs" -Encoding UTF8 -Raw).Replace([string][char]13,'')
    if ($live.Contains('sealed class GungnirGlow')) {
        $glowText=($glow -join [char]10).Trim()
        if (!$live.Contains($glowText) -or !$live.Contains('GungnirGlow.Bind(sAvatar);')) {throw 'Integrated GungnirGlow differs from proposal'}
        if (!(Get-Content "$mod\src\NativeHandsCandidate.cs" -Raw).Contains('if (IsGungnir(weapon)) RuntimeHooks.GungnirGlow.Remember(weapon, grip, projection.M22);')) {throw 'No grip callback'}
        Write-Output 'PASS integrated GungnirGlow matches source'
    } else {
        & git -C $game apply --check --whitespace=error-all "$root\Gungnir.diff"
        Assert-SpearCommand 'Patch check'
        Write-Output 'PASS git apply --check Gungnir.diff'
    }
    $source=(Get-Content -LiteralPath "$root\SpearProbe.cs" -Encoding UTF8 -Raw).Replace('// INSERT_GLOW', ($glow -join [Environment]::NewLine))
    Set-Content -LiteralPath "$work\Probe.cs" -Value $source -Encoding UTF8
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $polygon="$game\PolygonHead.dll.before_firstperson_v11042"
    & $compiler /nologo /target:library /platform:x86 /nowarn:0649 "/reference:$xna" "/reference:$stock" "/reference:$polygon" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/out:$work\API.dll" "$work\Probe.cs"
    Assert-SpearCommand 'Standalone stock API check'
    Write-Output 'PASS unmodified .NET 2.0 compiler type checks isolated GungnirGlow against stock Magicka/PolygonHead/XNA'
    $sinks=$source.Replace('normal.Update(dt, prev','Capture(normal, dt, prev').Replace('close.Update(dt, prev','Capture(close, dt, prev')
    if ([regex]::Matches($sinks,'Capture\(\w+, dt, prev').Count -ne 3) { throw 'Render endpoints changed' }
    Set-Content -LiteralPath "$work\Probe.cs" -Value $sinks -Encoding UTF8
    & $compiler /nologo /target:exe /define:PROBE /platform:x86 /nowarn:0414,0649 "/reference:$xna" "/reference:$polygon" "/out:$work\Native.exe" "$work\Probe.cs"
    Assert-SpearCommand 'Compile stock XML reader and endpoint tests'
    & "$work\Native.exe" $polygon "$game\Content\Effects\ItemAbilities\Gungner.xml"
    Assert-SpearCommand 'Check original emitter isolation'
    [void][Reflection.Assembly]::LoadFrom("$mod\tools\Mono.Cecil.dll")
    $asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($stock)
    try{
        $item=$asm.MainModule.GetType('Magicka.GameLogic.Entities.Items.Item')
        $fairy=$asm.MainModule.GetType('Magicka.GameLogic.Entities.Fairy')
        $cctor=($item.Methods | Where-Object Name -eq '.cctor').Body.Instructions -join ' '
        $update=($item.Methods | Where-Object Name -eq 'Update').Body.Instructions -join ' '
        $play=($fairy.Methods | Where-Object Name -eq 'Play').Body.Instructions -join ' '
        if ($cctor -notmatch 'gungner.+GUNGNER_EFFECT' -or
            $update -notmatch 'mGungnirMissile.+GUNGNER_EFFECT.+mPassiveAbilityEffect.+::StartEffect' -or
            $play -notmatch 'special_fairy.+mEffectRef.+::StartEffect') { throw 'Item/Fairy effect paths changed' }
        Write-Output 'PASS separate stock effect owners confirmed in Item.Update and Fairy.Play'
    } finally { $asm.Dispose() }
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
