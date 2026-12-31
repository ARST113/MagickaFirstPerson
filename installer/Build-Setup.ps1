[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$StageDir,
    [Parameter(Mandatory=$true)][ValidatePattern('^R[0-9]{2,4}[a-z]$')][string]$Version,
    [Parameter(Mandatory=$true)][string]$OutputDir
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stage = (Resolve-Path -LiteralPath $StageDir).Path
$out = [IO.Directory]::CreateDirectory($OutputDir).FullName
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$zip = Join-Path $out ('SetupPayload-' + [Guid]::NewGuid().ToString('N') + '.zip')
$target = Join-Path $out 'Magicka-FPS-Setup.exe'
$temporaryExe = Join-Path $out ('SetupBuild-' + [Guid]::NewGuid().ToString('N') + '.exe')
# Explicit allow-list. The patches are applied to the user's own game on install.
$files = [ordered]@{}
$files['Mono.Cecil.LICENSE.txt'] = Join-Path $PSScriptRoot 'Mono.Cecil.LICENSE.txt'
foreach($name in 'PatchMagicka.exe','PatchPolygonHead.exe','Mono.Cecil.dll','Mono.Cecil.Rocks.dll') {
    $files['tools/'+$name] = Join-Path $stage $name
}
$files['Magicka-FPS.exe'] = Join-Path $out 'Magicka-FPS.exe'
$files['game_test/MagickaFirstPerson.dll'] = Join-Path $stage 'MagickaFirstPerson.dll'
$files['game_test/MagickaFirstPerson.ini'] = Join-Path (Split-Path $PSScriptRoot -Parent) 'MagickaFirstPerson.ini'
foreach($file in $files.Values) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Required file not found $file" }
    if ((Get-Item -LiteralPath $file).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Expected a regular file $file" }
}
$expectedExe = (Get-FileHash -LiteralPath (Join-Path $stage 'Magicka.FPS.staged.exe') -Algorithm SHA256).Hash
$expectedRenderer = (Get-FileHash -LiteralPath (Join-Path $stage 'PolygonHead.FPS.staged.dll') -Algorithm SHA256).Hash
try {
    $archive = [IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
    try {
        $manifest = [Collections.Generic.List[string]]::new()
        $manifest.Add($Version)
        $manifest.Add($expectedExe)
        $manifest.Add($expectedRenderer)
        foreach($key in $files.Keys) {
            $path = $files[$key]
            $manifest.Add((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash + ' ' + $key)
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $path, $key, [IO.Compression.CompressionLevel]::Optimal)
        }
        $writer = [IO.StreamWriter]::new($archive.CreateEntry('release.txt').Open(), [Text.UTF8Encoding]::new($false))
        try { foreach($line in $manifest) { $writer.WriteLine($line) } } finally { $writer.Dispose() }
    } finally { $archive.Dispose() }

    $opts = @('/nologo','/target:winexe','/optimize+','/platform:anycpu','/codepage:65001',
        '/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll','/reference:System.IO.Compression.dll',
        '/reference:Microsoft.CSharp.dll',"/resource:$zip,Payload","/out:$temporaryExe")
    $icon = Join-Path $PSScriptRoot 'Launcher.ico'
    if (Test-Path -LiteralPath $icon -PathType Leaf) { $opts += "/win32icon:$icon" }
    & $csc @opts (Join-Path $PSScriptRoot 'Setup.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed' }
    Copy-Item -LiteralPath $temporaryExe -Destination $target -Force
    Get-FileHash -LiteralPath $target -Algorithm SHA256 | Format-List Path,Hash
} finally {
    foreach($path in $zip,$temporaryExe) {
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
}
