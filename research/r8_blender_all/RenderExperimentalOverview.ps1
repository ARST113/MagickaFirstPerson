# Offline 6-case previews; these reconstructed candidates are NOT approved for the game.
[CmdletBinding()]
param([string]$BlenderExe='F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe')
$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot 'assembled_142'
$output=Join-Path $root 'ExperimentalOverview'
if(Test-Path -LiteralPath $output){throw 'Existing ExperimentalOverview cannot be overwritten'}
if(!(Test-Path -LiteralPath $BlenderExe)){throw 'Missing Blender 4.5 executable'}
if(Get-Process -Name Magicka -ErrorAction SilentlyContinue){throw 'Magicka is running; abort offline-only render'}
$catalog=@(Import-Csv -LiteralPath (Join-Path $root 'scene_catalog_142.csv'))
$six=@($catalog|Where-Object {![string]::IsNullOrEmpty($_.addon_r3_catalog_path)})
if($catalog.Count -ne 142 -or $six.Count -ne 6){throw 'Expected 142 source and 6 experimental records'}
$tasks=@($six|ForEach-Object {
    [pscustomobject]@{
        scene=$_.scene
        name=(($_.scene -replace '\.xml$','') -replace '[^a-zA-Z0-9_]+','__')+'_experimental'
        path=$_.addon_r3_catalog_path
        sha256=$_.addon_r3_sha256
    }
})
$taskPath=Join-Path $PSScriptRoot 'experimental_overview_tasks_6.json'
$tasks|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $taskPath -Encoding UTF8
& $BlenderExe -b -t 2 --factory-startup --disable-autoexec --python (Join-Path $PSScriptRoot 'RenderSourceOverview.py') -- $taskPath $output *>&1 |
    Out-File -LiteralPath (Join-Path $PSScriptRoot 'experimental_overview.log') -Encoding UTF8
$code=$LASTEXITCODE
$resultsPath=Join-Path $output 'results.jsonl'
if(!(Test-Path -LiteralPath $resultsPath)){throw "Blender render failed exit=$code without results"}
$resultRows=@(Get-Content -LiteralPath $resultsPath -Encoding UTF8|ForEach-Object {$_|ConvertFrom-Json})
if($code -ne 0 -or $resultRows.Count -ne 6 -or @($resultRows|Where-Object {$_.status -ne 'rendered_needs_human_visual_review'}).Count -gt 0){
    throw "Experimental render failed exit=$code rows=$($resultRows.Count); inspect results.jsonl"
}
foreach($item in $resultRows){
    $hash=(Get-FileHash -LiteralPath $item.preview_path -Algorithm SHA256).Hash
    if($hash -ne $item.preview_sha256){throw "Experimental preview SHA error $($item.scene)"}
}
$resultRows|Select-Object scene,status,preview_path,faces,mesh_objects,material_images,preview_sha256,seconds|
    Export-Csv -LiteralPath (Join-Path $output 'experimental_overview_6.csv') -NoTypeInformation -Encoding UTF8
[ordered]@{
    status='EXPERIMENTAL_BLENDER_RENDER_PASS_NOT_GAME_APPROVED'
    rendered=6
    game_launched=$false
    native_shader_verified=$false
    native_collision_verified=$false
    reconstructed_ceilings_approved=$false
    source_projects_saved=$false
    rows=$resultRows
}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $output 'summary.json') -Encoding UTF8
Write-Output 'EXPERIMENTAL_OVERVIEW_PASS 6/6 previews source_sha=6/6 no_game=true'
