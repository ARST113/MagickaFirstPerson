param(
    [Parameter(Mandatory=$true)][string]$StageDir,
    [ValidateSet('state','shot','key','hold','click','move','maximize','restore')][string]$Action='state',
    [string]$Key='W',
    [ValidateSet('left','right','middle')][string]$Button='left',
    [int]$DurationMs=150,
    [int]$X=640,
    [int]$Y=360,
    [string]$File=''
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class NativeDesktopQA {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr processId);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint source, uint destination, bool attach);
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int command);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);
    [DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extraInfo);
}
'@
[NativeDesktopQA]::SetProcessDPIAware() | Out-Null
$stage=(Resolve-Path -LiteralPath $StageDir).Path
$expectedExe=Join-Path $stage 'game_test\Magicka.exe'
if (!(Test-Path -LiteralPath $expectedExe)) { throw "No staged Magicka.exe: $expectedExe" }
$p=Get-Process -Name Magicka -ErrorAction SilentlyContinue | Where-Object {
    $_.Path -eq $expectedExe
} | Select-Object -First 1
if ($null -eq $p) { throw 'Selected staged Magicka game_test process is not running' }
$p.Refresh()
$h=$p.MainWindowHandle
if ($h -eq [IntPtr]::Zero) { throw ('r6b process has no window yet; PID='+$p.Id) }
$r=New-Object NativeDesktopQA+RECT
if (![NativeDesktopQA]::GetWindowRect($h, [ref]$r)) { throw 'Cannot read game window bounds' }
$width=$r.Right-$r.Left; $height=$r.Bottom-$r.Top
if ($width -lt 300 -or $height -lt 200) { throw 'Game window bounds invalid' }
if ($Action -ne 'state' -and $Action -ne 'shot') {
    if ($Action -eq 'maximize') { [NativeDesktopQA]::ShowWindow($h, 3) | Out-Null }
    elseif ($Action -eq 'restore') { [NativeDesktopQA]::ShowWindow($h, 9) | Out-Null }
    else { [NativeDesktopQA]::ShowWindow($h, 5) | Out-Null }
    [NativeDesktopQA]::BringWindowToTop($h) | Out-Null
    [NativeDesktopQA]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 100
    if ([NativeDesktopQA]::GetForegroundWindow() -ne $h) {
        # Windows foreground lock can reject a new PowerShell process. Native
        # Alt unlock is the standard non-invasive recovery; release it promptly.
        [NativeDesktopQA]::keybd_event(0x12,0,0,[UIntPtr]::Zero)
        try { [NativeDesktopQA]::SetForegroundWindow($h) | Out-Null }
        finally { [NativeDesktopQA]::keybd_event(0x12,0,2,[UIntPtr]::Zero) }
        Start-Sleep -Milliseconds 120
    }
    if ([NativeDesktopQA]::GetForegroundWindow() -ne $h) {
        $foreground=[NativeDesktopQA]::GetForegroundWindow()
        $currentThread=[NativeDesktopQA]::GetCurrentThreadId()
        $ownerThread=[NativeDesktopQA]::GetWindowThreadProcessId($foreground,[IntPtr]::Zero)
        if ($ownerThread -ne 0 -and $ownerThread -ne $currentThread -and
            [NativeDesktopQA]::AttachThreadInput($currentThread,$ownerThread,$true)) {
            try { [NativeDesktopQA]::SetForegroundWindow($h) | Out-Null }
            finally { [NativeDesktopQA]::AttachThreadInput($currentThread,$ownerThread,$false) | Out-Null }
        }
        Start-Sleep -Milliseconds 120
    }
    if ([NativeDesktopQA]::GetForegroundWindow() -ne $h) { throw 'Game is not foreground; input blocked' }
}
if ($Action -eq 'maximize' -or $Action -eq 'restore') {
    Start-Sleep -Milliseconds 350
    [NativeDesktopQA]::GetWindowRect($h, [ref]$r) | Out-Null
    $width=$r.Right-$r.Left; $height=$r.Bottom-$r.Top
}
if ($Action -eq 'key' -or $Action -eq 'hold') {
    $codes=@{ W=0x57; A=0x41; S=0x53; D=0x44; F8=0x77; F9=0x78;
        Space=0x20; Escape=0x1B; Enter=0x0D; Q=0x51; E=0x45; R=0x52;
        Z=0x5A; X=0x58; C=0x43; V=0x56; F=0x46; G=0x47;
        Shift=0x10; Up=0x26; Down=0x28; Left=0x25; Right=0x27 }
    if (!$codes.ContainsKey($Key)) { throw 'Unsupported key' }
    $code=[byte]$codes[$Key]
    [NativeDesktopQA]::keybd_event($code,0,0,[UIntPtr]::Zero)
    try { Start-Sleep -Milliseconds ([Math]::Min([Math]::Max($DurationMs,60),5000)) }
    finally { [NativeDesktopQA]::keybd_event($code,0,2,[UIntPtr]::Zero) }
}
if ($Action -eq 'click' -or $Action -eq 'move') {
    if ($X -lt 0 -or $X -ge $width -or $Y -lt 0 -or $Y -ge $height) { throw 'Point outside window' }
    [NativeDesktopQA]::SetCursorPos($r.Left+$X,$r.Top+$Y) | Out-Null
    if ($Action -eq 'click') {
        $flags=@{left=@(2,4);right=@(8,16);middle=@(32,64)}[$Button]
        [NativeDesktopQA]::mouse_event([uint32]$flags[0],0,0,0,[UIntPtr]::Zero)
        try { Start-Sleep -Milliseconds ([Math]::Min([Math]::Max($DurationMs,60),1500)) }
        finally { [NativeDesktopQA]::mouse_event([uint32]$flags[1],0,0,0,[UIntPtr]::Zero) }
    }
}
if ($Action -eq 'shot') {
    if ([string]::IsNullOrWhiteSpace($File)) { throw 'Shot filename required' }
    $bmp=New-Object System.Drawing.Bitmap $width,$height
    try {
        $g=[System.Drawing.Graphics]::FromImage($bmp)
        try { $g.CopyFromScreen($r.Left,$r.Top,0,0,[System.Drawing.Size]::new($width,$height)) }
        finally { $g.Dispose() }
        if ($File.EndsWith('.jpg',[StringComparison]::OrdinalIgnoreCase) -or
            $File.EndsWith('.jpeg',[StringComparison]::OrdinalIgnoreCase)) {
            $targetWidth=[Math]::Min(1280,$width)
            $targetHeight=[int][Math]::Round($height*$targetWidth/[double]$width)
            $scaled=New-Object System.Drawing.Bitmap $targetWidth,$targetHeight
            try {
                $scaleGraphics=[System.Drawing.Graphics]::FromImage($scaled)
                try {
                    $scaleGraphics.InterpolationMode='HighQualityBicubic'
                    $scaleGraphics.DrawImage($bmp,0,0,$targetWidth,$targetHeight)
                } finally { $scaleGraphics.Dispose() }
                $scaled.Save($File,[System.Drawing.Imaging.ImageFormat]::Jpeg)
            } finally { $scaled.Dispose() }
        } else {
            $bmp.Save($File,[System.Drawing.Imaging.ImageFormat]::Png)
        }
    } finally { $bmp.Dispose() }
}
[pscustomobject]@{Action=$Action;PID=$p.Id;Session=$p.SessionId;Window=[int64]$h;Foreground=([NativeDesktopQA]::GetForegroundWindow() -eq $h);X=$r.Left;Y=$r.Top;Width=$width;Height=$height;Capture=$File} | Format-List
