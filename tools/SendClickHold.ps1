param(
    [Parameter(Mandatory=$true)][int]$X,
    [Parameter(Mandatory=$true)][int]$Y,
    [Parameter(Mandatory=$true)][int]$Hwnd,
    [int]$HoldMs = 100
)
$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class ClickHold {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
"@
$target = [IntPtr]$Hwnd
if ([ClickHold]::GetForegroundWindow() -ne $target) {
    [ClickHold]::SetForegroundWindow($target) | Out-Null
    Start-Sleep -Milliseconds 150
}
if ([ClickHold]::GetForegroundWindow() -ne $target) {
    throw "Foreground window is not the requested target; refusing to click."
}
[ClickHold]::SetCursorPos($X, $Y) | Out-Null
Start-Sleep -Milliseconds 120
[ClickHold]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds $HoldMs
[ClickHold]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
Write-Output ("clicked screen=({0},{1}) hold={2}ms hwnd={3}" -f $X, $Y, $HoldMs, $Hwnd)