# Tests a single isolated HUD class against stock XNA metadata and a graphics-free mock.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
function Read-HintPart([string]$expression){
    $part=[regex]::Match($text,'(?ms)'+$expression)
    if(!$part.Success){throw "Missing $expression"}
    return $part.Value
}
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $src=Join-Path $work 'FirstPersonMod\src'
    New-Item -ItemType Directory -Path $src | Out-Null
    Copy-Item -LiteralPath "$mod\src\ControlCard.cs" -Destination $src
    if(!(Select-String -Quiet -SimpleMatch 'InteractionPrompt(GraphicsDevice' -Path "$src\ControlCard.cs")){
        & git -C "$work" apply --whitespace=error-all "$root\Approach.diff"
        if($LASTEXITCODE){throw 'Isolated diff failed'}
    }
    $fw="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$fw\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    & $compiler /nologo /target:library /platform:x86 /nowarn:0649 /reference:System.Drawing.dll "/reference:$xna" "/reference:$stock" "/reference:$game\PolygonHead.dll" "/out:$work\Card.dll" "$src\ControlCard.cs" "$root\CardSymbols.cs"
    if($LASTEXITCODE){throw 'ControlCard symbols'}
    Write-Output 'PASS isolated ControlCard with stock game/XNA 3.1 metadata, no game code executed'
    $text=Get-Content "$src\ControlCard.cs" -Encoding UTF8 -Raw
    $code=(Get-Content "$root\HintProbe.cs" -Encoding UTF8 -Raw).
        Replace('// INSERT_APPROACH',(Read-HintPart '^        private static Texture2D approach;.*?^        \}')).
        Replace('// INSERT_PRIORITY',(Read-HintPart '^                bool help = .*?^                    t = tip;')).
        Replace('// INSERT_WHEEL',(Read-HintPart '^                int wheel = .*?if \(wheel != 0\) t = null;')).
        Replace('// INSERT_LAYOUT',(Read-HintPart '^                        int tw = .*?\(int\)\(20\*scale\);'))
    Set-Content -LiteralPath "$work\HintProbe.cs" -Encoding UTF8 -Value $code
    & $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll "/out:$work\HintProbe.exe" "$work\HintProbe.cs" "$mod\src\FpsButtons.cs"
    if($LASTEXITCODE){throw 'Mock compile'}
    & "$work\HintProbe.exe"
    if($LASTEXITCODE){throw 'Mock test'}
    & $compiler /nologo /target:exe /platform:x86 "/out:$work\WizardCapsule.exe" "$mod\research\r13_motion\WizardCapsule.cs"
    if($LASTEXITCODE){throw 'WizardCapsule compile'}
    & "$work\WizardCapsule.exe" "$game\Content\Data\Characters\Wizard.xnb"
    if($LASTEXITCODE){throw 'Wizard capsule XNB'}
    & "$root\Native.ps1"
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
