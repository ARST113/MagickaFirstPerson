param(
    [ValidateSet('F8','F9','W','A','S','D','Space','Right','Left','Up','Down')][string]$Key='F8',
    [ValidateRange(50,2500)][int]$HoldMilliseconds=180
)
$ErrorActionPreference='Stop'
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class GameKeyNative {
    [DllImport("user32.dll")] public static extern void keybd_event(byte virtualKey, byte scan, uint flags, UIntPtr extraInfo);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int showCmd);
}
'@
$codes = @{ F8=119; F9=120; W=87; A=65; S=83; D=68; Space=32; Right=39; Left=37; Up=38; Down=40 }
$p = Get-Process -Name Magicka -ErrorAction Stop | Select-Object -First 1
if ($p.MainWindowHandle -eq [IntPtr]::Zero) { throw 'No game window.' }
[void][GameKeyNative]::ShowWindow($p.MainWindowHandle, 9)
[void][GameKeyNative]::SetForegroundWindow($p.MainWindowHandle)
Start-Sleep -Milliseconds 180
$vk = [byte]$codes[$Key]
[GameKeyNative]::keybd_event($vk, 0, 0, [UIntPtr]::Zero)
try { Start-Sleep -Milliseconds $HoldMilliseconds }
finally { [GameKeyNative]::keybd_event($vk, 0, 2, [UIntPtr]::Zero) }
Write-Output "Sent $Key to Magicka PID=$($p.Id)"
