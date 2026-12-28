# CPU-conservative sequential Texture2D -> PNG conversion with per-file outcomes.
# Dry-run by default. Explicit -Execute required. Paths remain inside textures/.
param(
    [switch]$Execute,
    [ValidateRange(1,10000)][int]$MaxFiles = 696,
    [ValidateRange(128,8192)][int]$MinFreeMB = 1024,
    [ValidateRange(32,8192)][int]$MaxNewPngMB = 1024,
    [ValidateRange(60,3600)][int]$MaxElapsedSeconds = 1800,
    [ValidateRange(0,500)][int]$PauseMilliseconds = 25
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$toolRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$gameRoot = [System.IO.Path]::GetFullPath((Join-Path $toolRoot '..\..\..'))
$sourceRoot = [System.IO.Path]::GetFullPath((Join-Path $gameRoot 'Content\Levels\Textures'))
$outputRoot = [System.IO.Path]::GetFullPath((Join-Path $toolRoot 'png'))
$decoder = Join-Path $toolRoot 'XnbTextureDecode.exe'
$safePrefix = $toolRoot.TrimEnd('\') + '\'
if (-not $outputRoot.StartsWith($safePrefix,[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Output root is not within isolated textures/'
}
if (-not (Test-Path -LiteralPath $decoder -PathType Leaf)) {
    throw 'XnbTextureDecode.exe missing'
}
$items = @(Get-ChildItem -LiteralPath $sourceRoot -Recurse -File -Filter '*.xnb' |
    Sort-Object FullName | Select-Object -First $MaxFiles)
$driveName = [System.IO.Path]::GetPathRoot($toolRoot).Substring(0,1)
$drive = Get-PSDrive -Name $driveName
$freeMB = [math]::Floor($drive.Free / 1MB)
Write-Host ("Texture batch plan: files={0}; single process; dry_run={1}; free={2} MB; minimum_free={3} MB; cap_new={4} MB" -f
    $items.Count,(-not $Execute),$freeMB,$MinFreeMB,$MaxNewPngMB)
if ($freeMB -lt $MinFreeMB) { throw 'Insufficient free disk at preflight' }
if (-not $Execute) {
    $items | Select-Object -First 6 | ForEach-Object { Write-Host ('WOULD_DECODE '+$_.FullName) }
    Write-Host 'No decoder launched. Re-run with -Execute ONLY after authorization.'
    return
}

# Every run has isolated status and per-file logs, while PNGs retain stable
# source-relative destination names. No log or PNG from an earlier run is erased.
$run = Join-Path $toolRoot ('batch_' + (Get-Date -Format 'yyyyMMdd_HHmmss_fff'))
if (Test-Path -LiteralPath $run) { throw ('Run folder already exists: '+$run) }
$null = New-Item -ItemType Directory -Path $run
$logRoot = Join-Path $run 'logs'
$null = New-Item -ItemType Directory -Path $logRoot
$jsonl = Join-Path $run 'status.ndjson'
$start = Get-Date
$newBytes = [long]0
$success = 0
$skipped = 0
$failed = 0
$stopped = $false
$rows = New-Object 'System.Collections.Generic.List[object]'
Write-Host ('run_status_folder='+$run)

for($i=0; $i -lt $items.Count; ++$i) {
    $f = $items[$i]
    $elapsed = ((Get-Date) - $start).TotalSeconds
    if($elapsed -gt $MaxElapsedSeconds) {
        Write-Warning 'Maximum run duration reached; stopping without further decoders.'
        $stopped = $true
        break
    }
    $currentFreeMB = [math]::Floor(((Get-PSDrive -Name $driveName).Free) / 1MB)
    if($currentFreeMB -lt $MinFreeMB -or $newBytes -gt ([long]$MaxNewPngMB * 1MB)) {
        Write-Warning 'Disk/new-output budget reached; stopping without further decoders.'
        $stopped = $true
        break
    }

    $relative = $f.FullName.Substring($sourceRoot.TrimEnd('\').Length).TrimStart('\')
    $pngRelative = [System.IO.Path]::ChangeExtension($relative, '.png')
    $out = [System.IO.Path]::GetFullPath((Join-Path $outputRoot $pngRelative))
    if (-not $out.StartsWith($safePrefix,[StringComparison]::OrdinalIgnoreCase)) {
        throw ('Unsafe output path: '+$out)
    }
    $name = ('{0:D4}_{1}' -f ($i+1),$f.BaseName)
    $log = Join-Path $logRoot ($name+'.stdout.log')
    $stderr = Join-Path $logRoot ($name+'.stderr.log')
    $status = 'UNSET'
    $exit = -1
    $message = ''
    $kind = ''
    $width = 0
    $height = 0
    $existing = Test-Path -LiteralPath $out -PathType Leaf
    if ($existing) {
        $status = 'SKIP_EXISTING'
        $exit = 0
        ++$skipped
    }
    else {
        $parent = Split-Path -Parent $out
        if (-not (Test-Path -LiteralPath $parent)) {
            $null = New-Item -Path $parent -ItemType Directory -Force
        }
        # One synchronous process. Stdout/stderr go directly to per-item disk
        # files; no accumulation and no retries, even on unsupported formats.
        $quotedIn = '"'+$f.FullName+'"'
        $quotedOut = '"'+$out+'"'
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $decoder
        $psi.Arguments = 'decode '+$quotedIn+' '+$quotedOut
        $psi.UseShellExecute = $false
        $psi.CreateNoWindow = $true
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        # Reader outputs are capped in practice at a few KB; read after exit
        # only because the child emits <20 mip records (strict reader bound).
        $process = [System.Diagnostics.Process]::Start($psi)
        try {
            # Decoder emits at most 19 mip records, so output pipes remain
            # small while WaitForExit is bounded. Kill a stalled child before
            # launching the next one; no concurrent decoder can survive here.
            $timedOut = -not $process.WaitForExit(30000)
            if ($timedOut) {
                $process.Kill()
                $process.WaitForExit()
                $exit = -2
            } else { $exit = $process.ExitCode }
            $stdoutText = $process.StandardOutput.ReadToEnd()
            $stderrText = $process.StandardError.ReadToEnd()
            if ($timedOut) { $stderrText += "`r`nERROR: decoder exceeded 30-second per-file timeout" }
        }
        finally { $process.Dispose() }
        [System.IO.File]::WriteAllText($log,$stdoutText,[System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText($stderr,$stderrText,[System.Text.Encoding]::UTF8)
        if ($stdoutText -match '(?m)^surface_format=\d+ \(([^)]+)\) size=(\d+)x(\d+)') {
            $kind = $matches[1]; $width = [int]$matches[2]; $height = [int]$matches[3]
        }
        if($exit -eq 0 -and (Test-Path -LiteralPath $out -PathType Leaf)) {
            try {
                $image = [System.Drawing.Image]::FromFile($out)
                try {
                    if($image.Width -ne $width -or $image.Height -ne $height) {
                        throw ('Unexpected PNG dimensions: '+$image.Width+'x'+$image.Height)
                    }
                } finally { $image.Dispose() }
                $status='OK'
                ++$success
                $newBytes += (Get-Item -LiteralPath $out).Length
            } catch {
                $status='INVALID_OUTPUT'
                $message=$_.Exception.Message
                ++$failed
            }
        }
        else {
            $status='ERROR'
            if($stderrText -match '(?m)^ERROR: (.+)$') {$message=$matches[1]}
            else { $message=($stderrText.Trim() -split "\r?\n" | Select-Object -First 1) }
            ++$failed
        }
    }
    $record = [PSCustomObject]@{
        index=$i+1; xnb_relative=$relative.Replace('\','/');
        output_relative=$pngRelative.Replace('\','/');
        source_bytes=[long]$f.Length;
        status=$status; exit_code=$exit; surface_format=$kind;
        width=$width; height=$height;
        png_bytes=if(Test-Path -LiteralPath $out -PathType Leaf){[long](Get-Item -LiteralPath $out).Length}else{[long]0};
        message=$message; log_stdout=if($existing){''}else{[System.IO.Path]::GetFileName($log)};
        log_stderr=if($existing){''}else{[System.IO.Path]::GetFileName($stderr)}
    }
    $rows.Add($record)
    Add-Content -LiteralPath $jsonl -Value ($record | ConvertTo-Json -Compress) -Encoding UTF8
    if (($i+1) % 25 -eq 0 -or $status -in @('ERROR','INVALID_OUTPUT') -or $i -eq $items.Count-1) {
        Write-Host ("processed={0}/{1} success={2} skip={3} failure={4} newMB={5:N1} last={6} {7}" -f
            ($i+1),$items.Count,$success,$skipped,$failed,($newBytes/1MB),$status,$relative)
    }
    if($PauseMilliseconds -gt 0){Start-Sleep -Milliseconds $PauseMilliseconds}
}
$csv=Join-Path $run 'status.csv'
$rows | Export-Csv -LiteralPath $csv -NoTypeInformation -Encoding UTF8
$report=[PSCustomObject]@{
    schema='magicka-texture-batch-v1'
    source_root='Content/Levels/Textures'
    output_root='FirstPersonMod/rebuild_all/textures/png'
    scheduled=$items.Count; processed=$rows.Count;
    success=$success; existing_skipped=$skipped; failed=$failed;
    stopped_by_budget=$stopped;
    new_png_bytes=$newBytes;
    elapsed_seconds=[math]::Round(((Get-Date)-$start).TotalSeconds,1);
    statuses=@($rows|Group-Object status|ForEach-Object {@{status=$_.Name;count=$_.Count}})
    native_format_decoded=@($rows|Where-Object {$_.status -eq 'OK'}|Group-Object surface_format|ForEach-Object {@{format=$_.Name;count=$_.Count}})
    status_csv=$csv; status_ndjson=$jsonl
}
$report|ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $run 'summary.json') -Encoding UTF8
Write-Host ('FINAL '+($report|ConvertTo-Json -Compress -Depth 6))
