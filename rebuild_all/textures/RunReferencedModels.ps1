# Offline probe/decode of only Content/Models XNBs referenced by all-scene MTL.
# All writes are isolated to textures/, never to Content or existing .blend.
param(
    [ValidateSet('Probe','Decode')][string]$Mode='Probe',
    [ValidateRange(1,1000)][int]$MaxFiles=100,
    [switch]$Execute
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$tool=[System.IO.Path]::GetFullPath($PSScriptRoot)
$game=[System.IO.Path]::GetFullPath((Join-Path $tool '..\..\..'))
$models=[System.IO.Path]::GetFullPath((Join-Path $game 'Content\Models'))
$pngRoot=[System.IO.Path]::GetFullPath((Join-Path $tool 'png_models'))
$sourceCSV=Join-Path $tool 'material_sidecars\source_assets_sha256.csv'
$catalog=Join-Path $tool 'material_sidecars\models_reader_probe.csv'
$decoder=Join-Path $tool 'XnbTextureDecode.exe'
if(!(Test-Path -LiteralPath $sourceCSV -PathType Leaf)){
    throw 'Missing source_assets_sha256.csv. Run RefreshMaterialCoverage.ps1 -WriteSidecars.'
}
$all=@(Import-Csv -LiteralPath $sourceCSV |
    Where-Object {$_.source_root -eq 'Content/Models'} |
    Sort-Object source_relative)
$entries=@($all|Select-Object -First $MaxFiles)
$safe=$tool.TrimEnd('\')+'\'
if(!$pngRoot.StartsWith($safe,[StringComparison]::OrdinalIgnoreCase)){
    throw 'Unsafe png_models root'
}
$drive=(Get-PSDrive -Name ([System.IO.Path]::GetPathRoot($tool).Substring(0,1)))
Write-Host ("MODELS mode={0} referenced={1} selected={2} execute={3} freeMB={4}" -f
    $Mode,$all.Count,$entries.Count,$Execute,[math]::Floor($drive.Free/1MB))
if($drive.Free -lt 1GB){throw 'Disk space below 1GiB'}
if(!$Execute){
    $entries|Select-Object -First 8|ForEach-Object{Write-Host ('WOULD_'+$Mode+' '+$_.source_relative)}
    return
}
$index=@{}
if($Mode -eq 'Decode'){
    if(!(Test-Path -LiteralPath $catalog -PathType Leaf)){
        throw 'Missing models_reader_probe.csv; run -Mode Probe -Execute first.'
    }
    foreach($i in @(Import-Csv -LiteralPath $catalog)){
        $index[([string]$i.source_relative).ToLowerInvariant()]=$i
    }
}
$runFolder=Join-Path $tool ('models_'+$Mode.ToLowerInvariant()+'_'+(Get-Date -Format 'yyyyMMdd_HHmmss_fff'))
if(Test-Path -LiteralPath $runFolder){throw ('Already exists: '+$runFolder)}
$null=New-Item -ItemType Directory -Path $runFolder
$logRoot=Join-Path $runFolder 'logs'
$null=New-Item -ItemType Directory -Path $logRoot
$rows=New-Object 'System.Collections.Generic.List[object]'
for($n=0;$n -lt $entries.Count;$n++){
    $asset=$entries[$n]
    $rel=[string]$asset.source_relative
    $source=[IO.Path]::GetFullPath((Join-Path $models $rel.Replace('/','\')))
    $output=[IO.Path]::GetFullPath((Join-Path $pngRoot ([IO.Path]::ChangeExtension($rel,'.png').Replace('/','\'))))
    if(!$source.StartsWith($models.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase) -or
       !$output.StartsWith($safe,[StringComparison]::OrdinalIgnoreCase)){
        throw ('Asset path escaped source/output root: '+$rel)
    }
    $status='PENDING';$reader='';$format='';$sha='';$pngsha='';$pngbytes=0
    $exit=-1;$message='';$stdout='';$stderr=''
    if(!(Test-Path -LiteralPath $source -PathType Leaf)){$status='SOURCE_MISSING'}
    else{
        $sha=(Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
        if($sha -cne ([string]$asset.original_sha256).ToLowerInvariant()){
            $status='SOURCE_SHA_CHANGED'
        }
    }
    if($Mode -eq 'Decode' -and $status -eq 'PENDING'){
        if(!$index.ContainsKey($rel.ToLowerInvariant())){$status='MISSING_PROBE'}
        else {
            $record=$index[$rel.ToLowerInvariant()]
            $reader=[string]$record.reader
            $format=[string]$record.surface_format
            if($record.status -ne 'TEXTURE2D'){$status='SKIP_NON_TEXTURE2D'}
        }
    }
    if($Mode -eq 'Decode' -and $status -eq 'PENDING' -and
       (Test-Path -LiteralPath $output -PathType Leaf)){
        $status='SKIP_EXISTING'
        $pngbytes=(Get-Item -LiteralPath $output).Length
        $pngsha=(Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    if($status -eq 'PENDING'){
        if($Mode -eq 'Decode'){
            $parent=Split-Path -Parent $output
            if(!(Test-Path -LiteralPath $parent)){
                $null=New-Item -ItemType Directory -Force -Path $parent
            }
        }
        $argsText='probe "'+$source+'"'
        if($Mode -eq 'Decode'){$argsText='decode "'+$source+'" "'+$output+'"'}
        $psi=New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName=$decoder
        $psi.Arguments=$argsText
        $psi.UseShellExecute=$false
        $psi.CreateNoWindow=$true
        $psi.RedirectStandardOutput=$true
        $psi.RedirectStandardError=$true
        $p=[System.Diagnostics.Process]::Start($psi)
        try{
            $timeout=-not $p.WaitForExit(30000)
            if($timeout){$p.Kill();$p.WaitForExit();$exit=-2}
            else{$exit=$p.ExitCode}
            $stdout=$p.StandardOutput.ReadToEnd()
            $stderr=$p.StandardError.ReadToEnd()
            if($timeout){$stderr += [Environment]::NewLine+'ERROR: decoder timeout'}
        }finally{$p.Dispose()}
        $logBase=Join-Path $logRoot ('{0:D3}_{1}' -f ($n+1),[IO.Path]::GetFileNameWithoutExtension($rel))
        [IO.File]::WriteAllText(($logBase+'.stdout.log'),$stdout,[Text.Encoding]::UTF8)
        [IO.File]::WriteAllText(($logBase+'.stderr.log'),$stderr,[Text.Encoding]::UTF8)
        if($stdout -match '(?m)^reader=(.+?) schema='){$reader=$matches[1].Trim()}
        if($stdout -match '(?m)^surface_format=\d+ \(([^)]+)\)'){$format=$matches[1]}
        if($stderr -match 'Not a Texture2DReader: ([^\r\n]+)'){$reader=$matches[1].Trim()}
        if($exit -eq 0 -and $Mode -eq 'Probe'){$status='TEXTURE2D'}
        elseif($exit -eq 0 -and $Mode -eq 'Decode' -and
               (Test-Path -LiteralPath $output -PathType Leaf)){
            try{
                $image=[System.Drawing.Image]::FromFile($output)
                try{if($image.Width -le 0 -or $image.Height -le 0){throw 'Invalid PNG dimensions'}}
                finally{$image.Dispose()}
                $status='OK'
                $pngbytes=(Get-Item -LiteralPath $output).Length
                $pngsha=(Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
            }catch{$status='INVALID_PNG';$message=$_.Exception.Message}
        }elseif($exit -ne 0){
            $status=if($reader -and $reader -notmatch 'Texture2DReader'){'NON_TEXTURE2D'}else{'ERROR'}
            if($stderr -match '(?m)^ERROR: (.+)$'){$message=$matches[1].Trim()}
            else{$message=($stderr.Trim() -split '[\r\n]+'|Select-Object -First 1)}
        }else{$status='OUTPUT_MISSING'}
    }
    $rows.Add([PSCustomObject]@{
        source_root='Content/Models';source_relative=$rel;
        source_sha256=$sha;source_bytes=[long]$asset.source_bytes;
        root_reference_count=[int]$asset.use_count;scene_count=[int]$asset.scene_count;
        status=$status;exit_code=$exit;reader=$reader;surface_format=$format;
        png_relative=if($Mode -eq 'Decode'){'png_models/'+[IO.Path]::ChangeExtension($rel,'.png').Replace('\','/')}else{''};
        png_bytes=[long]$pngbytes;png_sha256=$pngsha;message=$message
    })
    if(($n+1)%10 -eq 0 -or $status -in @('NON_TEXTURE2D','ERROR','SOURCE_MISSING','SOURCE_SHA_CHANGED') -or
       $n -eq $entries.Count-1){
        Write-Host ("{0}: {1}/{2} status={3} kind={4} source={5}" -f
            $Mode,($n+1),$entries.Count,$status,$format,$rel)
    }
}
$csv=Join-Path $runFolder 'status.csv'
$rows|Export-Csv -LiteralPath $csv -NoTypeInformation -Encoding UTF8
if($Mode -eq 'Probe'){$rows|Export-Csv -LiteralPath $catalog -NoTypeInformation -Encoding UTF8}
$summary=[PSCustomObject]@{
    mode=$Mode;referenced_models=$all.Count;processed=$rows.Count;
    status_counts=@($rows|Group-Object status|ForEach-Object{@{status=$_.Name;count=$_.Count}});
    format_counts=@($rows|Where-Object {$_.status -in @('TEXTURE2D','OK')}|
        Group-Object surface_format|ForEach-Object{@{format=$_.Name;count=$_.Count}});
    source_prefix='Content/Models';output_prefix='FirstPersonMod/rebuild_all/textures/png_models';
    status_csv=$csv
}
$summary|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $runFolder 'summary.json') -Encoding UTF8
Write-Host ('FINAL '+($summary|ConvertTo-Json -Compress -Depth 6))
