# Offline inventory of OnInteract locators. Read source models via the verified XNB decoder.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$research=(Resolve-Path -LiteralPath "$root\..").ProviderPath
$levels=(Resolve-Path -LiteralPath "$research\..\..\Content\Levels").ProviderPath
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('scan-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $reader=(Get-Content "$research\r13_map\SceneMap.cs" -Encoding UTF8 -Raw).
        Replace('string dir=AppDomain.CurrentDomain.BaseDirectory;','string dir=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));').
        Replace('r.ReadSingle().ToString("F4",CI)','r.ReadSingle().ToString("R",CI)').
        Replace('"{0:F4}\t{1:F4}\t{2:F4}"','"{0:R}\t{1:R}\t{2:R}"')
    Set-Content -LiteralPath "$work\SceneMap.cs" -Value $reader -Encoding UTF8
    $fw="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$fw\v3.5\csc.exe"
    if(!(Test-Path -LiteralPath $compiler)){ $compiler="$fw\v4.0.30319\csc.exe" }
    & $compiler /nologo /platform:x86 /nostdlib /noconfig "/reference:$fw\v2.0.50727\mscorlib.dll" "/reference:$fw\v2.0.50727\System.dll" "/out:$work\SceneMap.exe" "$work\SceneMap.cs" "$research\semantic_scene_catalog_20261125\SourceXnb.Clr2.cs"
    if($LASTEXITCODE){throw 'SceneMap compile failed'}
    $rows=@()
    $scenes=0
    $cache=@{}
    foreach($f in Get-ChildItem "$levels" -Recurse -Filter "*.xml" |Sort-Object FullName){
        $xml=[xml](Get-Content -LiteralPath $f.FullName -Encoding UTF8 -Raw)
        $items=@($xml.Scene.ChildNodes|Where-Object {$_.LocalName -eq "OnInteract"})
        if(!$items.Count){continue}
        $scenes++
        $model=[IO.Path]::GetFileNameWithoutExtension([string]$xml.Scene.model)
        if(!$model){$model=$f.BaseName}
        if(!$cache.ContainsKey($model)){
            $data=& "$work\SceneMap.exe" $model
            if($LASTEXITCODE){throw "Missing XNB reader for $model"}
            $points=@{}
            foreach($pt in $data |ConvertFrom-Csv -Delimiter ([char]9)){
                if($pt.type -eq "point"){$points[$pt.name]=$pt}
            }
            $cache[$model]=$points
        }
        foreach($item in $items){
            $pt=$cache[$model][$item.locator]
            $rows+=[pscustomobject]@{
                scene=$f.BaseName; model=$model; locator=$item.locator; kind=$item.type
                checkpoint=[int][bool]$item.triggerCheckpoint; initially_disabled=[int]($item.enabled -eq "false")
                radius=$pt.radius; x=$pt.x;y=$pt.y;z=$pt.z
            }
        }
    }
    $rows | Export-Csv -NoTypeInformation -Delimiter ([char]9) -Encoding UTF8 -LiteralPath "$root\on-interact.tsv"
    Write-Output ("Scenes {0}, models {1}, declarations {2}, missing radii {3}" -f $scenes,$cache.Count,$rows.Count,@($rows|Where-Object {!$_.radius}).Count)
    foreach($group in $rows|Group-Object kind){
        Write-Output ($group.Name+' ['+$group.Count+'] '+(($group.Group|Group-Object radius|ForEach-Object {$_.Name+' x'+$_.Count}) -join ', '))
    }
    Write-Output ('Checkpoints '+(($rows|Where-Object checkpoint|Group-Object radius|ForEach-Object {$_.Name+' x'+$_.Count}) -join ', '))
    $rows|Where-Object {!$_.radius}|ForEach-Object {Write-Output ("Missing locator: "+$_.scene+" "+$_.locator)}
} finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    if(Test-Path -LiteralPath $work -PathType Container){
        $resolved=(Resolve-Path -LiteralPath $work).ProviderPath
        if($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
           [IO.Path]::GetFileName($resolved) -match '^scan-[0-9a-f]{32}$'){
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
