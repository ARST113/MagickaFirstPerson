# Offline audit only: compiles a local probe and reads original game assets.
# No game launch, installation, patching, or modification of Content assets.
$ErrorActionPreference = 'Stop'
$map = $PSScriptRoot
$root = [IO.Path]::GetFullPath((Join-Path $map '..\..\..'))
$source = Join-Path $map 'XnbProbe.cs'
$exe = Join-Path $map 'XnbProbe.exe'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw "Missing 32-bit .NET 4 compiler: $compiler" }
if (!(Test-Path -LiteralPath ($exe + '.config'))) { throw 'Missing legacy XNA 3.1 activation config' }
& $compiler /nologo /platform:x86 /target:exe ('/out:' + $exe) $source
if ($LASTEXITCODE -ne 0) { throw 'Probe compilation failed' }
$expected = @{ wc_s1=120; wc_s2=53; wc_s3=99; wc_s4=82; wc_s5=62 }
$expectedHidden = @{ wc_s1=1; wc_s2=0; wc_s3=5; wc_s4=0; wc_s5=0 }
$sceneDir = Join-Path $root 'Content\Levels\WizardCastle'
$originalHashes = @{}
foreach ($name in $expected.Keys) {
    $file = Join-Path $sceneDir ($name + '.xnb')
    $xml = Join-Path $sceneDir ($name + '.xml')
    if (!(Test-Path -LiteralPath $file) -or !(Test-Path -LiteralPath $xml)) { throw "Missing original scene $name" }
    $originalHashes[$name] = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    [xml]$scene = Get-Content -LiteralPath $xml -Raw
    if ($scene.Scene.model -ne $name) { throw "Scene XML model mismatch for $name" }
    $output = & $exe $file
    if ($LASTEXITCODE -ne 0) { throw "Probe crashed on $name`n$output" }
    $jsonFile = Join-Path $map ('INVENTORY_' + $name + '.json')
    $inventory = Get-Content -LiteralPath $jsonFile -Raw | ConvertFrom-Json
    $meshes = @($inventory.roots)
    if ($meshes.Count -ne $expected[$name]) { throw "Root count mismatch for $name" }
    $hidden = @($meshes | Where-Object { -not $_.visible }).Count
    if ($hidden -ne $expectedHidden[$name]) { throw "Invisible root count mismatch for $name" }
    foreach ($m in $meshes) {
        if ($m.vertices -lt 1 -or $m.triangles -lt 0 -or $m.nodes -lt 1) { throw "Invalid geometry metadata for $name / root $($m.id)" }
        if ($m.bounds.Count -ne 2 -or $m.bounds[0].Count -ne 3 -or $m.bounds[1].Count -ne 3) { throw "Invalid bounds $name / root $($m.id)" }
        foreach ($texture in @($m.textures) | Where-Object { $_ }) {
            $textureFile = [IO.Path]::GetFullPath((Join-Path $sceneDir ($texture + '.xnb')))
            if (!(Test-Path -LiteralPath $textureFile)) { throw "Missing referenced texture: $name / $texture" }
        }
    }
    $afterHash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    if ($originalHashes[$name] -ne $afterHash) { throw "Original XNB unexpectedly changed: $name" }
    Write-Output ("PASS {0}: roots={1} hidden={2} texture refs present; source SHA unchanged" -f $name,$meshes.Count,$hidden)
}
$negative = Join-Path $map ('invalid_xnb_' + [Guid]::NewGuid().ToString('N') + '.xnb')
try {
    [IO.File]::WriteAllBytes($negative, [byte[]](88,78,66,119,4,128,1,0,0,0))
    $previousErrorAction = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $badOutput = & $exe $negative 2>&1
        $badExitCode = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $previousErrorAction
    }
    if ($badExitCode -eq 0) { throw 'Truncated XNB incorrectly accepted' }
    Write-Output 'PASS truncated XNB fails closed'
} finally {
    if (Test-Path -LiteralPath $negative) { Remove-Item -LiteralPath $negative -Force }
}
Write-Output 'PASS all five original scene files retained identical SHA256'
