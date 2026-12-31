[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidatePattern('^[Rr][0-9]{1,4}[A-Za-z]?[0-9]{0,2}$')]
    [string]$Version,

    [Parameter(Mandatory=$true)]
    [string]$OutputDir
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$icon = Join-Path $PSScriptRoot 'Launcher.ico'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Launcher.cs'), [Text.Encoding]::UTF8)
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) { throw 'The .NET Framework 4 compiler is required.' }
$directory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)
[void][IO.Directory]::CreateDirectory($directory)
$destination = Join-Path $directory 'Magicka-FPS.exe'
$stamped = Join-Path $directory ('Launcher-' + [Guid]::NewGuid().ToString('N') + '.cs')
try {
    [IO.File]::WriteAllText($stamped, $source.Replace('@BUILD@', $Version), [Text.UTF8Encoding]::new($true))
    & $compiler /nologo /target:winexe /platform:anycpu /optimize+ /utf8output /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/win32icon:$icon" "/out:$destination" $stamped
    if ($LASTEXITCODE -ne 0) { throw 'Launcher build failed.' }
    Write-Host "Built $destination ($Version)"
}
finally {
    if (Test-Path -LiteralPath $stamped -PathType Leaf) { Remove-Item -LiteralPath $stamped }
}
