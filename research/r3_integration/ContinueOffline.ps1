[CmdletBinding()]
param([string]$Name='rooms_integration_20261109_codex_audit_r1')
$ErrorActionPreference='Stop'
$mod=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$baseline=Join-Path $mod 'dist/rooms_integration_20261109_qoder_r1'
$audit=Join-Path $mod ('dist/'+$Name)
if(Test-Path -LiteralPath $audit){throw "Audit folder exists: $audit"}
New-Item -ItemType Directory -Path $audit | Out-Null
$snapshot=@(Get-ChildItem -LiteralPath (Join-Path $mod 'src') -Filter '*.cs' -File | ForEach-Object {
 [pscustomobject]@{path=$_.FullName;sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}
})
$snapshot|ConvertTo-Json|Set-Content (Join-Path $audit 'source_hashes_before.json') -Encoding UTF8
foreach($file in @('MagickaFirstPerson.dll','Magicka.FPS.staged.exe','PolygonHead.FPS.staged.dll','PatchMagicka.exe','PatchPolygonHead.exe','Mono.Cecil.dll','Mono.Cecil.Rocks.dll')) {
 Copy-Item -LiteralPath (Join-Path $baseline $file) -Destination $audit
}
$scratch=Join-Path $audit 'current_source'
New-Item -ItemType Directory -Path $scratch | Out-Null
$csc2=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v2.0.50727/csc.exe'
$csc4=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$xna=Join-Path $env:WINDIR 'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
$xnaGame=Join-Path $env:WINDIR 'assembly/GAC_32/Microsoft.Xna.Framework.Game/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.Game.dll'
$compile=@('/nologo','/target:library','/platform:x86',('/out:'+(Join-Path $scratch 'MagickaFirstPerson.dll')),
 ('/reference:'+(Join-Path $game 'Magicka.exe')),('/reference:'+(Join-Path $game 'PolygonHead.dll')),
 ('/reference:'+(Join-Path $game 'JigLibX.dll')),('/reference:'+$xna),('/reference:'+$xnaGame))
foreach($file in @('RuntimeHooks.cs','SpaceJumpBridge.cs','RenderResourceSlot.cs','LevelGeometryOverlay.cs','RelativeMouseInput.cs','SceneEnclosureGeometry.cs','SceneEnclosureSource.cs','LocomotionOwnership.cs','VertexLayout.cs','SkyBackground.cs','HandsOverlay.cs')) {
 $compile+=(Join-Path $mod ('src/'+$file))
}
& $csc2 @compile
if($LASTEXITCODE -ne 0){throw 'Current runtime source failed to compile'}
$compare=Join-Path $audit 'CompareRuntimeIL.exe'
& $csc4 /nologo /platform:x86 ('/out:'+$compare) ('/reference:'+(Join-Path $audit 'Mono.Cecil.dll')) (Join-Path $PSScriptRoot 'CompareRuntimeIL.cs')
if($LASTEXITCODE -ne 0){throw 'IL comparator failed to compile'}
& $compare (Join-Path $baseline 'MagickaFirstPerson.dll') (Join-Path $scratch 'MagickaFirstPerson.dll') (Join-Path $audit 'runtime_semantic_delta.txt')
$deltaExit=$LASTEXITCODE
if($deltaExit -notin @(0,2)){throw 'IL comparator failed'}
@{staged_runtime_matches_current_source=($deltaExit -eq 0);comparison_exit=$deltaExit}|ConvertTo-Json|
 Set-Content (Join-Path $audit 'runtime_source_comparison.json') -Encoding UTF8
& (Join-Path $mod 'research/ValidateOffline.ps1') -StageDir $audit
if($LASTEXITCODE -ne 0){throw 'Offline validation failed'}
foreach($entry in $snapshot){if((Get-FileHash -LiteralPath $entry.path -Algorithm SHA256).Hash -ne $entry.sha256){throw ('Source changed during audit: '+$entry.path)}}
Write-Output ('QODER_CONTINUATION_OFFLINE_AUDIT_PASSED; runtime_semantic_delta_exit='+$deltaExit+'; game not launched')
