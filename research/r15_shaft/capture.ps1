param([switch]$Candidate)
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
Push-Location -LiteralPath (Resolve-Path "$r\..\..\..").Path
try {
    $options=@()
    $output="$r\matricesBase.txt"
    $extras=@('FirstPersonMod\src\CastleMarsh.cs','FirstPersonMod\src\CastleRuins.cs')
    if($Candidate) { $options+= '--candidate'; $output="$r\matricesCandidate.txt" }


    uv run --offline --no-project python -B "$r\selector.py" @options
    if ($LASTEXITCODE) {throw 'Failed to capture source methods'}
    $framework="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$framework\v3.5\csc.exe"
    if(!(Test-Path $compiler)){ $compiler="$framework\v4.0.30319\csc.exe" }
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    & "$compiler" /nologo /nowarn:0414 /platform:x86 /define:FAKE /nostdlib /noconfig "/reference:$framework\v2.0.50727\mscorlib.dll" "/reference:$framework\v2.0.50727\System.dll" "/reference:$xna" "/out:$r\SceneTest.exe" "$r\SceneTest.cs" @extras 'FirstPersonMod\src\SceneEnclosureSource.cs'
    if ($LASTEXITCODE) {throw 'Scene dispatch harness compilation failed'}
    & "$r\SceneTest.exe" | Set-Content -Encoding ASCII $output
    if ($LASTEXITCODE) {throw 'Scene dispatch failed'}
    Select-String -Path $output -Pattern '^scene=' | ForEach-Object {$_.Line}
} finally {Pop-Location}

