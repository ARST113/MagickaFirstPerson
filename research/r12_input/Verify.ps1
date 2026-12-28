$ErrorActionPreference = 'Stop'
$work = Join-Path $PSScriptRoot ('checks-' + [Guid]::NewGuid().ToString('N'))
$mod = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$source = Join-Path $mod 'src\FpsButtons.cs'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$tempBefore = $env:TEMP
$tmpBefore = $env:TMP
New-Item -ItemType Directory -Path $work | Out-Null
Push-Location -LiteralPath $work
try {
    $env:TMP = $env:TEMP = $work
    if (!(Select-String -Quiet -SimpleMatch 'bool RouteUse(' -LiteralPath $source)) {
        New-Item -ItemType Directory -Path 'FirstPersonMod\src' -Force | Out-Null
        Copy-Item -LiteralPath $source -Destination 'FirstPersonMod\src\FpsButtons.cs'
        git apply --ignore-space-change --include=FirstPersonMod/src/FpsButtons.cs (Join-Path $PSScriptRoot 'targeted-v.patch')
        if ($LASTEXITCODE) { throw 'Patch for the isolated button class does not match' }
        $source = (Resolve-Path 'FirstPersonMod\src\FpsButtons.cs').Path
    }
    function Invoke-IsolatedInputTest([string]$name,[string]$src,[string]$test) {
        $exe = Join-Path $work ($name + '.exe')
        & $csc /nologo /target:exe /platform:x86 "/out:$exe" $src $test
        if ($LASTEXITCODE) { throw "Compilation failed for $name" }
        & $exe
        if ($LASTEXITCODE) { throw "Regression found by $name" }
    }
    Invoke-IsolatedInputTest 'Camera' "$mod\src\RelativeMouseInput.cs" "$mod\research\input_fix\InputPolicy.Tests.cs"
    Invoke-IsolatedInputTest 'R11' $source "$mod\research\r11_controls\FpsButtons.Tests.cs"
    Invoke-IsolatedInputTest 'R12' $source "$PSScriptRoot\Interaction.Tests.cs"
}
finally {
    $env:TEMP = $tempBefore
    $env:TMP = $tmpBefore
    Pop-Location
    $target = (Resolve-Path -LiteralPath $work).Path
    if ((Split-Path $target -Parent) -eq $PSScriptRoot -and (Split-Path $target -Leaf) -match '^checks-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}
