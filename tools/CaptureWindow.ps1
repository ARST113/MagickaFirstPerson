param([string]$OutputFile = (Join-Path $PSScriptRoot '..\research\qa-window.png'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class WindowCaptureNative {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left; public int Top; public int Right; public int Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int command);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
$process = Get-Process -Name Magicka -ErrorAction Stop | Select-Object -First 1
$handle = $process.MainWindowHandle
if ($handle -eq [IntPtr]::Zero) { throw 'Game window handle is absent.' }
if ([WindowCaptureNative]::IsIconic($handle)) {
    [void][WindowCaptureNative]::ShowWindow($handle, 9)
}
[void][WindowCaptureNative]::SetForegroundWindow($handle)
Start-Sleep -Milliseconds 700
$r = New-Object WindowCaptureNative+Rect
if (-not [WindowCaptureNative]::GetWindowRect($handle, [ref]$r)) { throw 'Cannot get game window rectangle.' }
$w = $r.Right - $r.Left
$h = $r.Bottom - $r.Top
if ($w -lt 50 -or $h -lt 50) { throw "Invalid window size $w x $h" }
$image = New-Object System.Drawing.Bitmap($w,$h)
$graphics = [System.Drawing.Graphics]::FromImage($image)
try {
    $graphics.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size($w,$h)))
    $image.Save($OutputFile, [System.Drawing.Imaging.ImageFormat]::Png)
} finally {
    $graphics.Dispose()
    $image.Dispose()
}
Write-Output "Window screenshot: $OutputFile [$w x $h]"
