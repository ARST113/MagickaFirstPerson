# Offline first-frame native ModelReader recovery of Highlands/hl_s2.xnb.
# Publishes only new Blender/OBJ artifacts; the game and original XNB are read-only.
[CmdletBinding()]
param(
    [string]$BlenderExe = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe',
    [switch]$PreflightOnly
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$game = (Resolve-Path (Join-Path $root '..\..')).Path
$output = Join-Path $root 'output'
$source = Join-Path $game 'Content\Levels\Highlands\hl_s2.xnb'
$sourceBase = Join-Path $output 'recovery_test\hl_s2_animated_v2'
$dstBase = Join-Path $output 'geometry_obj\Highlands\hl_s2'
$importer = Join-Path $root 'blender_import.py'
$blend = Join-Path $output 'blender_scenes\Highlands\hl_s2.blend'
$report = Join-Path $output 'blender_reports\Highlands\hl_s2.json'
$log = Join-Path $PSScriptRoot 'hl_s2.blender.log'

function Need([bool]$ok,[string]$msg) {if (-not $ok) {throw $msg}}
function Hash([string]$file){(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash}
function Copy-Verified([string]$inputPath,[string]$destPath){
    Need (Test-Path -LiteralPath $inputPath -PathType Leaf) ('Source not found '+$inputPath)
    $digest=Hash $inputPath
    if(Test-Path -LiteralPath $destPath){
        Need ((Hash $destPath) -eq $digest) ('Output collision; refusing overwrite '+$destPath)
    }else{
        Copy-Item -LiteralPath $inputPath -Destination $destPath -ErrorAction Stop
        Need ((Hash $destPath) -eq $digest) ('Copy hash mismatch '+$destPath)
    }
}
foreach($f in @($source,($sourceBase+'.obj'),($sourceBase+'.mtl'),($sourceBase+'.export.json'),
                 ($sourceBase+'.raw.obj'),$importer,$BlenderExe)) {
    Need (Test-Path -LiteralPath $f -PathType Leaf) ('Missing required input '+$f)
}
$meta=Get-Content -LiteralPath ($sourceBase+'.export.json') -Raw | ConvertFrom-Json
Need ($meta.source_file -eq 'hl_s2.xnb' -and (Hash $source) -eq $meta.source_sha256) 'Wrong original XNB SHA/source'
Need ($meta.position_transform -match 'AnimatedLevelPart.Update local \* parent') 'Unverified authored render pose transform'
Need ([int]$meta.source_bi_tree_roots -eq 0 -and [int]$meta.source_top_animated_level_parts -eq 4 -and
      [int]$meta.source_recursive_animated_parts -eq 16) 'Wrong XNA reader structure'
Need ([int]$meta.triangles -eq 48409 -and [int]$meta.vertices -eq 82015 -and
      [int]$meta.uv0 -eq 82015 -and [int]$meta.object_count -eq 15) 'Unexpected mesh/UV counts'
$header=Get-Content -LiteralPath ($sourceBase+'.obj') -TotalCount 4
Need ($header[2] -match 'AnimatedLevelPart.Update \(local\*parent\)') 'OBJ pose annotation mismatch'
Need ($header[3] -eq 'mtllib hl_s2_animated_v2.mtl') 'Unexpected OBJ MTL reference'
if($PreflightOnly){
    Write-Output ('ANIMATED_PREFLIGHT_OK source_sha='+$meta.source_sha256+' vertices='+$meta.vertices+' faces='+$meta.triangles+' objects='+$meta.object_count)
    return
}

$targetDir=Split-Path -Parent $dstBase
New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
# Keep source byte-for-byte unchanged, including mtllib header. Provide the
# authentic source referenced MTL, plus ordinary scene-name alias for reports.
Copy-Verified ($sourceBase+'.obj') ($dstBase+'.obj')
Copy-Verified ($sourceBase+'.mtl') ($dstBase+'.mtl')
Copy-Verified ($sourceBase+'.mtl') (Join-Path $targetDir 'hl_s2_animated_v2.mtl')
Copy-Verified ($sourceBase+'.export.json') ($dstBase+'.export.json')
Copy-Verified ($sourceBase+'.raw.obj') ($dstBase+'.raw.obj')
if(-not (Test-Path -LiteralPath $blend)) {
    Need (-not (Test-Path -LiteralPath $report)) 'Report exists without Blender file'
    $prior=$ErrorActionPreference
    try {
        $ErrorActionPreference='Continue'
        & $BlenderExe -b -t 1 --factory-startup --python $importer -- ($dstBase+'.obj') $blend $report 2>&1 | Out-File -LiteralPath $log -Encoding UTF8
        $code=$LASTEXITCODE
    }finally{$ErrorActionPreference=$prior}
    Need ($code -eq 0) ('Blender importer failed with exit '+$code)
}
Need ((Test-Path -LiteralPath $blend -PathType Leaf) -and
      (Test-Path -LiteralPath $report -PathType Leaf)) 'Incomplete Blender project'
$j=Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
Need ($j.status -eq 'ok' -and [int]$j.schema_version -eq 2) 'Bad Blender schema/status'
Need ($j.source_obj.sha256 -eq (Hash ($dstBase+'.obj')).ToLowerInvariant()) 'Source OBJ sha does not match Blender report'
Need ($j.imported_scene.mesh_faces -eq 48409 -and $j.imported_scene.mesh_object_count -eq 15) 'Animated face/object loss'
Need ($j.geometry_preservation.classification -like 'lossless_original*') 'Geometry preservation error'

# Source OBJ contains hidden animated meshes explicitly tagged. Keep all
# geometry for future animation, but a first-frame visual preview must mark
# hidden meshes. This is performed by a separate non-destructive QA script.
$status=Join-Path $output 'rebuild_status.csv'
$row=[pscustomobject]@{time=(Get-Date -Format o);scene='Highlands\hl_s2.xml';status='ok_recovered_animated_snapshot';detail='First frame only, 16 native animated subparts; animation not baked';blend_path=$blend}
$line=$row | ConvertTo-Csv -NoTypeInformation | Select-Object -Last 1
Add-Content -LiteralPath $status -Encoding UTF8 -Value $line
Write-Output ('ANIMATED_SCENE_RECOVERED=Highlands\hl_s2.xml source_sha='+$meta.source_sha256+
              ' source_triangles=48409 blender_faces='+$j.imported_scene.mesh_faces+
              ' native_animated_part_count=16 preview_t=0')
