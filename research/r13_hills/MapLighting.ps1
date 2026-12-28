# Scene lighting and coast measurements from Survey.ps1. No textures are exported.
$ErrorActionPreference='Stop'
$root=(Resolve-Path $PSScriptRoot).ProviderPath
$levels=(Resolve-Path "$root\..\..\..\Content\Levels").ProviderPath
$ci=[Globalization.CultureInfo]::InvariantCulture
function Format-Hill([double]$n){$n.ToString('0.##',$ci)}
function Read-Table([string]$file){Import-Csv -LiteralPath $file -Encoding UTF8 -Delimiter ([char]9)}
function Get-HillColor([double]$r,[double]$g,[double]$b){
    $v=@($r,$g,$b) | ForEach-Object {[int]([Math]::Pow([Math]::Max(0,[Math]::Min(1,$_)),1/2.2)*255)}
    '#{0:X2}{1:X2}{2:X2}' -f $v[0],$v[1],$v[2]
}
$scenes=Read-Table "$root\levels.tsv"
$lights=Read-Table "$root\lights.tsv"
$allPoints=Read-Table "$root\points.tsv"
$waters=Read-Table "$root\waters.tsv"
$svg=[Text.StringBuilder]::new()
function Add-Hill([string]$line){[void]$svg.AppendLine($line)}
Add-Hill '<svg xmlns="http://www.w3.org/2000/svg" width="1280" height="1440" viewBox="0 0 1280 1440">'
Add-Hill '<defs><style>text{font-family:Segoe UI,Arial,sans-serif;fill:#dce7ec} .small{font-size:13px;fill:#bacddc} .mid{font-weight:bold;font-size:19px}</style><marker id="a" markerWidth="7" markerHeight="7" refX="5" refY="3" orient="auto" markerUnits="strokeWidth"><path d="M0 0L6 3L0 6Z" fill="#fdedb8"/></marker></defs>'
Add-Hill '<rect width="1280" height="1440" fill="#101b28"/><text x="34" y="46" font-weight="bold" font-size="29">Свет и берег в Нагорье и Хавиндре</text>'
Add-Hill '<text x="34" y="77" font-size="16">13 сцен из XNB. Проекция XZ, ось X направлена вправо, Z вниз. Цветовые образцы показывают параметры света до обработки кадра.</text>'
Add-Hill '<text x="34" y="104" class="small">Светлые точки — центры навигационных треугольников. Цветные — источники света и их радиусы. Белый ободок отмечает прожектор. Стрелка показывает направление лучей.</text>'
Add-Hill '<text x="34" y="125" class="small">Голубая рамка — габариты штатной статической воды. Бирюзовые точки — край скалы на выбранной высоте. Ромб отмечает источник звука прибоя.</text>'
$i=0
$cueRows=@()
$rows=foreach($scene in $scenes){
    $id=$scene.scene
    $region=if($id.StartsWith('hl_')){'Highlands'}else{'Havindr'}
    [xml]$xml=Get-Content "$levels\$region\$id.xml" -Raw -Encoding UTF8
    $points=@()
    $markers=@()
    $noise=@()
    $sound=@($xml.SelectNodes('//*') | Where-Object {$_.LocalName -eq 'playSound' -and $_.cue -match 'amb_water_ocean|amb_birds_gulls'})
    $cut="";$profile=@()
    $markers=@($allPoints|Where-Object scene -eq $id)
    $points=@($markers|Where-Object name -eq 'nav')
    if ($points.Count -ne [int]$scene.nav_triangles) {throw "Navigation mismatch $id"}
    if($sound.Count){
        foreach($cue in $sound){
            $p=$markers|Where-Object name -eq $cue.area|Select-Object -First 1
            if ($null -eq $p) {throw "No locator $($cue.area) in $id"}
            if($cue.cue -match 'ocean'){$noise+=$p}
            $cueRows+=[PSCustomObject]@{scene=$id;cue=$cue.cue;locator=$cue.area;x=$p.x;y=$p.y;z=$p.z;radius=$cue.radius}
        }
    }
    $sub=@($lights|Where-Object scene -eq $id)
    $direct=@($sub | Where-Object type -eq 'Directional')
    $local=@($sub | Where-Object type -ne 'Directional')
    $w=@($waters | Where-Object scene -eq $id)
    if($sub.Count -ne [int]$scene.lights -or $w.Count -ne [int]$scene.water_meshes){throw "Counts differ $id"}
    $xx=@();$zz=@()
    foreach($p in $points+$local+$noise){$xx+=[double]$p.x;$zz+=[double]$p.z}
    if($scene.min_x -ne ''){$xx+=([double]$scene.min_x),([double]$scene.max_x);$zz+=([double]$scene.min_z),([double]$scene.max_z)}
    if($id -ne 'hl_s2' -and $w.Count){
        $xx+=([double]$w[0].min_x),([double]$w[0].max_x)
        $zz+=([double]$w[0].min_z),([double]$w[0].max_z)
    }
    $mx=$xx|Measure-Object -Minimum -Maximum
    $mz=$zz|Measure-Object -Minimum -Maximum
    $scale=[Math]::Min(268/($mx.Maximum-$mx.Minimum),221/($mz.Maximum-$mz.Minimum))
    function Get-HillX([double]$v){Format-Hill (146+($v-($mx.Minimum+$mx.Maximum)*.5)*$scale)}
    function Get-HillZ([double]$v){Format-Hill (164+($v-($mz.Minimum+$mz.Maximum)*.5)*$scale)}
    $ox=28+($i%4)*308;$oy=148+[Math]::Floor($i/4)*314
    Add-Hill ("<g transform='translate($ox,$oy)'><rect width='298' height='302' fill='#172838' rx='8'/><rect x='8' y='42' width='282' height='244' rx='5' fill='#101c27'/><text x='14' y='27' class='mid'>$id</text><text x='281' y='27' text-anchor='end' class='small'>источников $($sub.Count)</text>")
    Add-Hill "<clipPath id='clip$i'><rect x='8' y='42' width='282' height='244'/></clipPath><g clip-path='url(#clip$i)'>"
    if($id -ne 'hl_s2' -and $w.Count){
        $a=$w[0]
        Add-Hill "<rect x='$(Get-HillX $a.min_x)' y='$(Get-HillZ $a.min_z)' width='$(Format-Hill (([double]$a.max_x-[double]$a.min_x)*$scale))' height='$(Format-Hill (([double]$a.max_z-[double]$a.min_z)*$scale))' fill='#17668b' fill-opacity='.27' stroke='#59bde8' stroke-dasharray='3 3'/>"
    }
    if(Test-Path "$root\$id-cliff.tsv"){
        $cut=if($id -eq 'hl_s3'){-22}elseif($id -eq 'hl_s4'){-17}else{-27}
        $profile=@(Read-Table "$root\$id-cliff.tsv"|Where-Object slice_y -eq "$cut")
        foreach($p in $profile){
            Add-Hill "<circle cx='$(Get-HillX $p.x_last)' cy='$(Get-HillZ $p.z)' r='1.65' fill='#30e1d7'/>"
        }
    }
    foreach($p in $points){
        Add-Hill "<circle cx='$(Get-HillX $p.x)' cy='$(Get-HillZ $p.z)' r='1.65' fill='#aac0d9' fill-opacity='.86'/>"
    }
    foreach($p in $noise){
        Add-Hill "<path transform='translate($(Get-HillX $p.x),$(Get-HillZ $p.z))' d='M0 -5L5 0L0 5L-5 0Z' fill='#6aefff' stroke='#14202a'/>"
    }
    foreach($p in $local){
        $fl=Get-HillColor $p.diffuse_r $p.diffuse_g $p.diffuse_b
        $edge=if($p.type -eq 'Spot'){'#fff'}else{'#121d24'}
        Add-Hill "<g transform='translate($(Get-HillX $p.x),$(Get-HillZ $p.z))'><title>$($p.name)</title><circle r='$(Format-Hill ([double]$p.radius*$scale))' fill='$fl' fill-opacity='.055' stroke='$fl' stroke-opacity='.23'/><circle r='2.9' fill='$fl' stroke='$edge'/></g>"
    }
    Add-Hill '</g>'
    $dim=if($direct.Count){
        $sun=$direct[0]
        $fc=Get-HillColor $sun.diffuse_r $sun.diffuse_g $sun.diffuse_b
        $ac=Get-HillColor $sun.ambient_r $sun.ambient_g $sun.ambient_b
        $len=[Math]::Sqrt([double]$sun.dx*[double]$sun.dx+[double]$sun.dz*[double]$sun.dz)
        $dx=Format-Hill (258+17*[double]$sun.dx/$len)
        $dy=Format-Hill (74+17*[double]$sun.dz/$len)
        Add-Hill "<rect x='15' y='48' width='34' height='12' fill='$fc'/><rect x='15' y='60' width='34' height='12' fill='$ac'/><circle cx='258' cy='74' r='25' fill='#101b28' opacity='.85'/><path d='M258 74 L$dx $dy' stroke='#fdedb8' stroke-width='1.9' marker-end='url(#a)'/>"
        "$($sun.diffuse_r),$($sun.diffuse_g),$($sun.diffuse_b)"
    }else{''}
    $bar=if($scale -gt 5){5}elseif($scale -gt 2){10}elseif($scale -gt 1){20}else{50}
    Add-Hill "<path d='M16 270h$(Format-Hill ($bar*$scale))' stroke='#a7c3d6' stroke-width='2'/><text class='small' x='16' y='264'>$bar м</text>"
    $caption=if($id -eq 'hl_s2'){'2 подвижные панели'}elseif($cut -ne ''){"Срез Y = $cut м"}elseif($id -eq 'havindr_s5HBF'){'Вне основного маршрута'}elseif([int]$scene.water_meshes -gt 0){'Море'}else{'Воды нет'}
    Add-Hill "<text x='282' y='278' class='small' text-anchor='end'>$caption</text></g>"
    $i++
    [PSCustomObject]@{scene=$id;indoor_xml=[string]$xml.Scene.Indoor;light_count=$sub.Count;directional=$direct.Count;local=$local.Count;directional_diffuse=$dim;water=$w.Count;coast_sound_count=$noise.Count;disable_light_xml=@($xml.SelectNodes('//disableLight')).Count;coast_slice_y=$cut;nav_centres=$points.Count}
}
Add-Hill '<text x="369" y="1160" class="mid">Как читать схемы</text>'
Add-Hill '<g class="small"><text x="369" y="1196">В каждом блоке свой масштаб. Верхний образец слева показывает направленный свет, нижний — рассеянный.</text><text x="369" y="1224">У прожекторов показан радиус действия. Форма конуса, перекрытия и тени в схеме не рассчитываются.</text><text x="369" y="1252">В hl_s2 вода прикреплена к подвижным частям, поэтому её локальные координаты не нанесены на карту мира.</text><text x="369" y="1280">В hl_s3 и hl_s4 океан обозначен звуком прибоя. Штатная поверхность воды есть в hl_s1 и hl_s5BF.</text><text x="369" y="1308">Для среза выбран самый восточный участок скалы на каждой строке с шагом 2 м.</text><text x="369" y="1336">Показаны исходные источники света XNB. В игре отдельные огни могут погаснуть по сценарию.</text></g>'
Add-Hill '</svg>'
$rows | Export-Csv "$root\scene-summary.tsv" -Delimiter ([char]9) -NoTypeInformation -Encoding UTF8
$cueRows | Export-Csv "$root\ocean-locators.tsv" -Delimiter ([char]9) -NoTypeInformation -Encoding UTF8
$doc=[xml]$svg.ToString()
Set-Content "$root\lighting.svg" -Value $svg.ToString() -Encoding UTF8
Write-Output "PASS $i lighting panels, $($lights.Count) lights, $($cueRows.Count) ocean / gull locators"
