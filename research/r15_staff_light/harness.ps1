param([string]$Build='R15q')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$dir=Join-Path $root "FirstPersonMod\research\r13_run\$Build-sources"
function Get-MethodText([string]$path,[string]$name) {
    $source=Get-Content -Raw -Encoding UTF8 -LiteralPath $path
    $matchesAll=[regex]::Matches($source, "(?ms)^        (?:public|private|internal) static \w+ "+$name+"\(.*?^        \}")
    if ($matchesAll.Count -ne 1){throw "Unexpected method count $name"}
    $matchesAll[0].Value
}
$light=('WorldView','ClearLightBuffer','DrawLocalLight'|ForEach-Object {Get-MethodText "$dir\RuntimeHooks.cs" $_}) -join [Environment]::NewLine
$sky=('Niflheim','StockFile'|ForEach-Object {Get-MethodText "$dir\SkyBackground.cs" $_}) -join [Environment]::NewLine
# Read game assets directly from the installation root rather than the test directory.
$sky=$sky.Replace('AppDomain.CurrentDomain.BaseDirectory','Fixture.Root')
$template=Get-Content -Raw -Encoding UTF8 -LiteralPath "$PSScriptRoot\Harness.in"
$template.Replace('/* SKY_METHODS */',$sky).Replace('/* LIGHT_METHODS */',$light) | Set-Content -Encoding UTF8 -LiteralPath "$PSScriptRoot\Harness.cs"
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /nowarn:0414 /optimize "/out:$PSScriptRoot\Harness.exe" "$PSScriptRoot\Harness.cs" "$dir\SceneEnclosureSource.cs"
if ($LASTEXITCODE){throw "Failed to compile isolated test"}
& "$PSScriptRoot\Harness.exe" $root
if ($LASTEXITCODE){throw "Test failed"}
