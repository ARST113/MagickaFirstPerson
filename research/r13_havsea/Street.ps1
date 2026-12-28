# Standalone matrix fixture from the real C# method, without loading the game.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$walls="$mod\research\r13_havwalls"
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
try {
    New-Item -ItemType Directory -Path "$work\FirstPersonMod\src" | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $path="$work\FirstPersonMod\src\CastleDungeon.cs"
    Copy-Item -LiteralPath "$walls\CastleDungeonMarket.cs" -Destination $path
    & git -C "$work" apply --whitespace=error-all "$root\Street.diff"
    if($LASTEXITCODE){throw 'Street.diff did not apply on Square.diff + SquareMarket.diff'}
    $text=[IO.File]::ReadAllText($path)
    $snippet=[regex]::Match($text,'(?ms)^        private static void SquareHouse\(.*?^        private static Surface\[\] SquareShell\(.*?^        \}')
    if(!$snippet.Success -or $snippet.Value -notmatch 'AddStreet\(scene,pieces\);'){throw 'Missing street fixture'}
    $methods='using Magicka.Levels; using Microsoft.Xna.Framework; using PolygonHead; using PolygonHead.Models; namespace MagickaFirstPerson { internal sealed partial class CastleDungeon {'+[Environment]::NewLine+$snippet.Value+[Environment]::NewLine+'}}'
    Set-Content -LiteralPath "$work\Street.cs" -Value $methods -Encoding UTF8
    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $compiler="$framework\v3.5\csc.exe"
    if(!(Test-Path $compiler)){ $compiler="$framework\v4.0.30319\csc.exe" }
    & $compiler /nologo /platform:x86 /define:FAKE /nostdlib /noconfig "/reference:$framework\v2.0.50727\mscorlib.dll" "/reference:$framework\v2.0.50727\System.dll" "/reference:$xna" "/out:$work\Street.exe" "$walls\SquareTest.cs" "$work\Street.cs"
    if ($LASTEXITCODE){throw 'Matrix fixture failed to compile'}
    & "$work\Street.exe" | Set-Content -LiteralPath "$root\street-matrix.tsv" -Encoding ASCII
    if ($LASTEXITCODE){throw 'Matrix fixture failed'}
    Write-Output 'PASS standalone XNA 3.1 matrix fixture, applied on Square.diff + SquareMarket.diff and native lighting retained'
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
