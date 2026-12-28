[CmdletBinding()]
param([ValidateSet('all','textured_reconstructed')][string]$Scope='all')
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$mod=[IO.Path]::GetFullPath((Join-Path $here '../..'))
$game=[IO.Path]::GetFullPath((Join-Path $mod '..'))
$input=Join-Path $here 'coverage_142.json'
if(-not (Test-Path -LiteralPath $input)){throw 'Build-Coverage.ps1 must complete first'}
$c=Get-Content -LiteralPath $input -Raw -Encoding UTF8 | ConvertFrom-Json
if($c.schema -cne 'magicka.r7_all_locations_blender.coverage.v1' -or @($c.scenes).Count -ne 142){throw 'FAIL_CLOSED invalid coverage input'}
$list=New-Object 'System.Collections.Generic.List[object]'
$index=0
foreach($s in $c.scenes){
   $variants=if($Scope -eq 'all'){@('original','textured','reconstructed')}else{@('textured','reconstructed')}
   foreach($kind in $variants){
     $relative=$null;$expected=$null
     switch($kind){
       original {$relative=$s.source_blender;$expected=$s.source_blender_faces}
       textured {$relative=$s.textured_blender;$expected=$s.source_blender_faces}
       reconstructed {$relative=$s.reconstructed_blender;$expected=$null}
     }
     if([string]::IsNullOrWhiteSpace($relative)){continue}
     $full=[IO.Path]::GetFullPath((Join-Path $game $relative))
     $gamePrefix=$game.TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
     if(-not $full.StartsWith($gamePrefix,[StringComparison]::OrdinalIgnoreCase)){throw ('Unsafe Blender path '+$full)}
     if(-not $full.EndsWith('.blend',[StringComparison]::OrdinalIgnoreCase)){throw ('Not a .blend: '+$full)}
     if(-not (Test-Path -LiteralPath $full -PathType Leaf)){throw ('Blender input missing '+$full)}
     $index++
     $list.Add([ordered]@{index=$index;scene=$s.scene_xml;model=$s.source_model;kind=$kind;blend_rel=$relative;blend_abs=$full;expected_faces=$expected})|Out-Null
   }
}
$expectedCount=if($Scope -eq 'all'){290}else{148}
if($list.Count -ne $expectedCount){throw ('FAIL_CLOSED expected '+$expectedCount+' jobs; got '+$list.Count)}
$output=Join-Path $here 'blender_jobs.json'
[IO.File]::WriteAllText($output,($list.ToArray() | ConvertTo-Json -Depth 8),(New-Object Text.UTF8Encoding($false)))
Write-Output ('BLENDER_JOBS_READY jobs='+$list.Count+' original='+@($list|Where-Object {$_.kind -eq 'original'}).Count+' textured='+@($list|Where-Object {$_.kind -eq 'textured'}).Count+' recon='+@($list|Where-Object {$_.kind -eq 'reconstructed'}).Count)
