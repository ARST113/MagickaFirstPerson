param([string]$GameDir)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $GameDir) { $GameDir = (Resolve-Path (Join-Path $project '..')).Path }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$xna = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
$xnaGame = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll'
$original = Join-Path $GameDir 'Magicka.exe.before_firstperson_v11042'
$polygon = Join-Path $GameDir 'PolygonHead.dll'
$jiglib = Join-Path $GameDir 'JigLibX.dll'
$cecil = Join-Path $project 'tools\Mono.Cecil.dll'
$source = @(Get-ChildItem -LiteralPath (Join-Path $project 'src') -Filter '*.cs' | Select-Object -ExpandProperty FullName)
$output = Join-Path $PSScriptRoot 'MagickaFirstPerson.r7_cutscenes.compileonly.dll'
$testExe = Join-Path $PSScriptRoot 'SkyBackground.Tests.r7.exe'
$skyTests = Join-Path $project 'research\runtime_mesh\SkyBackground.Tests.cs'
foreach ($path in @($compiler, $xna, $xnaGame, $original, $polygon, $jiglib, $cecil, $skyTests)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Prerequisite missing: $path" }
}
$originalBefore = (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash
$polygonBefore = (Get-FileHash -LiteralPath $polygon -Algorithm SHA256).Hash
$references = @(('/reference:' + $original), ('/reference:' + $polygon),
    ('/reference:' + $jiglib), ('/reference:' + $xna), ('/reference:' + $xnaGame))
& $compiler @(@('/nologo', '/target:library', '/platform:x86', ('/out:' + $output)) + $references + $source)
if ($LASTEXITCODE -ne 0) { throw 'CLR2 library compilation failed' }
& $compiler @(@('/nologo', '/target:exe', '/platform:x86', ('/out:' + $testExe)) + $references + $source + @($skyTests))
if ($LASTEXITCODE -ne 0) { throw 'CLR2 sky test compilation failed' }
& $testExe
if ($LASTEXITCODE -ne 0) { throw 'Sky math/guards test failed' }

[void][Reflection.Assembly]::LoadFrom($cecil)
$mod = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($output)
function Find-Method([string]$typeName, [string]$methodName) {
    $type = $mod.MainModule.GetType($typeName)
    if ($null -eq $type) { throw "Missing type $typeName" }
    $method = $type.Methods | Where-Object { $_.Name -eq $methodName } | Select-Object -First 1
    if ($null -eq $method) { throw "Missing method $typeName::$methodName" }
    return $method
}
function Get-Calls($method) {
    return @($method.Body.Instructions | Where-Object {
        $_.Operand -is [Mono.Cecil.MethodReference]
    } | ForEach-Object { $_.Operand.FullName })
}
function Require([bool]$condition, [string]$reason) {
    if (-not $condition) { throw "IL guard failed: $reason" }
}
$enclosure = Find-Method 'MagickaFirstPerson.LevelGeometryOverlay' 'BeforeRender'
$enclosureCalls = Get-Calls $enclosure
Require ((@($enclosureCalls | Where-Object { $_ -match 'RuntimeHooks::get_RenderActive\(' }).Count) -eq 1) 'enclosure must use the current FPS camera pose'
Require ((@($enclosureCalls | Where-Object { $_ -match '::get_Camera\(' }).Count) -ge 2) 'enclosure must match the active native camera'
Require ((@($enclosureCalls | Where-Object { $_ -match '::get_IsInCutscene\(' }).Count) -eq 0) 'cutscene must not unconditionally discard the FPS enclosure'

$skyDraw = Find-Method 'MagickaFirstPerson.SkyBackground' 'Draw'
$skyCalls = Get-Calls $skyDraw
Require ((@($skyCalls | Where-Object { $_ -match 'RuntimeHooks::get_RenderActive\(' }).Count) -eq 1) 'sky needs current FPS pose'
Require ((@($skyCalls | Where-Object { $_ -match '::get_Camera\(' }).Count) -ge 2) 'sky needs the matching native camera'
Require ((@($skyCalls | Where-Object { $_ -match '::get_IsInCutscene\(' }).Count) -eq 0) 'scripted scene should retain fallback sky if FPS stays active'

$render = Find-Method 'MagickaFirstPerson.SkyBackground' 'Render'
$textureRestore = @($render.Body.Instructions | Where-Object {
    $_.Operand -is [Mono.Cecil.MethodReference] -and
    $_.Operand.FullName -match 'TextureCollection::set_Item\('
})
Require ($textureRestore.Count -eq 1) 'one sky sampler texture restoration expected'
$restoredInFinally = @($render.Body.ExceptionHandlers | Where-Object {
    $_.HandlerType.ToString() -eq 'Finally' -and
    $_.HandlerStart.Offset -le $textureRestore[0].Offset -and
    ($null -eq $_.HandlerEnd -or $textureRestore[0].Offset -lt $_.HandlerEnd.Offset)
}).Count -gt 0
Require $restoredInFinally 'texture restoration must execute inside finally'
$effectEnd = @($render.Body.Instructions | Where-Object {
    $_.Operand -is [Mono.Cecil.MethodReference] -and
    $_.Operand.FullName -match 'Graphics.Effect::End\('
})
Require ($effectEnd.Count -eq 1) 'effect end must be called exactly once'
$endProtected = @($render.Body.ExceptionHandlers | Where-Object {
    $_.HandlerType.ToString() -eq 'Finally' -and
    $_.TryStart.Offset -le $effectEnd[0].Offset -and
    ($null -eq $_.TryEnd -or $effectEnd[0].Offset -lt $_.TryEnd.Offset)
}).Count -gt 0
Require $endProtected 'effect.End exception must not skip graphical state recovery'

Require ((Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash -eq $originalBefore) 'original Magicka executable changed'
Require ((Get-FileHash -LiteralPath $polygon -Algorithm SHA256).Hash -eq $polygonBefore) 'original PolygonHead.dll changed'
Write-Output ('PASS CLR2/x86 sky+cutscene IL guards; texture finally; originals stable; sha256=' +
    (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash)
