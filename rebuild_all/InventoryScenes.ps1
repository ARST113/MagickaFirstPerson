[CmdletBinding()]
param([string]$GameDir, [string]$OutputDir)

$ErrorActionPreference = 'Stop'
if (-not $GameDir) { $GameDir = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
if (-not $OutputDir) { $OutputDir = Join-Path $PSScriptRoot 'output' }
$manifestPath = Join-Path $OutputDir 'scene_manifest.json'
if (-not (Test-Path $manifestPath)) {
    & (Join-Path $PSScriptRoot 'ScanLevels.ps1') -GameDir $GameDir -OutputDir $OutputDir
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw 'Scene scan failed.' }
}
$probeSource = Join-Path $PSScriptRoot '..\research\map'
$probe = Join-Path $OutputDir 'bin\XnbProbe.exe'
$probeConfig = Join-Path $OutputDir 'bin\XnbProbe.exe.config'
$inventoryDir = Join-Path $OutputDir 'inventory'
$statusPath = Join-Path $OutputDir 'inventory_status.csv'
$rawLog = Join-Path $OutputDir 'inventory_raw.log'
New-Item -ItemType Directory -Path (Split-Path -Parent $probe),$inventoryDir -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $probeSource 'XnbProbe.exe') -Destination $probe -Force
Copy-Item -LiteralPath (Join-Path $probeSource 'XnbProbe.exe.config') -Destination $probeConfig -Force

$manifestItems = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$scenes = @($manifestItems |
    Where-Object { $_.status -like 'ready*' -and $_.model_path } |
    Sort-Object scene)
if ($scenes.Count -eq 0) { throw 'Manifest has no model scenes to inventory.' }
$header = 'time,scene,status,meshes_inventory,bytes,detail'
Set-Content -LiteralPath $statusPath -Value $header -Encoding UTF8
"Start $(Get-Date -Format o): $($scenes.Count) scenes; one XNB probe at a time" |
    Set-Content -LiteralPath $rawLog -Encoding UTF8

function Append-Status([string]$scene, [string]$status, [string]$path,
    [string]$detail) {
    $info = [pscustomobject]@{
        time=(Get-Date -Format o)
        scene=$scene
        status=$status
        meshes_inventory=$path
        bytes=if ($path -and (Test-Path -LiteralPath $path)) {
            (Get-Item -LiteralPath $path).Length
        } else { 0 }
        detail=$detail
    }
    $csvLine = $info | ConvertTo-Csv -NoTypeInformation | Select-Object -Last 1
    Add-Content -LiteralPath $statusPath -Value $csvLine -Encoding UTF8
}

$ok = 0
$failed = 0
foreach ($scene in $scenes) {
    $safeScene = ($scene.scene -replace '[\\/]', [IO.Path]::DirectorySeparatorChar)
    $target = Join-Path $inventoryDir ([IO.Path]::ChangeExtension($safeScene,'.json'))
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    if (Test-Path -LiteralPath $target -PathType Leaf) {
        Append-Status $scene.scene 'existing' $target ''
        $ok++
        continue
    }
    $scratch = Join-Path (Split-Path -Parent $probe) ('INVENTORY_' +
        [IO.Path]::GetFileNameWithoutExtension($scene.model_path) + '.json')
    if (Test-Path -LiteralPath $scratch) { Remove-Item -LiteralPath $scratch -Force }
    # Some installed DLC model XNBs have unsupported or malformed streams.
    # Capture the diagnostic and continue with other scenes instead of
    # aborting the entire unattended job on a native stderr record.
    $priorPreference = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $results = @(& $probe $scene.model_path 2>&1)
        $resultCode = $LASTEXITCODE
    } catch {
        $results = @($_.Exception.Message)
        $resultCode = -1
    } finally {
        $ErrorActionPreference = $priorPreference
    }
    Add-Content -LiteralPath $rawLog -Value (
        "Scene $($scene.scene), model=$($scene.model_path), exit=$resultCode" +
        [Environment]::NewLine + ($results -join [Environment]::NewLine))
    if ($resultCode -eq 0 -and (Test-Path -LiteralPath $scratch)) {
        Move-Item -LiteralPath $scratch -Destination $target
        Append-Status $scene.scene 'ok' $target ''
        $ok++
    } else {
        Append-Status $scene.scene 'failed' '' ("Exit " + $resultCode)
        $failed++
    }
    if (($ok + $failed) % 10 -eq 0) {
        Write-Output "Inventory progress: $($ok + $failed)/$($scenes.Count); ok=$ok failed=$failed"
    }
}
Write-Output "Inventory complete: $ok/$($scenes.Count) success, $failed failures"
if ($failed -gt 0) { exit 3 }
