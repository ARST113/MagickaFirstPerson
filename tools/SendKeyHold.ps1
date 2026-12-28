param(
    [Parameter(Mandatory=$true)][int]$Vk,
    [int]$HoldMs = 150,
    [Parameter(Mandatory=$true)][int]$Hwnd
)
$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class KeyHold {
    [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
"@
$target = [IntPtr]$Hwnd
if ([KeyHold]::GetForegroundWindow() -ne $target) {
    [KeyHold]::SetForegroundWindow($target) | Out-Null
    Start-Sleep -Milliseconds 150
}
if ([KeyHold]::GetForegroundWindow() -ne $target) {
    throw "Foreground window is not the requested target; refusing to send keys."
}
[KeyHold]::keybd_event([byte]$Vk, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds $HoldMs
[KeyHold]::keybd_event([byte]$Vk, 0, 2, [UIntPtr]::Zero)
Write-Output ("sent vk={0} hold={1}ms hwnd={2}" -f $Vk, $HoldMs, $Hwnd)