param([Parameter(Mandatory=$true)][string]$Name)
$ErrorActionPreference = 'Stop'
if ($Name -notmatch '^qa_r7_[a-zA-Z0-9_-]+\.png$') { throw 'Use a qa_r7_*.png filename' }
$expected = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\dist\rooms_integration_20261112_qoder_r7_viewmodel_render\game_test\Magicka.exe'))
$game = @(Get-CimInstance Win32_Process -Filter "Name='Magicka.exe'" | Where-Object { $_.ExecutablePath -eq $expected })
if ($game.Count -ne 1) { throw "Expected one isolated r7 Magicka process, got $($game.Count)" }
$p = Get-Process -Id $game[0].ProcessId -ErrorAction Stop
if ($p.MainWindowHandle -eq [IntPtr]::Zero) { throw 'Magicka window is not ready' }
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class R7WindowCapture {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L,T,R,B; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
}
'@
$rect = New-Object R7WindowCapture+Rect
if (-not [R7WindowCapture]::GetWindowRect($p.MainWindowHandle, [ref]$rect)) { throw 'Cannot read window rectangle' }
$width = $rect.R - $rect.L; $height = $rect.B - $rect.T
if ($width -lt 400 -or $height -lt 300 -or $width -gt 4096 -or $height -gt 2160) { throw "Unexpected window size $width x $height" }
$bitmap = New-Object System.Drawing.Bitmap($width, $height)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
try {
    $deviceContext = $graphics.GetHdc()
    try { if (-not [R7WindowCapture]::PrintWindow($p.MainWindowHandle, $deviceContext, 0)) { throw 'PrintWindow failed' } }
    finally { $graphics.ReleaseHdc($deviceContext) }
} finally { $graphics.Dispose() }
$path = Join-Path $PSScriptRoot $Name
try { $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png) }
finally { $bitmap.Dispose() }
Write-Output "R7_CAPTURE_OK path=$path pid=$($p.Id) hwnd=$($p.MainWindowHandle) position=$($rect.L),$($rect.T) size=${width}x${height}"
