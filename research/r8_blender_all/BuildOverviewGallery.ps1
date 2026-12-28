# Offline browser index + contact sheets from 142 already rendered Blender
# previews. Never opens the game or modifies source .blend/XNB.
[CmdletBinding()]
param([string]$GalleryRoot='')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
if(!$GalleryRoot) {$GalleryRoot=Join-Path $PSScriptRoot 'assembled_142\OverviewGallery'}
$GalleryRoot=(Resolve-Path -LiteralPath $GalleryRoot).Path
$catalogRoot=(Resolve-Path -LiteralPath (Join-Path $GalleryRoot '..')).Path
$rows=@(Import-Csv -LiteralPath (Join-Path $GalleryRoot 'scene_overview_142.csv'))
$manifest=Get-Content -LiteralPath (Join-Path $catalogRoot 'scene_catalog_142.json') -Raw | ConvertFrom-Json
$sourceByScene=@{}
foreach($r in $manifest.scene_records){$sourceByScene[[string]$r.scene]=$r}
if($rows.Count -ne 142 -or $sourceByScene.Count -ne 142){throw 'Expected 142 rendered and source manifest rows'}
function EscapeText([string]$s){[System.Net.WebUtility]::HtmlEncode($s)}
$items=New-Object 'System.Collections.Generic.List[object]'
$id=0
foreach($row in @($rows|Sort-Object scene)){
    $id++
    if($row.status -ne 'rendered_needs_human_visual_review') {throw "Source overview not complete: $($row.scene)"}
    if(!$sourceByScene.ContainsKey([string]$row.scene)){throw "Unexpected scene in render report: $($row.scene)"}
    $picture=[IO.Path]::GetFullPath([string]$row.preview_path)
    if(!(Test-Path -LiteralPath $picture -PathType Leaf)) {throw "Missing render: $picture"}
    $hash=(Get-FileHash -LiteralPath $picture -Algorithm SHA256).Hash
    if($hash -ne $row.preview_sha256){throw "Render SHA mismatch: $picture"}
    $img=[Drawing.Image]::FromFile($picture)
    try{if($img.Width -ne 640 -or $img.Height -ne 360){throw "Unexpected image dimension: $picture"}}
    finally{$img.Dispose()}
    $record=$sourceByScene[[string]$row.scene]
    $relative=$picture.Substring($GalleryRoot.TrimEnd('\','/').Length+1).Replace('\','/')
    $blendRel=('../OriginalTextured/'+(([string]$row.scene -replace '\.xml$','.blend').Replace('\','/')))
    $items.Add([pscustomobject]@{
        scene=[string]$row.scene
        image=$picture
        rel_image=$relative
        rel_blend=$blendRel
        indoor_class=$record.indoor_class
        reconstruction_status=$record.reconstruction_status
        faces=[int]$row.faces
        material_images=[int]$row.material_images
        experimental=[bool]$record.addon_r3_blend
    })
}
$contacts=Join-Path $GalleryRoot 'ContactSheets'
if(Test-Path -LiteralPath $contacts){throw 'ContactSheets already exists; refusing overwrite'}
New-Item -ItemType Directory -Path $contacts | Out-Null
$font=New-Object Drawing.Font('Segoe UI',12)
$small=New-Object Drawing.Font('Segoe UI',10)
$brush=[Drawing.Brushes]::White
try {
    $pageCount=[int][Math]::Ceiling($items.Count/12.0)
    for($page=0;$page -lt $pageCount;$page++){
        $subset=@($items|Select-Object -Skip ($page*12) -First 12)
        $bitmap=New-Object Drawing.Bitmap 1440,1216
        $graphics=[Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.Clear([Drawing.Color]::FromArgb(17,20,24))
            $graphics.DrawString(('Magicka: Blender source previews '+($page+1)+'/'+$pageCount),$font,$brush,10,6)
            for($i=0;$i -lt $subset.Count;$i++){
                $row=[int][Math]::Floor($i/3)
                $col=$i%3
                $x=480*$col
                $y=30+296*$row
                $pic=[Drawing.Image]::FromFile($subset[$i].image)
                try {$graphics.DrawImage($pic,$x,$y+22,480,270)}
                finally{$pic.Dispose()}
                $text=($subset[$i].scene -replace '\.xml$','')
                $graphics.DrawString($text,$small,$brush,$x+7,$y+2)
            }
            $output=Join-Path $contacts ('sheet_{0:D2}.jpg' -f ($page+1))
            $bitmap.Save($output,[Drawing.Imaging.ImageFormat]::Jpeg)
        } finally {$graphics.Dispose();$bitmap.Dispose()}
        Write-Output ('OVERVIEW_CONTACTS '+($page+1)+'/'+$pageCount)
    }
} finally {$font.Dispose();$small.Dispose()}
$head=@'
<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Magicka — 142 Blender scenes</title>
<style>
body{background:#15191e;color:#e6e8ed;font:14px system-ui,Segoe UI,sans-serif;margin:20px auto;max-width:1600px;padding:0 15px}
h1{font-size:23px}a{color:#abc9ff}p{line-height:1.5}
input{padding:9px;max-width:600px;width:80%;font:inherit;background:#232b33;color:#eee;border:1px solid #54606a;border-radius:6px}
.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(320px,1fr));gap:14px;margin-top:20px}
article{border:1px solid #38424b;border-radius:7px;overflow:hidden;background:#202630;padding:8px}
article img{width:100%;aspect-ratio:16/9;object-fit:cover;background:black}
.scene{font-weight:600;font-size:15px;overflow-wrap:anywhere}
.meta{color:#bdc5cc;font-size:12px;line-height:1.6}
.warning{background:#28271c;padding:13px;border-radius:6px;color:#e9d9b5}
</style></head><body><h1>Magicka: все 142 Blender-проекта</h1>
<p class="warning">Это автоматический ортографический обзор исходной геометрии с материалами diffuse0. Он не повторяет нативные шейдеры, освещение, маски прозрачности, коллизии, FPS-камеру или геометрию закрытых комнат. Чернота на кадрах сама по себе не устанавливает отсутствие исходного меша. 6 экспериментальных интерьеров сохранены отдельно и не разрешены к включению в игру.</p>
<p>Открыты и проверены в Blender 4.5.14 все 142 исходные и 142 текстурированные сцены; копии 142 файлов и 6 экспериментальных проектов проверены отдельно. Для каждого кадра есть ссылка на исходный Blender-проект каталога. <a href="scene_overview_142.csv">CSV по 142 обзорам</a> · <a href="ContactSheets/sheet_01.jpg">Контактные листы</a>.</p>
<label for="filter">Поиск сцены, группы или статуса:</label> <input id="filter" placeholder="WizardCastle, Mines, INTERIOR...">
<div class="grid" id="cards">
'@
$html=New-Object System.Collections.Generic.List[string]
$html.Add($head)
foreach($r in $items){
    $name=EscapeText $r.scene
    $status=EscapeText $r.reconstruction_status
    $class=EscapeText $r.indoor_class
    $image=EscapeText $r.rel_image
    $blend=EscapeText $r.rel_blend
    $search=EscapeText (($r.scene+' '+$r.reconstruction_status+' '+$r.indoor_class).ToLowerInvariant())
    $info='class='+$class+'; source faces='+$r.faces+'; textured mats='+$r.material_images
    if($r.experimental){$info+='; r3 experimental copy available (not approved)'}
    $html.Add('<article data-search="'+$search+'"><div class="scene">'+$name+'</div><img loading="lazy" src="'+$image+'" alt="'+$name+'"><div class="meta">'+$info+'</div><div class="meta">'+$status+' · <a href="'+$blend+'">Blender .blend</a></div></article>')
}
$html.Add(@'
</div><script>
document.getElementById('filter').addEventListener('input',e=>{
const query=e.target.value.toLowerCase().trim();
for(const card of document.querySelectorAll('#cards article'))card.hidden=!card.dataset.search.includes(query);
});
</script></body></html>
'@)
$html|Set-Content -LiteralPath (Join-Path $GalleryRoot 'index.html') -Encoding UTF8
Write-Output ('OVERVIEW_HTML_READY scenes='+$items.Count+' contacts='+$pageCount+' file='+ (Join-Path $GalleryRoot 'index.html'))
