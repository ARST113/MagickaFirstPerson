<#
.SYNOPSIS
    Launches only the isolated staged Magicka copy, with optional primary-monitor pinning.
.DESCRIPTION
    Magicka uses XNA 3.1/D3D9. A screen-device change makes XNA re-select an adapter and
    recreate/reset the device. On a mixed-GPU system that transition can end with
    NoSuitableGraphicsDeviceException. The primary profile places the WinForms window
    on the primary monitor as soon as its HWND appears, before the normal screen-change
    path can select the secondary adapter, then checks it during startup.

    The launcher deliberately stays DPI-unaware, matching Magicka's legacy WinForms
    coordinate system. Window geometry comes from staged SaveData/Settings.sav; saves
    are never rewritten. The fullscreen profile is fail-closed when Settings.sav says
    windowed, because Magicka's LoadSettings overrides the command-line fullscreen flag.
.PARAMETER Profile
    primary = -window plus forced primary monitor (default and recommended).
    window  = -window, Windows-selected monitor (control profile).
    fullscreen = omit -window, force primary monitor, require Fullscreen=True in saves.
.PARAMETER Monitor
    Optional target: primary, a Screen.DeviceName such as \\.\DISPLAY1, a zero-based
    screen index, or none. Defaults to primary for primary/fullscreen and none for window.
.PARAMETER DiagnoseOnly
    Read-only screens/settings/XNA adapter/caps/mode diagnostics. Never starts Magicka.
.PARAMETER StagePath
    Optional staged game_test directory (or its Magicka.exe). It must remain below this
    repository's dist directory. The original game executable is always rejected.
.PARAMETER SettleSeconds
    How long to verify the window after launch. Default: 6 seconds.
.EXAMPLE
    .\tools\Launch-MagickaStaged.ps1 -DiagnoseOnly -Profile primary
.EXAMPLE
    .\dist\semantic_api_20261125_01\Launch-Preview.ps1 -Profile primary
#>
[CmdletBinding()]
param(
    [ValidateSet('window', 'primary', 'fullscreen')]
    [string]$Profile = 'primary',

    [switch]$DiagnoseOnly,

    [string]$StagePath,

    [string]$Monitor,

    [ValidateRange(0, 120)]
    [int]$SettleSeconds = 6
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$script:HereLeaf = Split-Path $PSScriptRoot -Leaf
if ($script:HereLeaf -eq 'tools') {
    $script:RepoRoot = Split-Path $PSScriptRoot -Parent
}
elseif ((Split-Path (Split-Path $PSScriptRoot -Parent) -Leaf) -eq 'dist') {
    # Also supports a future stage copying this script as Launch-Preview.ps1.
    $script:RepoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
}
else {
    throw "Unsupported launcher location: $PSScriptRoot"
}

function Resolve-StagedExecutable {
    param([string]$RequestedPath)

    if ([string]::IsNullOrWhiteSpace($RequestedPath)) {
        if ($script:HereLeaf -eq 'tools') {
            $RequestedPath = Join-Path $script:RepoRoot 'dist\manual_test_20261128_01\game_test'
        }
        else {
            $RequestedPath = Join-Path $PSScriptRoot 'game_test'
        }
    }

    if (Test-Path -LiteralPath $RequestedPath -PathType Container) {
        $RequestedPath = Join-Path $RequestedPath 'Magicka.exe'
    }
    if (-not (Test-Path -LiteralPath $RequestedPath -PathType Leaf)) {
        throw "Staged Magicka executable not found: $RequestedPath"
    }

    $full = (Resolve-Path -LiteralPath $RequestedPath).Path
    $distRoot = (Resolve-Path -LiteralPath (Join-Path $script:RepoRoot 'dist')).Path.TrimEnd('\') + '\'
    if (-not $full.StartsWith($distRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to launch outside dist: $full"
    }
    if ((Split-Path $full -Leaf) -ne 'Magicka.exe') {
        throw "Refusing to launch a non-Magicka executable: $full"
    }
    if ((Split-Path (Split-Path $full -Parent) -Leaf) -ne 'game_test') {
        throw "Refusing to launch outside a staged game_test directory: $full"
    }

    $original = Join-Path (Split-Path $script:RepoRoot -Parent) 'Magicka.exe'
    if ($full.Equals($original, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Refusing to launch the original Magicka executable.'
    }
    return $full
}

function Read-StagedSettings {
    param([string]$Executable)

    $path = Join-Path (Split-Path $Executable -Parent) 'SaveData\Settings.sav'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Staged settings missing: $path"
    }

    $stream = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
    $reader = New-Object IO.BinaryReader($stream)
    try {
        $version = $reader.ReadString()
        if ($version -ne '1.10.4.2') {
            throw "Unsupported Settings.sav version '$version'; refusing to guess its layout."
        }

        # 1.10.4.2: four setting bytes, then VSSettings (one mode byte and
        # five byte pairs). This validates and parses the header instead of
        # relying on a hard-coded fullscreen byte offset.
        $settingsAndVersus = $reader.ReadBytes(15)
        if ($settingsAndVersus.Length -ne 15) {
            throw 'Settings.sav is truncated before the resolution fields.'
        }
        $width = $reader.ReadInt16()
        $height = $reader.ReadInt16()
        $refresh = $reader.ReadInt16()
        $fullscreen = $reader.ReadBoolean()
        if ($width -le 0 -or $height -le 0 -or $refresh -le 0) {
            throw "Invalid staged resolution ${width}x${height}@${refresh}."
        }

        [pscustomobject]@{
            Path            = $path
            Version         = $version
            Width           = [int]$width
            Height          = [int]$height
            RefreshRate     = [int]$refresh
            Fullscreen      = $fullscreen
        }
    }
    finally {
        $reader.Dispose()
        $stream.Dispose()
    }
}

function Resolve-TargetScreen {
    param(
        [object[]]$Screens,
        [string]$MonitorName,
        [string]$RequestedProfile
    )

    if ([string]::IsNullOrWhiteSpace($MonitorName)) {
        if ($RequestedProfile -eq 'window') {
            return $null
        }
        return @($Screens | Where-Object { $_.Primary })[0]
    }
    if ($MonitorName -eq 'none') {
        return $null
    }
    if ($MonitorName -eq 'primary') {
        return @($Screens | Where-Object { $_.Primary })[0]
    }
    if ($MonitorName -match '^\d+$') {
        $index = [int]$MonitorName
        if ($index -lt 0 -or $index -ge $Screens.Count) {
            throw "Monitor index $index is outside the available screen range."
        }
        return $Screens[$index]
    }

    $matches = @($Screens | Where-Object { $_.DeviceName -eq $MonitorName })
    if ($matches.Count -ne 1) {
        throw "Monitor '$MonitorName' did not resolve to exactly one screen."
    }
    return $matches[0]
}

function Initialize-NativeHelpers {
    if (-not ('MagickaStagedNative' -as [type])) {
        $source = @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

public static class MagickaStagedNative
{
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("shcore.dll")]
    public static extern int GetProcessDpiAwareness(IntPtr hwnd, out int value);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int maxCount);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
    private const uint GW_OWNER = 4;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    public sealed class LaunchResult
    {
        public int ProcessId;
        public IntPtr WindowHandle;
        public bool FoundWindow;
        public bool ExitedDuringSettle;
        public int? ExitCode;
        public int InitialPlacements;
        public int StabilizingPlacements;
        public string FinalDevice = "";
        public int Left;
        public int Top;
        public int Width;
        public int Height;
        public int ClientWidth;
        public int ClientHeight;
        public string Error = "";
    }

    public static int GetAwareness()
    {
        int value;
        GetProcessDpiAwareness(IntPtr.Zero, out value);
        return value;
    }

    public static bool SetDpiUnaware()
    {
        // -1 = DPI_AWARENESS_CONTEXT_UNAWARE. Match the DPI-unaware game so
        // SetWindowPos and Screen.WorkingArea use the same logical coordinates.
        return SetProcessDpiAwarenessContext(new IntPtr(-1));
    }

    public static LaunchResult Launch(
        string executable,
        string arguments,
        string workingDirectory,
        string targetDevice,
        int targetX,
        int targetY,
        int targetWidth,
        int targetHeight,
        bool pin,
        bool constrainClientSize,
        int desiredClientWidth,
        int desiredClientHeight,
        int settleSeconds)
    {
        LaunchResult result = new LaunchResult();
        ProcessStartInfo start = new ProcessStartInfo(executable, arguments);
        start.UseShellExecute = false;
        start.WorkingDirectory = workingDirectory;
        Process process = Process.Start(start);
        result.ProcessId = process.Id;

        IntPtr hwnd = IntPtr.Zero;
        Stopwatch timer = Stopwatch.StartNew();
        while (timer.ElapsedMilliseconds < 15000 && !process.HasExited)
        {
            hwnd = FindGameWindow(process.Id);
            if (hwnd != IntPtr.Zero)
            {
                break;
            }
            System.Threading.Thread.Sleep(1);
        }

        if (hwnd == IntPtr.Zero)
        {
            result.Error = process.HasExited
                ? "Magicka exited before its window appeared."
                : "Magicka's WinForms window was not detected within 15 seconds.";
            RefreshProcessState(process, result);
            return result;
        }

        result.FoundWindow = true;
        result.WindowHandle = hwnd;
        if (pin)
        {
            result.InitialPlacements += PlaceWindow(
                hwnd, targetX, targetY, targetWidth, targetHeight,
                constrainClientSize, desiredClientWidth, desiredClientHeight);
            System.Threading.Thread.Sleep(20);
        }

        timer.Restart();
        while (timer.ElapsedMilliseconds < settleSeconds * 1000 && !process.HasExited)
        {
            if (pin)
            {
                string device = GetMonitorDevice(hwnd);
                RECT client;
                GetClientRect(hwnd, out client);
                bool wrongSize = constrainClientSize &&
                    (client.Width != desiredClientWidth || client.Height != desiredClientHeight);
                if (!String.Equals(device, targetDevice, StringComparison.OrdinalIgnoreCase) || wrongSize)
                {
                    result.StabilizingPlacements += PlaceWindow(
                        hwnd, targetX, targetY, targetWidth, targetHeight,
                        constrainClientSize, desiredClientWidth, desiredClientHeight);
                }
            }
            System.Threading.Thread.Sleep(100);
        }

        RefreshProcessState(process, result);
        hwnd = FindGameWindow(process.Id);
        if (hwnd != IntPtr.Zero)
        {
            result.WindowHandle = hwnd;
            FillWindowSnapshot(hwnd, result);
        }
        else if (!process.HasExited)
        {
            result.Error = "The Magicka window disappeared during startup verification.";
        }
        return result;
    }

    private static void RefreshProcessState(Process process, LaunchResult result)
    {
        process.Refresh();
        result.ExitedDuringSettle = process.HasExited;
        if (process.HasExited)
        {
            result.ExitCode = process.ExitCode;
        }
    }

    private static IntPtr FindGameWindow(int processId)
    {
        IntPtr best = IntPtr.Zero;
        long bestArea = -1;
        // XNA creates its WinForms HWND before GraphicsDeviceManager selects
        // an adapter. Include hidden windows so placement can happen before Show().
        EnumWindows(delegate(IntPtr hwnd, IntPtr ignored)
        {
            uint ownerProcess;
            GetWindowThreadProcessId(hwnd, out ownerProcess);
            if (ownerProcess != processId || GetWindow(hwnd, GW_OWNER) != IntPtr.Zero)
            {
                return true;
            }
            StringBuilder name = new StringBuilder(256);
            GetClassName(hwnd, name, name.Capacity);
            if (!name.ToString().StartsWith("WindowsForms10.Window", StringComparison.Ordinal))
            {
                return true;
            }
            RECT rect;
            if (GetWindowRect(hwnd, out rect))
            {
                long area = (long)rect.Width * rect.Height;
                if (area > bestArea)
                {
                    bestArea = area;
                    best = hwnd;
                }
            }
            return true;
        }, IntPtr.Zero);
        return best;
    }

    private static string GetMonitorDevice(IntPtr hwnd)
    {
        IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero)
        {
            return "";
        }
        MONITORINFOEX info = new MONITORINFOEX();
        info.cbSize = Marshal.SizeOf(info);
        if (!GetMonitorInfo(monitor, ref info))
        {
            return "";
        }
        return info.szDevice;
    }

    private static int PlaceWindow(
        IntPtr hwnd,
        int targetX,
        int targetY,
        int targetWidth,
        int targetHeight,
        bool constrainClientSize,
        int desiredClientWidth,
        int desiredClientHeight)
    {
        RECT outer;
        RECT client;
        if (!GetWindowRect(hwnd, out outer) || !GetClientRect(hwnd, out client))
        {
            return 0;
        }

        int frameWidth = Math.Max(0, outer.Width - client.Width);
        int frameHeight = Math.Max(0, outer.Height - client.Height);
        int width = constrainClientSize ? desiredClientWidth + frameWidth : outer.Width;
        int height = constrainClientSize ? desiredClientHeight + frameHeight : outer.Height;
        int maxWidth = Math.Max(1, targetWidth - 8);
        int maxHeight = Math.Max(1, targetHeight - 8);
        width = Math.Min(width, maxWidth);
        height = Math.Min(height, maxHeight);
        int x = targetX + (targetWidth - width) / 2;
        int y = targetY + (targetHeight - height) / 2;

        return SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height,
            SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER) ? 1 : 0;
    }

    private static void FillWindowSnapshot(IntPtr hwnd, LaunchResult result)
    {
        RECT outer;
        RECT client;
        if (!GetWindowRect(hwnd, out outer) || !GetClientRect(hwnd, out client))
        {
            return;
        }
        result.Left = outer.Left;
        result.Top = outer.Top;
        result.Width = outer.Width;
        result.Height = outer.Height;
        result.ClientWidth = client.Width;
        result.ClientHeight = client.Height;
        result.FinalDevice = GetMonitorDevice(hwnd);
    }
}
'@
        Add-Type -TypeDefinition $source -ErrorAction Stop
    }

    # This must happen before System.Windows.Forms.Screen is first evaluated.
    [void][MagickaStagedNative]::SetDpiUnaware()
    Add-Type -AssemblyName System.Windows.Forms -ErrorAction Stop
}

function Invoke-XnaDiagnostics {
    param(
        [int]$Width,
        [int]$Height,
        [int]$RefreshRate
    )

    $xna32 = Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
    $powershell32 = Join-Path $env:WINDIR 'SysWOW64\WindowsPowerShell\v1.0\powershell.exe'
    if (-not (Test-Path -LiteralPath $xna32 -PathType Leaf)) {
        throw "XNA 3.1 32-bit framework not found: $xna32"
    }
    if (-not (Test-Path -LiteralPath $powershell32 -PathType Leaf)) {
        throw "32-bit PowerShell not found: $powershell32"
    }

    $child = @'
$ErrorActionPreference = 'Stop'
[void][Reflection.Assembly]::LoadFrom($env:MAGICKA_STAGED_XNA_PATH)
$width = [int]$env:MAGICKA_STAGED_DIAG_WIDTH
$height = [int]$env:MAGICKA_STAGED_DIAG_HEIGHT
$refresh = [int]$env:MAGICKA_STAGED_DIAG_REFRESH
$rows = @()
$index = 0
foreach ($adapter in [Microsoft.Xna.Framework.Graphics.GraphicsAdapter]::Adapters) {
    $mode = $adapter.CurrentDisplayMode
    $row = [ordered]@{
        Index = $index
        Description = $adapter.Description
        DeviceName = $adapter.DeviceName
        IsDefaultAdapter = $adapter.IsDefaultAdapter
        DriverDll = $adapter.DriverDll
        DriverVersion = $adapter.DriverVersion.ToString()
        VendorId = ('0x{0:X4}' -f $adapter.VendorId)
        DeviceId = ('0x{0:X4}' -f $adapter.DeviceId)
        CurrentWidth = $mode.Width
        CurrentHeight = $mode.Height
        CurrentRefreshRate = $mode.RefreshRate
        CurrentFormat = $mode.Format.ToString()
        HardwareAvailable = $false
        DeviceType = ''
        MaxVertexShaderProfile = ''
        MaxPixelShaderProfile = ''
        VertexShaderVersion = ''
        PixelShaderVersion = ''
        MaxTextureWidth = 0
        MaxTextureHeight = 0
        SupportsVS3 = $false
        SupportsPS3 = $false
        Depth24Stencil8 = $false
        TargetModeCount = 0
        TargetModes = @()
        Error = ''
    }
    try {
        $hardware = [Microsoft.Xna.Framework.Graphics.DeviceType]::Hardware
        $caps = $adapter.GetCapabilities($hardware)
        $row.HardwareAvailable = $adapter.IsDeviceTypeAvailable($hardware)
        $row.DeviceType = $caps.DeviceType.ToString()
        $row.MaxVertexShaderProfile = $caps.MaxVertexShaderProfile.ToString()
        $row.MaxPixelShaderProfile = $caps.MaxPixelShaderProfile.ToString()
        $row.VertexShaderVersion = $caps.VertexShaderVersion.ToString()
        $row.PixelShaderVersion = $caps.PixelShaderVersion.ToString()
        $row.MaxTextureWidth = $caps.MaxTextureWidth
        $row.MaxTextureHeight = $caps.MaxTextureHeight
        $row.SupportsVS3 = ([int]$caps.MaxVertexShaderProfile -ge [int][Microsoft.Xna.Framework.Graphics.ShaderProfile]::VS_3_0)
        $row.SupportsPS3 = ([int]$caps.MaxPixelShaderProfile -ge [int][Microsoft.Xna.Framework.Graphics.ShaderProfile]::PS_3_0)
        $row.Depth24Stencil8 = $adapter.CheckDepthStencilMatch(
            $hardware, $mode.Format, $mode.Format,
            [Microsoft.Xna.Framework.Graphics.DepthFormat]::Depth24Stencil8)
        $matching = @($adapter.SupportedDisplayModes | Where-Object {
            $_.Width -eq $width -and $_.Height -eq $height -and
            $_.RefreshRate -eq $refresh -and $_.Format -eq $mode.Format
        } | ForEach-Object {
            [pscustomobject]@{
                Width = $_.Width
                Height = $_.Height
                RefreshRate = $_.RefreshRate
                Format = $_.Format.ToString()
            }
        })
        $row.TargetModeCount = $matching.Count
        $row.TargetModes = $matching
    }
    catch {
        $row.Error = $_.Exception.Message
    }
    $rows += [pscustomobject]$row
    $index++
}
[pscustomobject]@{
    XnaPath = $env:MAGICKA_STAGED_XNA_PATH
    ProcessBits = 32
    Width = $width
    Height = $height
    RefreshRate = $refresh
    Adapters = $rows
} | ConvertTo-Json -Depth 8 -Compress
'@

    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($child))
    $startInfo = New-Object Diagnostics.ProcessStartInfo
    $startInfo.FileName = $powershell32
    $startInfo.Arguments = '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand ' + $encoded
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.EnvironmentVariables['MAGICKA_STAGED_XNA_PATH'] = $xna32
    $startInfo.EnvironmentVariables['MAGICKA_STAGED_DIAG_WIDTH'] = [string]$Width
    $startInfo.EnvironmentVariables['MAGICKA_STAGED_DIAG_HEIGHT'] = [string]$Height
    $startInfo.EnvironmentVariables['MAGICKA_STAGED_DIAG_REFRESH'] = [string]$RefreshRate

    $process = [Diagnostics.Process]::Start($startInfo)
    $stdoutTask = $process.StandardOutput.ReadToEndAsync()
    $stderrTask = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    $stdout = $stdoutTask.Result
    $stderr = $stderrTask.Result
    if ($process.ExitCode -ne 0) {
        throw "32-bit XNA diagnostics failed (exit $($process.ExitCode)): $stderr"
    }
    $first = $stdout.IndexOf('{')
    $last = $stdout.LastIndexOf('}')
    if ($first -lt 0 -or $last -lt $first) {
        throw "32-bit XNA diagnostics returned no JSON: $stdout $stderr"
    }
    return ($stdout.Substring($first, $last - $first + 1) | ConvertFrom-Json)
}

function Show-DiagnosticReport {
    param(
        [object]$Executable,
        [object]$Settings,
        [object[]]$Screens,
        [object]$TargetScreen,
        [object]$Xna,
        [int]$RunningCount,
        [int]$AwarenessBefore,
        [bool]$AwarenessSet,
        [int]$AwarenessAfter
    )

    $original = Join-Path (Split-Path $script:RepoRoot -Parent) 'Magicka.exe'
    $originalHash = (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash
    $stagedHash = (Get-FileHash -LiteralPath $Executable -Algorithm SHA256).Hash
    $d3d9 = Get-Item -LiteralPath (Join-Path $env:WINDIR 'System32\d3d9.dll')

    Write-Host '=== STAGED MAGICKA GRAPHICS DIAGNOSTICS (read-only) ==='
    Write-Host "Stage executable : $Executable"
    Write-Host "Staged SHA256    : $stagedHash"
    Write-Host "Original SHA256  : $originalHash"
    Write-Host "Staged is patched: $($stagedHash -ne $originalHash)"
    Write-Host "Settings         : $($Settings.Width)x$($Settings.Height)@$($Settings.RefreshRate), Fullscreen=$($Settings.Fullscreen)"
    Write-Host "Requested profile: $Profile"
    Write-Host "Running Magicka  : $RunningCount"
    Write-Host "Windows          : $([Environment]::OSVersion.VersionString)"
    Write-Host "DPI awareness    : before=$AwarenessBefore, requested-unaware=$AwarenessSet, after=$AwarenessAfter (0=unaware; false is normal when already unaware)"
    Write-Host "D3D9             : $($d3d9.VersionInfo.FileVersion)"
    Write-Host ''

    Write-Host 'Screens (launcher/game logical coordinates):'
    $screenRows = for ($i = 0; $i -lt $Screens.Count; $i++) {
        [pscustomobject]@{
            Index = $i
            DeviceName = $Screens[$i].DeviceName
            Primary = $Screens[$i].Primary
            Bounds = $Screens[$i].Bounds
            WorkingArea = $Screens[$i].WorkingArea
        }
    }
    $screenRows | Format-Table -AutoSize | Out-Host

    Write-Host 'XNA 3.1 adapters and D3D9 caps (32-bit process):'
    $adapterRows = foreach ($adapter in @($Xna.Adapters)) {
        $screen = @($Screens | Where-Object { $_.DeviceName -eq $adapter.DeviceName })[0]
        $scale = $null
        if ($null -ne $screen -and $screen.Bounds.Width -gt 0) {
            $scale = [math]::Round($adapter.CurrentWidth / $screen.Bounds.Width, 3)
        }
        [pscustomobject]@{
            Index = $adapter.Index
            Description = $adapter.Description
            DeviceName = $adapter.DeviceName
            Default = $adapter.IsDefaultAdapter
            Hardware = $adapter.HardwareAvailable
            VS = $adapter.MaxVertexShaderProfile
            PS = $adapter.MaxPixelShaderProfile
            MaxTexture = "$($adapter.MaxTextureWidth)x$($adapter.MaxTextureHeight)"
            Depth24S8 = $adapter.Depth24Stencil8
            TargetModes = $adapter.TargetModeCount
            Current = "$($adapter.CurrentWidth)x$($adapter.CurrentHeight)@$($adapter.CurrentRefreshRate) $($adapter.CurrentFormat)"
            LogicalScale = $scale
            Driver = $adapter.DriverDll
            Error = $adapter.Error
        }
    }
    $adapterRows | Format-Table Index, DeviceName, Hardware, VS, PS, Depth24S8, TargetModes, LogicalScale -AutoSize | Out-Host
    foreach ($adapter in $adapterRows) {
        Write-Host "Adapter[$($adapter.Index)] $($adapter.Description)"
        Write-Host "  current=$($adapter.Current); driver=$($adapter.Driver); logical-scale=$($adapter.LogicalScale); max-texture=$($adapter.MaxTexture)"
        if ($adapter.Error) {
            Write-Host "  ERROR=$($adapter.Error)"
        }
    }

    $checks = [ordered]@{}
    if ($null -eq $TargetScreen) {
        $checks['TargetScreenSelected'] = $false
        Write-Host 'No monitor is pinned for this profile (Windows controls initial placement).'
    }
    else {
        $targetAdapter = @($Xna.Adapters | Where-Object { $_.DeviceName -eq $TargetScreen.DeviceName })[0]
        $checks['TargetScreenSelected'] = $true
        $checks['AdapterFound'] = ($null -ne $targetAdapter)
        $checks['HardwareD3D9'] = ($null -ne $targetAdapter -and $targetAdapter.HardwareAvailable)
        $checks['VS3'] = ($null -ne $targetAdapter -and $targetAdapter.SupportsVS3)
        $checks['PS3'] = ($null -ne $targetAdapter -and $targetAdapter.SupportsPS3)
        $checks['Depth24Stencil8'] = ($null -ne $targetAdapter -and $targetAdapter.Depth24Stencil8)
        $checks['RequestedMode'] = ($null -ne $targetAdapter -and $targetAdapter.TargetModeCount -gt 0)
        Write-Host "Target monitor    : $($TargetScreen.DeviceName), primary=$($TargetScreen.Primary), working=$($TargetScreen.WorkingArea)"
        Write-Host "Target adapter    : $($targetAdapter.Description)"
        Write-Host "Target client size: $($Settings.Width)x$($Settings.Height) from Settings.sav"
        if ($null -ne $targetAdapter) {
            Write-Host "Target modes      : $($targetAdapter.TargetModeCount) exact match(es)"
            $targetAdapter.TargetModes | Format-Table -AutoSize | Out-Host
        }
    }

    Write-Host 'Target capability checks:'
    $allPassed = $true
    foreach ($entry in $checks.GetEnumerator()) {
        Write-Host ("  {0,-22} {1}" -f $entry.Key, $entry.Value)
        if ($entry.Key -ne 'TargetScreenSelected' -and -not $entry.Value) {
            $allPassed = $false
        }
    }

    $profileCompatible = if ($Profile -eq 'fullscreen') { $Settings.Fullscreen } else { -not $Settings.Fullscreen }
    if (-not $profileCompatible) {
        Write-Host "PROFILE_GATE=BLOCKED: Settings.sav Fullscreen=$($Settings.Fullscreen), but profile '$Profile' requires Fullscreen=$($Profile -eq 'fullscreen')."
        Write-Host 'Magicka LoadSettings overrides the CLI fullscreen choice; this launcher will not rewrite saves.'
    }
    else {
        Write-Host 'PROFILE_GATE=PASS'
    }

    $result = if ($allPassed) { 'PASS' } else { 'FAIL' }
    Write-Host "STAGED_DIAG_RESULT=$result profile=$Profile target=$($TargetScreen.DeviceName) mode=$($Settings.Width)x$($Settings.Height)@$($Settings.RefreshRate)"
    return [pscustomobject]@{
        Passed = $allPassed
        ProfileCompatible = $profileCompatible
        TargetScreen = $TargetScreen
        Xna = $Xna
    }
}

Initialize-NativeHelpers
$executable = Resolve-StagedExecutable -RequestedPath $StagePath
$settings = Read-StagedSettings -Executable $executable
$screens = @([System.Windows.Forms.Screen]::AllScreens)
$targetScreen = Resolve-TargetScreen -Screens $screens -MonitorName $Monitor -RequestedProfile $Profile
$running = @(Get-Process -Name Magicka -ErrorAction SilentlyContinue)
$awarenessBefore = [MagickaStagedNative]::GetAwareness()
$awarenessSet = [MagickaStagedNative]::SetDpiUnaware()
$awarenessAfter = [MagickaStagedNative]::GetAwareness()

# The launcher and Magicka must share DPI-unaware logical coordinates.
# If a host already fixed this process as DPI-aware, fail closed rather than
# placing a legacy window with mismatched physical/logical geometry.
if ($awarenessAfter -ne 0) {
    throw "Could not make the launcher DPI-unaware (awareness=$awarenessAfter). Run this script in a fresh powershell.exe process."
}

$xna = Invoke-XnaDiagnostics -Width $settings.Width -Height $settings.Height -RefreshRate $settings.RefreshRate
$diagnostics = Show-DiagnosticReport `
    -Executable $executable `
    -Settings $settings `
    -Screens $screens `
    -TargetScreen $targetScreen `
    -Xna $xna `
    -RunningCount $running.Count `
    -AwarenessBefore $awarenessBefore `
    -AwarenessSet $awarenessSet `
    -AwarenessAfter $awarenessAfter

if ($DiagnoseOnly) {
    if (-not $diagnostics.Passed) {
        throw 'Read-only diagnostics failed one or more target capability checks.'
    }
    return
}

if ($running.Count -ne 0) {
    throw "Magicka is already running (PID(s): $((@($running | ForEach-Object { $_.Id })) -join ', ')). Close it before staged QA."
}
if (-not $diagnostics.ProfileCompatible) {
    throw "Profile '$Profile' is blocked by staged Settings.sav. Use -Profile primary for the current windowed saves."
}

$original = Join-Path (Split-Path $script:RepoRoot -Parent) 'Magicka.exe'
$originalHash = (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash
$stagedHash = (Get-FileHash -LiteralPath $executable -Algorithm SHA256).Hash
if ($stagedHash -eq $originalHash) {
    throw 'Refusing to launch: staged Magicka.exe is byte-identical to the original executable.'
}

$pin = $null -ne $targetScreen
$constrainClientSize = $pin -and $Profile -ne 'fullscreen'
$arguments = if ($Profile -eq 'fullscreen') { '' } else { '-window' }
$workingDirectory = Split-Path $executable -Parent
$targetX = 0
$targetY = 0
$targetWidth = 0
$targetHeight = 0
if ($pin) {
    $work = $targetScreen.WorkingArea
    $targetX = $work.X
    $targetY = $work.Y
    $targetWidth = $work.Width
    $targetHeight = $work.Height
}

$oldSteamAppId = $env:SteamAppId
$oldSteamGameId = $env:SteamGameId
try {
    $env:SteamAppId = '42910'
    $env:SteamGameId = '42910'
    Write-Host "Launching staged Magicka: profile=$Profile pin=$pin arguments='$arguments' settle=$SettleSeconds s"
    $launch = [MagickaStagedNative]::Launch(
        $executable,
        $arguments,
        $workingDirectory,
        $(if ($pin) { $targetScreen.DeviceName } else { '' }),
        $targetX,
        $targetY,
        $targetWidth,
        $targetHeight,
        $pin,
        $constrainClientSize,
        $settings.Width,
        $settings.Height,
        $SettleSeconds)
}
finally {
    $env:SteamAppId = $oldSteamAppId
    $env:SteamGameId = $oldSteamGameId
}

Write-Host "PID               : $($launch.ProcessId)"
Write-Host "HWND              : $($launch.WindowHandle)"
Write-Host "Window            : $($launch.Left),$($launch.Top) $($launch.Width)x$($launch.Height), client $($launch.ClientWidth)x$($launch.ClientHeight)"
Write-Host "Monitor           : $($launch.FinalDevice)"
Write-Host "Placements        : initial=$($launch.InitialPlacements), stabilizing=$($launch.StabilizingPlacements)"
Write-Host "Exited in settle  : $($launch.ExitedDuringSettle), exit=$($launch.ExitCode)"
if ($launch.Error) {
    throw "Launch verification failed: $($launch.Error)"
}
if ($launch.ExitedDuringSettle) {
    throw "Magicka exited during startup verification with code $($launch.ExitCode)."
}
if ($pin -and $launch.FinalDevice -ne $targetScreen.DeviceName) {
    throw "Magicka did not remain on $($targetScreen.DeviceName); final monitor was $($launch.FinalDevice)."
}
if ($constrainClientSize -and ($launch.ClientWidth -ne $settings.Width -or $launch.ClientHeight -ne $settings.Height)) {
    throw "Magicka client size did not settle at $($settings.Width)x$($settings.Height); got $($launch.ClientWidth)x$($launch.ClientHeight)."
}
Write-Host "STAGED_LAUNCH_RESULT=PASS pid=$($launch.ProcessId) monitor=$($launch.FinalDevice)"
