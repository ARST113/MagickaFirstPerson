[CmdletBinding()]
param(
    [string]$GameDir,
    [string]$OutputDir
)

$ErrorActionPreference = 'Stop'
if (-not $GameDir) {
    $GameDir = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
}
if (-not $OutputDir) { $OutputDir = Join-Path $PSScriptRoot 'output' }
$modelsRoot = Join-Path $GameDir 'Content\Levels'
if (-not (Test-Path -LiteralPath $modelsRoot -PathType Container)) {
    throw "Missing Content/Levels: $modelsRoot"
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
$manifest = New-Object 'System.Collections.Generic.List[object]'
$xmlPaths = @(Get-ChildItem -LiteralPath $modelsRoot -Recurse -File -Filter '*.xml' |
    Sort-Object FullName)
$xnbPaths = @(Get-ChildItem -LiteralPath $modelsRoot -Recurse -File -Filter '*.xnb')
$xnbByName = @{}
foreach ($xnb in $xnbPaths) {
    $stem = $xnb.BaseName.ToLowerInvariant()
    if (-not $xnbByName.ContainsKey($stem)) {
        $xnbByName[$stem] = New-Object 'System.Collections.Generic.List[string]'
    }
    $xnbByName[$stem].Add($xnb.FullName)
}

foreach ($xmlFile in $xmlPaths) {
    $relativeXml = $xmlFile.FullName.Substring($modelsRoot.Length).TrimStart('\')
    try {
        $xmlDoc = New-Object System.Xml.XmlDocument
        $xmlDoc.XmlResolver = $null
        $xmlDoc.Load($xmlFile.FullName)
    } catch {
        $manifest.Add([pscustomobject]@{
            scene=$relativeXml; model=''; model_path=''; indoor=$null
            status='xml_error'; error=$_.Exception.Message
        })
        continue
    }
    if ($xmlDoc.DocumentElement.LocalName -ne 'Scene') { continue }
    $modelNode = $xmlDoc.DocumentElement.SelectSingleNode('./model')
    if ($null -eq $modelNode -or [string]::IsNullOrWhiteSpace($modelNode.InnerText)) {
        $manifest.Add([pscustomobject]@{
            scene=$relativeXml; model=''; model_path=''; indoor=$null
            status='no_model'; error=''
        })
        continue
    }

    $modelName = $modelNode.InnerText.Trim()
    $localXnb = Join-Path $xmlFile.DirectoryName ($modelName + '.xnb')
    $modelPath = ''
    $status = ''
    $errorText = ''
    if (Test-Path -LiteralPath $localXnb -PathType Leaf) {
        $modelPath = (Get-Item -LiteralPath $localXnb).FullName
        $status = 'ready'
    } elseif ($xnbByName.ContainsKey($modelName.ToLowerInvariant()) -and
        $xnbByName[$modelName.ToLowerInvariant()].Count -eq 1) {
        $modelPath = $xnbByName[$modelName.ToLowerInvariant()][0]
        $status = 'ready_shared'
    } elseif ($xnbByName.ContainsKey($modelName.ToLowerInvariant())) {
        $status = 'ambiguous_model'
        $errorText = 'Multiple XNB assets share model basename'
    } else {
        $status = 'missing_model'
        $errorText = 'No matching model XNB'
    }
    $indoorNode = $xmlDoc.DocumentElement.SelectSingleNode('./Indoor')
    $indoor = $null
    if ($indoorNode -ne $null) {
        $indoor = $indoorNode.InnerText.Trim().ToLowerInvariant() -eq 'true'
    }
    $manifest.Add([pscustomobject]@{
        scene=$relativeXml
        model=$modelName
        model_path=$modelPath
        indoor=$indoor
        status=$status
        error=$errorText
    })
}

$manifestPath = Join-Path $OutputDir 'scene_manifest.json'
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
$summary = $manifest | Group-Object status | Sort-Object Name | Select-Object Name,Count
$summary | Format-Table -AutoSize | Out-String -Width 180 |
    Set-Content -LiteralPath (Join-Path $OutputDir 'scan_summary.txt') -Encoding UTF8
Write-Output ("XML_FILES=" + $xmlPaths.Count)
Write-Output ("XNB_FILES=" + $xnbPaths.Count)
Write-Output ("SCENE_RECORDS=" + $manifest.Count)
foreach ($line in $summary) { Write-Output ($line.Name + '=' + $line.Count) }
Write-Output ("MANIFEST=" + $manifestPath)
