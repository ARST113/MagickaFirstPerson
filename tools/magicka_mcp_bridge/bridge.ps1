param(
    [Parameter(Mandatory = $true)]
    [string]$RequestBase64
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$WarningPreference = 'SilentlyContinue'
$VerbosePreference = 'SilentlyContinue'
$InformationPreference = 'SilentlyContinue'
Set-StrictMode -Version 2.0

$WorkspaceRoot = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod'
$AllowedExe = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\dist\manual_test_20261128_01\game_test\Magicka.exe'
$GameDirectory = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\dist\manual_test_20261128_01\game_test'
$LaunchScript = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\dist\manual_test_20261128_01\Launch-Preview.ps1'
$LaunchProfile = 'primary'
$LaunchSettleSeconds = 6
$PowerShellPath = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$ScreenshotDirectory = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\research\live_qa_mcp\screenshots'
$BridgeTempDirectory = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\tools\magicka_mcp_bridge\.tmp'

function New-ToolException {
    param([string]$Code, [string]$Message)
    $exception = New-Object System.InvalidOperationException($Message)
    $exception | Add-Member -NotePropertyName ToolCode -NotePropertyValue $Code -Force
    return $exception
}

function Assert-DOnlyTemp {
    if (-not (Test-Path -LiteralPath $BridgeTempDirectory -PathType Container)) {
        New-Item -ItemType Directory -Path $BridgeTempDirectory -Force | Out-Null
    }
    $env:TMP = $BridgeTempDirectory
    $env:TEMP = $BridgeTempDirectory
    $env:TMPDIR = $BridgeTempDirectory
    [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
}

function Initialize-WindowNative {
    if ('MagickaMCPNative' -as [type]) { return }
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class MagickaMCPNative
{
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx; public int dy; public uint mouseData; public uint dwFlags;
        public uint time; public UIntPtr dwExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk; public ushort wScan; public uint dwFlags;
        public uint time; public UIntPtr dwExtraInfo;
    }
    [StructLayout(LayoutKind.Explicit)]
    public struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT { public uint type; public INPUTUNION U; }

    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr hWnd);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr data);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EnumWindows(EnumWindowsProc visit, IntPtr data);
    public static IntPtr[] TopLevelWindowsOf(uint processId)
    {
        if (processId == 0) throw new ArgumentOutOfRangeException("processId");
        var windows = new System.Collections.Generic.List<IntPtr>();
        // Do not fetch any title, class or other attributes of unrelated windows.
        bool ok = EnumWindows(delegate(IntPtr hWnd, IntPtr unused) {
            uint owner;
            if (GetWindowThreadProcessId(hWnd, out owner) != 0 && owner == processId)
                windows.Add(hWnd);
            return true;
        }, IntPtr.Zero);
        if (!ok) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return windows.ToArray();
    }
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int command);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr hWnd, uint command);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
    [DllImport("user32.dll")] public static extern uint SendInput(uint count, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostMessage(IntPtr hWnd, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr dc);
    [DllImport("user32.dll")] public static extern int GetDeviceCaps(IntPtr dc, int index);
    [DllImport("user32.dll")]
    public static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool QueryFullProcessImageName(IntPtr process, uint flags, System.Text.StringBuilder path, ref uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetProcessTimes(IntPtr process, out long creationTime, out long exitTime, out long kernelTime, out long userTime);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool TerminateProcess(IntPtr process, uint exitCode);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr handle);

    public static INPUT MouseInput(int dx, int dy, uint flags)
    {
        INPUT input = new INPUT();
        input.type = 0;
        input.U.mi.dx = dx;
        input.U.mi.dy = dy;
        input.U.mi.dwFlags = flags;
        input.U.mi.dwExtraInfo = UIntPtr.Zero;
        return input;
    }

    public static INPUT KeyInput(ushort key, bool up)
    {
        INPUT input = new INPUT();
        input.type = 1;
        input.U.ki.wVk = key;
        input.U.ki.dwFlags = up ? 2u : 0u;
        input.U.ki.dwExtraInfo = UIntPtr.Zero;
        return input;
    }

    public static IntPtr KeyLParam(ushort key, bool up)
    {
        uint value = 1u | ((MapVirtualKey(key, 0) & 0xffu) << 16);
        if (key == 0xa3 || key == 0xa5 || key == 0x25 || key == 0x26 || key == 0x27 || key == 0x28 ||
            key == 0x2d || key == 0x2e || key == 0x24 || key == 0x21 || key == 0x23 || key == 0x22)
            value |= 0x01000000u;
        if (up) value |= 0x80000000u;
        return new IntPtr(unchecked((int)value));
    }

    public static uint Send(INPUT input)
    {
        INPUT[] inputs = new INPUT[] { input };
        return SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
    }

    public static INPUT AbsoluteMouseInput(int x, int y, bool move)
    {
        int left = GetSystemMetrics(76);
        int top = GetSystemMetrics(77);
        int width = GetSystemMetrics(78);
        int height = GetSystemMetrics(79);
        if (width <= 1 || height <= 1) width = GetSystemMetrics(0) > 0 ? GetSystemMetrics(0) : 1;
        if (height <= 1) height = GetSystemMetrics(1) > 0 ? GetSystemMetrics(1) : 1;
        if (x < left) x = left;
        if (y < top) y = top;
        if (x > left + width - 1) x = left + width - 1;
        if (y > top + height - 1) y = top + height - 1;
        int dx = width <= 1 ? 0 : (int)(((long)(x - left) * 65535L) / (width - 1));
        int dy = height <= 1 ? 0 : (int)(((long)(y - top) * 65535L) / (height - 1));
        uint flags = 0x8001u | (move ? 0x0001u : 0u);
        return MouseInput(dx, dy, flags);
    }

    public static IntPtr PackClientPoint(int x, int y)
    {
        uint packed = ((uint)y << 16) | ((uint)x & 0xffffu);
        return new IntPtr(unchecked((int)packed));
    }

    public static int WindowDpi(IntPtr hWnd)
    {
        try
        {
            IntPtr user32 = LoadLibrary("user32.dll");
            if (user32 != IntPtr.Zero)
            {
                IntPtr proc = GetProcAddress(user32, "GetDpiForWindow");
                if (proc != IntPtr.Zero)
                {
                    GetDpiForWindow getDpi = (GetDpiForWindow)Marshal.GetDelegateForFunctionPointer(
                        proc, typeof(GetDpiForWindow));
                    int dpi = getDpi(hWnd);
                    if (dpi > 0) return dpi;
                }
            }
        }
        catch { }
        IntPtr dc = GetDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) return 96;
        try
        {
            int dpi = GetDeviceCaps(dc, 88);
            return dpi > 0 ? dpi : 96;
        }
        finally { ReleaseDC(IntPtr.Zero, dc); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int GetDpiForWindow(IntPtr hWnd);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
    private static extern IntPtr LoadLibrary(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);
}
'@ -ErrorAction Stop
}

function Initialize-CaptureNative {
    if ('MagickaWgcCapture' -as [type]) { return }
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public sealed class MagickaWgcFrame
{
    public int Width;
    public int Height;
    public byte[] Pixels;
}

// Zero-dependency Windows.Graphics.Capture + D3D11 staging readback.
// COM methods are invoked by their documented ABI vtable slots; no WinRT
// projections or NuGet packages are required by Windows PowerShell 5.1.
public static class MagickaWgcCapture
{
    private static readonly Guid IID_IDirect3DSurface = new Guid("0BF4A146-13C1-4694-BEE3-7ABF15EAF586");
    private static readonly Guid IID_DxgiInterfaceAccess = new Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
    private static readonly Guid IID_IDXGIDevice = new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
    private static readonly Guid IID_IDXGISurface = new Guid("CAFCB56C-6AC3-4889-BF47-9E23BBD260EC");
    private static readonly Guid IID_ID3D11Texture2D = new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
    private static readonly Guid IID_CaptureFramePoolStatics2 = new Guid("589B103F-6BBC-5DF5-A991-02E28B3B66D5");
    private static readonly Guid IID_CaptureFramePoolStatics = new Guid("7784056A-67AA-4D53-AE54-1088D5A8CA21");
    private static readonly Guid IID_CaptureItemInterop = new Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    private static readonly Guid IID_CaptureItem = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    private static readonly Guid IID_IClosable = new Guid("30D5A829-7FA9-4836-9274-22C7A8503717");
    private const int DXGI_FORMAT_B8G8R8A8_UNORM = 87;

    [StructLayout(LayoutKind.Sequential)]
    private struct SizeInt32 { public int Width; public int Height; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SurfaceDescription
    {
        public int Width;
        public int Height;
        public int Format;
        public int MultisampleCount;
        public int MultisampleQuality;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Texture2DDescription
    {
        public uint Width;
        public uint Height;
        public uint MipLevels;
        public uint ArraySize;
        public uint Format;
        public uint SampleCount;
        public uint SampleQuality;
        public uint Usage;
        public uint BindFlags;
        public uint CpuAccessFlags;
        public uint MiscFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MappedSubresource
    {
        public IntPtr Data;
        public uint RowPitch;
        public uint DepthPitch;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int QueryInterfaceDelegate(IntPtr self, ref Guid iid, out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateForWindowDelegate(IntPtr self, IntPtr hwnd, ref Guid iid, out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetSizeDelegate(IntPtr self, out SizeInt32 value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateFramePoolDelegate(IntPtr self, IntPtr device, int pixelFormat, int buffers, ref SizeInt32 size, out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateCaptureSessionDelegate(IntPtr self, IntPtr item, out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int StartCaptureDelegate(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int TryGetNextFrameDelegate(IntPtr self, out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetSurfaceDelegate(IntPtr self, out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDescriptionDelegate(IntPtr self, ref SurfaceDescription value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetInterfaceDelegate(IntPtr self, ref Guid iid, out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CloseDelegate(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateTexture2DDelegate(IntPtr self, ref Texture2DDescription description, IntPtr initialData, out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void CopyResourceDelegate(IntPtr self, IntPtr destination, IntPtr source);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int MapDelegate(IntPtr self, IntPtr resource, uint subresource, uint mapType, uint flags, ref MappedSubresource mapped);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void UnmapDelegate(IntPtr self, IntPtr resource, uint subresource);

    [DllImport("combase.dll")]
    private static extern int WindowsCreateString(string source, uint length, out IntPtr value);
    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(IntPtr value);
    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(IntPtr runtimeClass, ref Guid iid, out IntPtr factory);
    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);
    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(IntPtr adapter, uint driverType, IntPtr software, uint flags,
        IntPtr featureLevels, uint featureLevelCount, uint sdkVersion, out IntPtr device,
        out uint featureLevel, out IntPtr immediateContext);

    private static T Method<T>(IntPtr comObject, int slot) where T : class
    {
        if (comObject == IntPtr.Zero) throw new InvalidOperationException("A required COM interface is null.");
        IntPtr vtable = Marshal.ReadIntPtr(comObject);
        if (vtable == IntPtr.Zero) throw new InvalidOperationException("A required COM vtable is null.");
        IntPtr procedure = Marshal.ReadIntPtr(vtable, checked(slot * IntPtr.Size));
        return (T)(object)Marshal.GetDelegateForFunctionPointer(procedure, typeof(T));
    }

    private static void Check(int hr, string operation)
    {
        if (hr < 0) throw new COMException(operation + " failed.", hr);
    }

    private static IntPtr QueryRequired(IntPtr value, Guid iid, string operation)
    {
        IntPtr result;
        Check(Method<QueryInterfaceDelegate>(value, 0)(value, ref iid, out result), operation);
        if (result == IntPtr.Zero) throw new COMException(operation + " returned null.", -2147467261);
        return result;
    }

    private static IntPtr ActivationFactory(string className, Guid iid)
    {
        IntPtr text;
        Check(WindowsCreateString(className, (uint)className.Length, out text), "WindowsCreateString(" + className + ")");
        try
        {
            IntPtr factory;
            Check(RoGetActivationFactory(text, ref iid, out factory), "RoGetActivationFactory(" + className + ")");
            if (factory == IntPtr.Zero) throw new COMException("Activation factory is null.", -2147467261);
            return factory;
        }
        finally { WindowsDeleteString(text); }
    }

    private static void Release(IntPtr value)
    {
        if (value != IntPtr.Zero)
        {
            try { Marshal.Release(value); } catch { }
        }
    }

    private static void TryClose(IntPtr value)
    {
        if (value == IntPtr.Zero) return;
        IntPtr closable = IntPtr.Zero;
        try
        {
            closable = QueryRequired(value, IID_IClosable, "IClosable query");
            Method<CloseDelegate>(closable, 6)(closable);
        }
        catch { }
        finally { Release(closable); }
    }

    public static MagickaWgcFrame Capture(IntPtr hwnd, int timeoutMilliseconds)
    {
        IntPtr d3dDevice = IntPtr.Zero;
        IntPtr d3dContext = IntPtr.Zero;
        uint featureLevel = 0;
        IntPtr dxgiDevice = IntPtr.Zero;
        IntPtr graphicsDevice = IntPtr.Zero;
        IntPtr itemFactory = IntPtr.Zero;
        IntPtr item = IntPtr.Zero;
        IntPtr poolFactory = IntPtr.Zero;
        IntPtr pool = IntPtr.Zero;
        IntPtr session = IntPtr.Zero;
        IntPtr frame = IntPtr.Zero;
        IntPtr surface = IntPtr.Zero;
        IntPtr dxgiAccess = IntPtr.Zero;
        IntPtr dxgiSurface = IntPtr.Zero;
        IntPtr captureTexture = IntPtr.Zero;
        IntPtr staging = IntPtr.Zero;
        bool mapped = false;
        MappedSubresource mappedResource = new MappedSubresource();
        try
        {
            // D3D_DRIVER_TYPE_HARDWARE, D3D11_CREATE_DEVICE_BGRA_SUPPORT.
            Check(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7,
                out d3dDevice, out featureLevel, out d3dContext), "D3D11CreateDevice");
            if (d3dDevice == IntPtr.Zero || d3dContext == IntPtr.Zero)
                throw new COMException("D3D11 did not create a device/context.", -2147467259);

            dxgiDevice = QueryRequired(d3dDevice, IID_IDXGIDevice, "IDXGIDevice query");
            Check(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out graphicsDevice), "CreateDirect3D11DeviceFromDXGIDevice");
            if (graphicsDevice == IntPtr.Zero)
                throw new COMException("The WinRT Direct3D device is null.", -2147467259);

            itemFactory = ActivationFactory("Windows.Graphics.Capture.GraphicsCaptureItem", IID_CaptureItemInterop);
            Guid captureItemId = IID_CaptureItem;
            Check(Method<CreateForWindowDelegate>(itemFactory, 3)(itemFactory, hwnd, ref captureItemId, out item), "GraphicsCaptureItem.CreateForWindow");
            if (item == IntPtr.Zero) throw new COMException("GraphicsCaptureItem is null.", -2147467259);

            SizeInt32 size;
            Check(Method<GetSizeDelegate>(item, 7)(item, out size), "GraphicsCaptureItem.Size");
            if (size.Width <= 0 || size.Height <= 0 || size.Width > 16384 || size.Height > 16384 ||
                (long)size.Width * size.Height > 16000000L)
                throw new InvalidOperationException("Unsupported WGC capture size " + size.Width + "x" + size.Height + ".");

            poolFactory = ActivationFactory("Windows.Graphics.Capture.Direct3D11CaptureFramePool", IID_CaptureFramePoolStatics2);
            Check(Method<CreateFramePoolDelegate>(poolFactory, 6)(poolFactory, graphicsDevice,
                DXGI_FORMAT_B8G8R8A8_UNORM, 2, ref size, out pool), "Direct3D11CaptureFramePool.CreateFreeThreaded");
            if (pool == IntPtr.Zero) throw new COMException("The capture frame pool is null.", -2147467259);

            Check(Method<CreateCaptureSessionDelegate>(pool, 10)(pool, item, out session), "CreateCaptureSession");
            if (session == IntPtr.Zero) throw new COMException("The capture session is null.", -2147467259);
            Check(Method<StartCaptureDelegate>(session, 6)(session), "StartCapture");

            DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(1000, timeoutMilliseconds));
            while (DateTime.UtcNow < deadline)
            {
                IntPtr candidate;
                int hr = Method<TryGetNextFrameDelegate>(pool, 7)(pool, out candidate);
                if (hr >= 0 && candidate != IntPtr.Zero)
                {
                    frame = candidate;
                    break;
                }
                System.Threading.Thread.Sleep(25);
            }
            if (frame == IntPtr.Zero) throw new TimeoutException("WGC did not deliver a capture frame within the timeout.");

            Check(Method<GetSurfaceDelegate>(frame, 6)(frame, out surface), "Direct3D11CaptureFrame.Surface");
            if (surface == IntPtr.Zero) throw new COMException("The capture surface is null.", -2147467259);
            SurfaceDescription description = new SurfaceDescription();
            Check(Method<GetDescriptionDelegate>(surface, 6)(surface, ref description), "IDirect3DSurface.Description");
            if (description.Width <= 0 || description.Height <= 0 || description.Width > 16384 || description.Height > 16384 ||
                (long)description.Width * description.Height > 16000000L || description.Format != DXGI_FORMAT_B8G8R8A8_UNORM)
                throw new InvalidOperationException("Unexpected WGC surface format/size: " + description.Format + " " + description.Width + "x" + description.Height + ".");

            dxgiAccess = QueryRequired(surface, IID_DxgiInterfaceAccess, "IDirect3DDxgiInterfaceAccess query");
            Guid dxgiSurfaceId = IID_IDXGISurface;
            Check(Method<GetInterfaceDelegate>(dxgiAccess, 3)(dxgiAccess, ref dxgiSurfaceId, out dxgiSurface), "IDXGISurface query");
            if (dxgiSurface == IntPtr.Zero) throw new COMException("The DXGI surface is null.", -2147467259);
            captureTexture = QueryRequired(dxgiSurface, IID_ID3D11Texture2D, "ID3D11Texture2D query");

            Texture2DDescription stagingDescription = new Texture2DDescription();
            stagingDescription.Width = (uint)description.Width;
            stagingDescription.Height = (uint)description.Height;
            stagingDescription.MipLevels = 1;
            stagingDescription.ArraySize = 1;
            stagingDescription.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
            stagingDescription.SampleCount = 1;
            stagingDescription.SampleQuality = 0;
            stagingDescription.Usage = 3; // D3D11_USAGE_STAGING
            stagingDescription.BindFlags = 0;
            stagingDescription.CpuAccessFlags = 0x20000; // D3D11_CPU_ACCESS_READ
            Check(Method<CreateTexture2DDelegate>(d3dDevice, 5)(d3dDevice, ref stagingDescription, IntPtr.Zero, out staging), "ID3D11Device.CreateTexture2D");
            if (staging == IntPtr.Zero) throw new COMException("The staging texture is null.", -2147467259);

            // ID3D11DeviceContext inherits four ID3D11DeviceChild methods; CopyResource is vtable slot 47.
            Method<CopyResourceDelegate>(d3dContext, 47)(d3dContext, staging, captureTexture);
            int rowBytes = checked(description.Width * 4);
            byte[] pixels = new byte[checked(rowBytes * description.Height)];
            try
            {
                // Map and Unmap are slots 14 and 15; D3D11_MAP_READ is 1.
                Check(Method<MapDelegate>(d3dContext, 14)(d3dContext, staging, 0, 1, 0, ref mappedResource), "ID3D11DeviceContext.Map");
                mapped = true;
                if (mappedResource.Data == IntPtr.Zero || mappedResource.RowPitch < (uint)rowBytes)
                    throw new InvalidOperationException("D3D11 returned an unusable mapped row pitch.");
                for (int y = 0; y < description.Height; y++)
                    Marshal.Copy(IntPtr.Add(mappedResource.Data, checked(y * (int)mappedResource.RowPitch)), pixels, y * rowBytes, rowBytes);
            }
            finally
            {
                if (mapped) Method<UnmapDelegate>(d3dContext, 15)(d3dContext, staging, 0);
            }
            return new MagickaWgcFrame { Width = description.Width, Height = description.Height, Pixels = pixels };
        }
        finally
        {
            if (mapped)
            {
                try { Method<UnmapDelegate>(d3dContext, 15)(d3dContext, staging, 0); } catch { }
            }
            Release(staging);
            Release(captureTexture);
            Release(dxgiSurface);
            Release(dxgiAccess);
            Release(surface);
            Release(frame);
            TryClose(session);
            Release(session);
            TryClose(pool);
            Release(pool);
            Release(item);
            Release(poolFactory);
            Release(itemFactory);
            Release(graphicsDevice);
            Release(dxgiDevice);
            Release(d3dContext);
            Release(d3dDevice);
        }
    }
}
'@ -ErrorAction Stop
}

function Initialize-AudioNative {
    if ('MagickaAudioSnapshot' -as [type]) { return }
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

public sealed class MagickaAudioSessionInfo
{
    public uint Pid;
    public int State;
    public string StateError;
    public string SessionIdentifier;
    public string SessionInstanceIdentifier;
    public string DisplayName;
    public string EndpointId;
    public float Volume = Single.NaN;
    public string VolumeError;
    public bool? Mute;
    public string MuteError;
    public float? Peak;
    public int? PeakChannelCount;
    public string PeakExplanation;
}

public sealed class MagickaAudioSnapshot
{
    public bool Available;
    public string Message;
    public int RenderEndpointCount;
    public int SessionEndpointCount;
    public List<MagickaAudioSessionInfo> Sessions = new List<MagickaAudioSessionInfo>();
}

public static class MagickaCoreAudio
{
    private const int COINIT_MULTITHREADED = 0;
    private const int DEVICE_STATE_ACTIVE = 1;
    private const int E_NOINTERFACE = unchecked((int)0x80004002);
    private const uint CLSCTX_ALL = 23;
    private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IID_IMMDeviceEnumerator = new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
    private static readonly Guid IID_IAudioSessionManager2 = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
    private static readonly Guid IID_IAudioSessionControl2 = new Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D");
    private static readonly Guid IID_ISimpleAudioVolume = new Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8");
    private static readonly Guid IID_IAudioMeterInformation = new Guid("C02216F6-75C2-4E52-A37D-8A964A8A2B19");

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, int concurrencyModel);
    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();
    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr instance);

    // Slots follow the native x86/x64 COM vtables, including the three IUnknown
    // methods. Do not use typed ComImport out-interface marshalling for the base
    // collection/enumerator/session pointers: this audio stack rejects QI for
    // those base interfaces even though their returned vtables are callable.
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int QueryInterfaceDelegate(IntPtr self, ref Guid iid, out IntPtr value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAudioEndpointsDelegate(IntPtr self, int dataFlow, uint stateMask, out IntPtr devices);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDeviceCountDelegate(IntPtr self, out uint count);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDeviceDelegate(IntPtr self, uint index, out IntPtr device);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int ActivateDelegate(IntPtr self, ref Guid iid, uint context, IntPtr parameters, out IntPtr instance);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetIdDelegate(IntPtr self, out IntPtr id);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetSessionEnumeratorDelegate(IntPtr self, out IntPtr sessions);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetSessionCountDelegate(IntPtr self, out int count);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetSessionDelegate(IntPtr self, int index, out IntPtr session);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetStateDelegate(IntPtr self, out int state);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDisplayNameDelegate(IntPtr self, out IntPtr name);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetSessionIdentifierDelegate(IntPtr self, out IntPtr id);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetProcessIdDelegate(IntPtr self, out uint pid);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetMasterVolumeDelegate(IntPtr self, out float volume);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetMuteDelegate(IntPtr self, out int mute);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetMeteringChannelCountDelegate(IntPtr self, out int count);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetPeaksDelegate(IntPtr self, int count, [Out] float[] peaks);

    public static MagickaAudioSnapshot ForProcess(uint pid)
    {
        MagickaAudioSnapshot result = new MagickaAudioSnapshot();
        Exception failure = null;
        Thread worker = new Thread(delegate()
        {
            int initialized = CoInitializeEx(IntPtr.Zero, COINIT_MULTITHREADED);
            if (initialized < 0)
            {
                failure = new COMException("CoInitializeEx failed", initialized);
                return;
            }
            try { Enumerate(pid, result); }
            catch (Exception ex) { failure = ex; }
            finally { CoUninitialize(); }
        });
        worker.IsBackground = true;
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        if (!worker.Join(20000))
        {
            result.Available = false;
            result.Message = "Core Audio enumeration timed out after 20 seconds.";
            return result;
        }
        if (failure != null)
        {
            result.Available = false;
            result.Message = "Core Audio enumeration failed: " + failure.Message;
            return result;
        }
        return result;
    }

    private static void Enumerate(uint wantedPid, MagickaAudioSnapshot result)
    {
        IntPtr enumerator = IntPtr.Zero;
        IntPtr collection = IntPtr.Zero;
        List<string> endpointErrors = new List<string>();
        List<string> sessionErrors = new List<string>();
        try
        {
            Guid clsid = CLSID_MMDeviceEnumerator;
            Guid enumeratorIid = IID_IMMDeviceEnumerator;
            int createHr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_ALL, ref enumeratorIid, out enumerator);
            if (createHr < 0) throw new COMException("CoCreateInstance(IMMDeviceEnumerator) failed", createHr);
            int enumHr = Method<EnumAudioEndpointsDelegate>(enumerator, 3)(enumerator, 0, DEVICE_STATE_ACTIVE, out collection);
            if (enumHr < 0) throw new COMException("EnumAudioEndpoints(render, active) failed", enumHr);
            if (collection == IntPtr.Zero) throw new COMException("EnumAudioEndpoints returned a null collection", unchecked((int)0x80004003));
            uint deviceCount;
            int countHr = Method<GetDeviceCountDelegate>(collection, 3)(collection, out deviceCount);
            if (countHr < 0) throw new COMException("IMMDeviceCollection.GetCount failed", countHr);
            if (deviceCount > 4096) throw new COMException("IMMDeviceCollection returned an implausible endpoint count", unchecked((int)0x80004015));
            result.RenderEndpointCount = (int)deviceCount;
            if (deviceCount == 0)
            {
                result.Available = false;
                result.Message = "Windows returned no active Core Audio render endpoints; audio cannot be verified.";
                return;
            }

            for (uint d = 0; d < deviceCount; d++)
            {
                IntPtr device = IntPtr.Zero;
                IntPtr manager = IntPtr.Zero;
                IntPtr sessions = IntPtr.Zero;
                try
                {
                    int itemHr = Method<GetDeviceDelegate>(collection, 4)(collection, d, out device);
                    if (itemHr < 0) throw new COMException("IMMDeviceCollection.Item failed", itemHr);
                    if (device == IntPtr.Zero) throw new COMException("IMMDeviceCollection.Item returned a null device", unchecked((int)0x80004003));
                    string endpointId = ReadDeviceId(device);
                    Guid managerIid = IID_IAudioSessionManager2;
                    int activateHr = Method<ActivateDelegate>(device, 3)(device, ref managerIid, CLSCTX_ALL, IntPtr.Zero, out manager);
                    if (activateHr < 0) throw new COMException("IMMDevice.Activate(IAudioSessionManager2) failed", activateHr);
                    if (manager == IntPtr.Zero) throw new COMException("IMMDevice.Activate returned a null session manager", unchecked((int)0x80004003));
                    int sessionsHr = Method<GetSessionEnumeratorDelegate>(manager, 5)(manager, out sessions);
                    if (sessionsHr < 0) throw new COMException("IAudioSessionManager2.GetSessionEnumerator failed", sessionsHr);
                    if (sessions == IntPtr.Zero) throw new COMException("GetSessionEnumerator returned a null enumerator", unchecked((int)0x80004003));
                    int sessionCount;
                    int sessionCountHr = Method<GetSessionCountDelegate>(sessions, 3)(sessions, out sessionCount);
                    if (sessionCountHr < 0) throw new COMException("IAudioSessionEnumerator.GetCount failed", sessionCountHr);
                    if (sessionCount < 0 || sessionCount > 4096) throw new COMException("GetCount returned an implausible session count", unchecked((int)0x80004015));
                    result.SessionEndpointCount++;

                    for (int i = 0; i < sessionCount; i++)
                    {
                        IntPtr control = IntPtr.Zero;
                        IntPtr control2 = IntPtr.Zero;
                        IntPtr volume = IntPtr.Zero;
                        IntPtr meter = IntPtr.Zero;
                        try
                        {
                            int getHr = Method<GetSessionDelegate>(sessions, 4)(sessions, i, out control);
                            if (getHr < 0) throw new COMException("IAudioSessionEnumerator.GetSession failed", getHr);
                            if (control == IntPtr.Zero) throw new COMException("GetSession returned a null session", unchecked((int)0x80004003));
                            int control2Hr = Query(control, IID_IAudioSessionControl2, out control2);
                            if (control2Hr < 0 || control2 == IntPtr.Zero)
                            {
                                sessionErrors.Add("IAudioSessionControl2 unavailable (HRESULT 0x" + control2Hr.ToString("X8") + ").");
                                continue;
                            }
                            uint sessionPid;
                            int pidHr = Method<GetProcessIdDelegate>(control2, 5)(control2, out sessionPid);
                            if (pidHr < 0) throw new COMException("IAudioSessionControl2.GetProcessId failed", pidHr);
                            if (sessionPid != wantedPid) continue;

                            MagickaAudioSessionInfo info = new MagickaAudioSessionInfo();
                            info.Pid = sessionPid;
                            info.EndpointId = endpointId;
                            int state;
                            int stateHr = Method<GetStateDelegate>(control, 3)(control, out state);
                            if (stateHr < 0) { info.State = -1; info.StateError = "GetState failed (HRESULT 0x" + stateHr.ToString("X8") + ")."; }
                            else info.State = state;
                            info.SessionIdentifier = ReadSessionString(control2, 3);
                            info.SessionInstanceIdentifier = ReadSessionString(control2, 4);
                            info.DisplayName = ReadSessionString(control, 4);
                            ReadVolume(control, info, ref volume);
                            ReadPeak(control, info, ref meter);
                            result.Sessions.Add(info);
                        }
                        catch (Exception ex)
                        {
                            sessionErrors.Add(ex.Message);
                        }
                        finally
                        {
                            if (meter != IntPtr.Zero) Marshal.Release(meter);
                            if (volume != IntPtr.Zero) Marshal.Release(volume);
                            if (control2 != IntPtr.Zero) Marshal.Release(control2);
                            if (control != IntPtr.Zero) Marshal.Release(control);
                        }
                    }
                }
                catch (Exception ex)
                {
                    endpointErrors.Add(ex.Message);
                }
                finally
                {
                    if (sessions != IntPtr.Zero) Marshal.Release(sessions);
                    if (manager != IntPtr.Zero) Marshal.Release(manager);
                    if (device != IntPtr.Zero) Marshal.Release(device);
                }
            }
        }
        finally
        {
            if (collection != IntPtr.Zero) Marshal.Release(collection);
            if (enumerator != IntPtr.Zero) Marshal.Release(enumerator);
        }

        result.Available = result.SessionEndpointCount > 0;
        if (result.Sessions.Count > 0)
        {
            result.Message = "Found " + result.Sessions.Count + " audio session(s) for PID " + wantedPid + " across " + result.SessionEndpointCount + " active render endpoint(s).";
        }
        else if (!result.Available)
        {
            result.Message = "Core Audio found " + result.RenderEndpointCount + " active render endpoint(s), but no readable session manager. " + string.Join("; ", endpointErrors.ToArray());
        }
        else
        {
            result.Message = "No audio sessions currently belong to PID " + wantedPid + ". This is normal before the game creates an audio session.";
            if (sessionErrors.Count > 0) result.Message += " Some unrelated sessions were unreadable: " + string.Join("; ", sessionErrors.ToArray());
        }
    }

    private static T Method<T>(IntPtr instance, int slot) where T : class
    {
        if (instance == IntPtr.Zero) throw new COMException("Null Core Audio interface pointer", unchecked((int)0x80004003));
        IntPtr vtable = Marshal.ReadIntPtr(instance);
        if (vtable == IntPtr.Zero) throw new COMException("Null Core Audio vtable", unchecked((int)0x80004003));
        IntPtr method = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
        if (method == IntPtr.Zero) throw new COMException("Null Core Audio vtable slot " + slot, unchecked((int)0x80004003));
        return (T)(object)Marshal.GetDelegateForFunctionPointer(method, typeof(T));
    }

    private static int Query(IntPtr instance, Guid iid, out IntPtr value)
    {
        value = IntPtr.Zero;
        int hr = Method<QueryInterfaceDelegate>(instance, 0)(instance, ref iid, out value);
        if (hr >= 0 && value == IntPtr.Zero) return unchecked((int)0x80004003);
        if (hr < 0) value = IntPtr.Zero;
        return hr;
    }

    private static string ReadDeviceId(IntPtr device)
    {
        IntPtr text = IntPtr.Zero;
        try
        {
            int hr = Method<GetIdDelegate>(device, 5)(device, out text);
            if (hr < 0 || text == IntPtr.Zero) return null;
            return Marshal.PtrToStringUni(text);
        }
        finally { if (text != IntPtr.Zero) Marshal.FreeCoTaskMem(text); }
    }

    private static string ReadSessionString(IntPtr instance, int slot)
    {
        IntPtr text = IntPtr.Zero;
        try
        {
            int hr = Method<GetDisplayNameDelegate>(instance, slot)(instance, out text);
            if (hr < 0 || text == IntPtr.Zero) return null;
            return Marshal.PtrToStringUni(text);
        }
        catch (COMException) { return null; }
        finally { if (text != IntPtr.Zero) Marshal.FreeCoTaskMem(text); }
    }

    private static void ReadVolume(IntPtr control, MagickaAudioSessionInfo info, ref IntPtr volume)
    {
        int hr = Query(control, IID_ISimpleAudioVolume, out volume);
        if (hr == E_NOINTERFACE || volume == IntPtr.Zero)
        {
            info.VolumeError = "ISimpleAudioVolume is unavailable for this session (HRESULT 0x" + hr.ToString("X8") + ").";
            info.MuteError = info.VolumeError;
            return;
        }
        if (hr < 0)
        {
            info.VolumeError = "ISimpleAudioVolume query failed (HRESULT 0x" + hr.ToString("X8") + ").";
            info.MuteError = info.VolumeError;
            return;
        }
        try
        {
            float value;
            int volumeHr = Method<GetMasterVolumeDelegate>(volume, 4)(volume, out value);
            if (volumeHr < 0) info.VolumeError = "GetMasterVolume failed (HRESULT 0x" + volumeHr.ToString("X8") + ").";
            else if (Single.IsNaN(value) || Single.IsInfinity(value)) info.VolumeError = "Core Audio returned a non-finite session volume.";
            else info.Volume = value;
        }
        catch (Exception ex) { info.VolumeError = ex.Message; }
        try
        {
            int value;
            int muteHr = Method<GetMuteDelegate>(volume, 6)(volume, out value);
            if (muteHr < 0) info.MuteError = "GetMute failed (HRESULT 0x" + muteHr.ToString("X8") + ").";
            else info.Mute = value != 0;
        }
        catch (Exception ex) { info.MuteError = ex.Message; }
    }

    private static void ReadPeak(IntPtr control, MagickaAudioSessionInfo info, ref IntPtr meter)
    {
        int hr = Query(control, IID_IAudioMeterInformation, out meter);
        if (hr == E_NOINTERFACE || meter == IntPtr.Zero)
        {
            info.PeakExplanation = "unsupported: IAudioMeterInformation is unavailable for this session (HRESULT 0x" + hr.ToString("X8") + "); peak is null.";
            return;
        }
        if (hr < 0)
        {
            info.PeakExplanation = "error: IAudioMeterInformation query failed (HRESULT 0x" + hr.ToString("X8") + "); peak is null.";
            return;
        }
        try
        {
            int count;
            // IAudioMeterInformation vtable: GetPeakChannelCount=3,
            // QueryHardwareSupport=4, GetChannelsPeakCount=5,
            // GetChannelsPeaks=6, GetMeteringChannelCount=7, GetPeaks=8.
            int countHr = Method<GetMeteringChannelCountDelegate>(meter, 7)(meter, out count);
            if (countHr < 0)
            {
                info.PeakExplanation = "error: GetMeteringChannelCount failed (HRESULT 0x" + countHr.ToString("X8") + "); peak is null.";
                return;
            }
            if (count <= 0 || count > 256)
            {
                info.PeakExplanation = "unsupported: the session reported no usable metering channel count (" + count + "); peak is null.";
                return;
            }
            float[] peaks = new float[count];
            int peaksHr = Method<GetPeaksDelegate>(meter, 8)(meter, count, peaks);
            if (peaksHr < 0)
            {
                info.PeakExplanation = "error: GetPeaks failed (HRESULT 0x" + peaksHr.ToString("X8") + "); peak is null.";
                return;
            }
            float maximum = Single.NaN;
            for (int i = 0; i < peaks.Length; i++)
            {
                if (!Single.IsNaN(peaks[i]) && !Single.IsInfinity(peaks[i]) &&
                    (Single.IsNaN(maximum) || peaks[i] > maximum)) maximum = peaks[i];
            }
            if (Single.IsNaN(maximum))
                info.PeakExplanation = "unsupported: the meter returned no finite samples; peak is null.";
            else
            {
                info.Peak = maximum;
                info.PeakChannelCount = count;
                info.PeakExplanation = "Peak is the maximum channel peak reported by Core Audio.";
            }
        }
        catch (Exception ex)
        {
            info.PeakExplanation = "error: Core Audio peak metering failed; peak is null: " + ex.Message;
        }
    }
}
'@ -ErrorAction Stop
}

function Test-AllowedExePath {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }
    try {
        $normalized = $Path
        if ($normalized.StartsWith('\\?\', [StringComparison]::Ordinal)) {
            $normalized = $normalized.Substring(4)
        }
        $full = [IO.Path]::GetFullPath($normalized).TrimEnd('\')
        return [string]::Equals($full, $AllowedExe.TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)
    } catch { return $false }
}

function Test-ProcessAllowed {
    param([System.Diagnostics.Process]$Process)
    if ($null -eq $Process) { return $false }
    try {
        if ($Process.HasExited) { return $false }
        $path = $null
        try { $path = $Process.Path } catch { }
        return (Test-AllowedExePath -Path $path)
    } catch { return $false }
}

function Get-AllowedGameProcesses {
    $result = New-Object 'System.Collections.Generic.List[System.Diagnostics.Process]'
    Get-Process -Name 'Magicka' -ErrorAction SilentlyContinue | ForEach-Object {
        if (Test-ProcessAllowed -Process $_) { $result.Add($_) }
    }
    return @($result.ToArray())
}

function Resolve-GameProcess {
    param([long]$ProcessId = 0)
    if ($ProcessId -gt 0) {
        $process = Get-Process -Id ([int]$ProcessId) -ErrorAction SilentlyContinue
        if (Test-ProcessAllowed -Process $process) { return $process }
        return $null
    }
    $processes = @(Get-AllowedGameProcesses)
    if ($processes.Count -eq 0) { return $null }
    if ($processes.Count -gt 1) {
        throw (New-ToolException -Code 'GAME_MULTIPLE_INSTANCES' -Message 'More than one permitted staged Magicka process is running; refusing ambiguous selection.')
    }
    return $processes[0]
}

function Get-WindowProcessId {
    param([IntPtr]$Hwnd)
    [uint32]$processId = 0
    [void][MagickaMCPNative]::GetWindowThreadProcessId($Hwnd, [ref]$processId)
    return [long]$processId
}

function Assert-AllowedWindow {
    param([IntPtr]$Hwnd, [long]$ExpectedPid = 0)
    if ($Hwnd -eq [IntPtr]::Zero -or -not [MagickaMCPNative]::IsWindow($Hwnd)) {
        throw (New-ToolException -Code 'WINDOW_NOT_FOUND' -Message 'The requested game window no longer exists.')
    }
    $windowProcessId = Get-WindowProcessId -Hwnd $Hwnd
    $process = Resolve-GameProcess -ProcessId $windowProcessId
    if ($null -eq $process) {
        throw (New-ToolException -Code 'WINDOW_NOT_ALLOWED' -Message 'The window does not belong to the permitted staged Magicka process.')
    }
    if ($ExpectedPid -gt 0 -and $windowProcessId -ne $ExpectedPid) {
        throw (New-ToolException -Code 'PROCESS_MISMATCH' -Message 'The window PID does not match the selected game process.')
    }
    return $process
}

function Get-WindowTextSafe {
    param([IntPtr]$Hwnd)
    $builder = New-Object System.Text.StringBuilder(1024)
    [void][MagickaMCPNative]::GetWindowText($Hwnd, $builder, $builder.Capacity)
    return $builder.ToString()
}

function Get-WindowInfo {
    param([IntPtr]$Hwnd, [long]$ProcessId, [System.Diagnostics.Process]$Process)
    $rect = New-Object 'MagickaMCPNative+RECT'
    if (-not [MagickaMCPNative]::GetWindowRect($Hwnd, [ref]$rect)) {
        throw (New-ToolException -Code 'WINDOW_RECT_UNAVAILABLE' -Message 'Windows did not return a rectangle for the game window.')
    }
    $client = New-Object 'MagickaMCPNative+RECT'
    [void][MagickaMCPNative]::GetClientRect($Hwnd, [ref]$client)
    $owner = [MagickaMCPNative]::GetWindow($Hwnd, 4)
    $className = New-Object System.Text.StringBuilder(256)
    [void][MagickaMCPNative]::GetClassName($Hwnd, $className, $className.Capacity)
    return [ordered]@{
        hwnd = $Hwnd.ToInt64()
        title = (Get-WindowTextSafe -Hwnd $Hwnd)
        class_name = $className.ToString()
        pid = $ProcessId
        owner_hwnd = $(if ($owner -ne [IntPtr]::Zero) { $owner.ToInt64() } else { $null })
        visible = [bool][MagickaMCPNative]::IsWindowVisible($Hwnd)
        enabled = [bool][MagickaMCPNative]::IsWindowEnabled($Hwnd)
        minimized = [bool][MagickaMCPNative]::IsIconic($Hwnd)
        responding = (-not [bool][MagickaMCPNative]::IsHungAppWindow($Hwnd))
        rect = [ordered]@{ left = $rect.Left; top = $rect.Top; right = $rect.Right; bottom = $rect.Bottom; width = $rect.Right - $rect.Left; height = $rect.Bottom - $rect.Top }
        client_size = [ordered]@{ width = $client.Right - $client.Left; height = $client.Bottom - $client.Top }
        dpi = [int][MagickaMCPNative]::WindowDpi($Hwnd)
        foreground = ([MagickaMCPNative]::GetForegroundWindow() -eq $Hwnd)
        main = ($null -ne $Process -and $Process.MainWindowHandle -eq $Hwnd)
    }
}

function Find-AllowedWindows {
    param([System.Diagnostics.Process]$Process)
    # Invoke-Windows and Get-MainGameWindow revalidate each candidate's PID.
    return [MagickaMCPNative]::TopLevelWindowsOf([uint32]$Process.Id)
}

function Get-MainGameWindow {
    param([System.Diagnostics.Process]$Process)
    $Process.Refresh()
    $main = $Process.MainWindowHandle
    if ($main -ne [IntPtr]::Zero -and [MagickaMCPNative]::IsWindow($main) -and
        (Get-WindowProcessId -Hwnd $main) -eq $Process.Id) { return $main }
    $windows = @(Find-AllowedWindows -Process $Process)
    foreach ($window in $windows) {
        if ((Get-WindowProcessId -Hwnd $window) -eq $Process.Id -and
            [MagickaMCPNative]::IsWindowVisible($window) -and
            [MagickaMCPNative]::GetWindow($window, 4) -eq [IntPtr]::Zero) { return $window }
    }
    return [IntPtr]::Zero
}

function Get-RequiredInt64 {
    param($Arguments, [string]$Name, [long]$Minimum, [long]$Maximum)
    if ($null -eq $Arguments -or ($null -eq $Arguments.PSObject.Properties[$Name])) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Missing integer argument '$Name'.")
    }
    $value = $Arguments.$Name
    if ($value -isnot [int] -and $value -isnot [long]) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be an integer.")
    }
    $number = [long]$value
    if ($number -lt $Minimum -or $number -gt $Maximum) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be between $Minimum and $Maximum.")
    }
    return $number
}

function Get-OptionalInt64 {
    param($Arguments, [string]$Name, [long]$Default, [long]$Minimum, [long]$Maximum)
    if ($null -eq $Arguments -or ($null -eq $Arguments.PSObject.Properties[$Name])) { return $Default }
    return (Get-RequiredInt64 -Arguments $Arguments -Name $Name -Minimum $Minimum -Maximum $Maximum)
}

function Get-HwndArgument {
    param($Arguments, [string]$Name = 'hwnd', [switch]$Required)
    $value = Get-OptionalInt64 -Arguments $Arguments -Name $Name -Default 0 -Minimum 1 -Maximum 9007199254740991
    if ($Required -and $value -eq 0) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Missing integer argument '$Name'.")
    }
    return [IntPtr]$value
}

function Get-StringArgument {
    param($Arguments, [string]$Name, [string]$Default = '')
    if ($null -eq $Arguments -or ($null -eq $Arguments.PSObject.Properties[$Name])) { return $Default }
    if ($Arguments.$Name -isnot [string]) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be a string.")
    }
    return $Arguments.$Name
}

function Get-InputMode {
    param($Arguments)
    $mode = Get-StringArgument -Arguments $Arguments -Name 'input_mode' -Default 'send_input'
    if ($mode -ne 'send_input' -and $mode -ne 'post_message') {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "input_mode must be 'send_input' or 'post_message'.")
    }
    return $mode
}

function Assert-ForegroundWindow {
    param([IntPtr]$Hwnd, [long]$ProcessId)
    $foreground = [MagickaMCPNative]::GetForegroundWindow()
    if ($foreground -ne $Hwnd -or (Get-WindowProcessId -Hwnd $Hwnd) -ne $ProcessId) {
        throw (New-ToolException -Code 'FOREGROUND_LOST' -Message 'The permitted game window is not the foreground window; global input was not sent.')
    }
}

function Invoke-FocusWindow {
    param([IntPtr]$Hwnd, [long]$ProcessId, [int]$TimeoutMs = 1800)
    $process = Assert-AllowedWindow -Hwnd $Hwnd -ExpectedPid $ProcessId
    if (-not [MagickaMCPNative]::IsWindowEnabled($Hwnd)) {
        return [ordered]@{
            ok = $false; code = 'WINDOW_DISABLED'; hwnd = $Hwnd.ToInt64(); pid = $process.Id; foreground = $false
            message = 'The window is disabled. Check game_windows for a modal dialog before retrying.'
        }
    }
    if ([MagickaMCPNative]::IsIconic($Hwnd)) { [void][MagickaMCPNative]::ShowWindow($Hwnd, 9) }
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    do {
        [void][MagickaMCPNative]::SetForegroundWindow($Hwnd)
        Start-Sleep -Milliseconds 40
        if ([MagickaMCPNative]::GetForegroundWindow() -eq $Hwnd -and
            (Get-WindowProcessId -Hwnd $Hwnd) -eq $process.Id) {
            return [ordered]@{ ok = $true; hwnd = $Hwnd.ToInt64(); pid = $process.Id; foreground = $true; elapsed_ms = $deadline.ElapsedMilliseconds }
        }
    } while ($deadline.ElapsedMilliseconds -lt $TimeoutMs)
    return [ordered]@{
        ok = $false; code = 'FOCUS_FAILED'; hwnd = $Hwnd.ToInt64(); pid = $ProcessId; foreground = $false
        message = 'SetForegroundWindow did not confirm the requested game window. No global input was sent.'
    }
}

function Assert-GlobalInputReady {
    param([IntPtr]$Hwnd, [long]$ProcessId)
    $process = Assert-AllowedWindow -Hwnd $Hwnd -ExpectedPid $ProcessId
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    do {
        [void][MagickaMCPNative]::SetForegroundWindow($Hwnd)
        if ([MagickaMCPNative]::GetForegroundWindow() -eq $Hwnd -and
            (Get-WindowProcessId -Hwnd $Hwnd) -eq $process.Id) { return }
        if ($deadline.ElapsedMilliseconds -lt 750) { Start-Sleep -Milliseconds 20 }
    } while ($deadline.ElapsedMilliseconds -lt 750)
    Assert-ForegroundWindow -Hwnd $Hwnd -ProcessId $process.Id
}

function Send-GlobalInput {
    param([Alias('Input')]$InputEvent)
    $sent = [MagickaMCPNative]::Send($InputEvent)
    if ($sent -ne 1) {
        throw (New-ToolException -Code 'INPUT_REJECTED' -Message "Windows SendInput accepted $sent of 1 event(s).")
    }
}

function Resolve-ClientScreenPoint {
    param([IntPtr]$Hwnd, [long]$X, [long]$Y, [string]$Space)
    $rect = New-Object 'MagickaMCPNative+RECT'
    if (-not [MagickaMCPNative]::GetWindowRect($Hwnd, [ref]$rect)) {
        throw (New-ToolException -Code 'WINDOW_RECT_UNAVAILABLE' -Message 'The game window rectangle is unavailable.')
    }
    $client = New-Object 'MagickaMCPNative+RECT'
    [void][MagickaMCPNative]::GetClientRect($Hwnd, [ref]$client)
    $clientWidth = $client.Right - $client.Left
    $clientHeight = $client.Bottom - $client.Top
    if ($clientWidth -le 0 -or $clientHeight -le 0) {
        throw (New-ToolException -Code 'CLIENT_AREA_EMPTY' -Message 'The game window has no client area.')
    }
    if ($Space -eq 'client') {
        if ($X -lt 0 -or $Y -lt 0 -or $X -ge $clientWidth -or $Y -ge $clientHeight) {
            throw (New-ToolException -Code 'POINT_OUT_OF_CLIENT' -Message "Point ($X,$Y) is outside the ${clientWidth}x${clientHeight} client area.")
        }
    } elseif ($Space -eq 'window') {
        if ($X -lt 0 -or $Y -lt 0 -or $X -ge ($rect.Right - $rect.Left) -or $Y -ge ($rect.Bottom - $rect.Top)) {
            throw (New-ToolException -Code 'POINT_OUT_OF_WINDOW' -Message 'The requested point is outside the game window.')
        }
    } else {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "coordinate_space must be 'client' or 'window'.")
    }
    $origin = New-Object 'MagickaMCPNative+POINT'
    if (-not [MagickaMCPNative]::ClientToScreen($Hwnd, [ref]$origin)) {
        throw (New-ToolException -Code 'POINT_MAPPING_FAILED' -Message 'Client-to-screen mapping failed.')
    }
    if ($Space -eq 'client') {
        return [ordered]@{ screen_x = $origin.X + [int]$X; screen_y = $origin.Y + [int]$Y; client_x = [int]$X; client_y = [int]$Y }
    }
    $screenX = $rect.Left + [int]$X
    $screenY = $rect.Top + [int]$Y
    return [ordered]@{ screen_x = $screenX; screen_y = $screenY; client_x = $screenX - $origin.X; client_y = $screenY - $origin.Y }
}

function Get-KeyDescriptor {
    param([string]$Token)
    $normalized = $Token.Trim()
    $key = $normalized.ToLowerInvariant() -replace '[ _-]', ''
    $letters = @{ a = 0x41; b = 0x42; c = 0x43; d = 0x44; e = 0x45; f = 0x46; g = 0x47; h = 0x48; i = 0x49; j = 0x4a; k = 0x4b; l = 0x4c; m = 0x4d; n = 0x4e; o = 0x4f; p = 0x50; q = 0x51; r = 0x52; s = 0x53; t = 0x54; u = 0x55; v = 0x56; w = 0x57; x = 0x58; y = 0x59; z = 0x5a }
    $digits = @{ '0' = 0x30; '1' = 0x31; '2' = 0x32; '3' = 0x33; '4' = 0x34; '5' = 0x35; '6' = 0x36; '7' = 0x37; '8' = 0x38; '9' = 0x39 }
    $named = @{
        return = 0x0d; enter = 0x0d; escape = 0x1b; esc = 0x1b; space = 0x20; spacebar = 0x20
        tab = 0x09; left = 0x25; arrowleft = 0x25; up = 0x26; arrowup = 0x26
        right = 0x27; arrowright = 0x27; down = 0x28; arrowdown = 0x28
        ctrl = 0x11; control = 0x11; leftctrl = 0xa2; rightctrl = 0xa3
        shift = 0x10; leftshift = 0xa0; rightshift = 0xa1
        alt = 0x12; leftalt = 0xa4; rightalt = 0xa5
    }
    $vk = $null
    $modifier = $false
    if ($letters.ContainsKey($key)) { $vk = $letters[$key] }
    elseif ($digits.ContainsKey($key)) { $vk = $digits[$key] }
    elseif ($named.ContainsKey($key)) {
        $vk = $named[$key]
        $modifier = ($key -in @('ctrl', 'control', 'leftctrl', 'rightctrl', 'shift', 'leftshift', 'rightshift', 'alt', 'leftalt', 'rightalt'))
    }
    elseif ($key -match '^f([1-9]|1[0-2])$') { $vk = 0x6f + [int]$Matches[1] }
    if ($null -eq $vk) {
        throw (New-ToolException -Code 'UNSUPPORTED_KEY' -Message "Unsupported key '$Token'. Use arrows, WASD, digits, F1-F12, Return, Escape, Space, Tab, Ctrl, Shift, Alt, or a chord such as Ctrl+F9.")
    }
    return [ordered]@{ name = $normalized; vk = [int]$vk; modifier = $modifier }
}

function Get-KeySequence {
    param([string]$KeyText)
    if ([string]::IsNullOrWhiteSpace($KeyText)) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'key must not be empty.')
    }
    $tokens = @($KeyText.Split('+') | ForEach-Object { $_.Trim() })
    if ($tokens.Count -gt 8 -or @($tokens | Where-Object { $_ -eq '' }).Count -gt 0) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'Invalid key or hotkey syntax.')
    }
    $sequence = New-Object 'System.Collections.Generic.List[object]'
    foreach ($token in $tokens) {
        $descriptor = Get-KeyDescriptor -Token $token
        if ($sequence.Count -gt 0 -and -not $sequence[$sequence.Count - 1].modifier) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'Only modifier hotkey chords such as Ctrl+F9 are supported.')
        }
        if ($descriptor.modifier -and $sequence.Count -eq $tokens.Count - 1) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'A hotkey must end with a non-modifier key.')
        }
        $sequence.Add($descriptor)
    }
    return @($sequence.ToArray())
}

function Invoke-Status {
    param([long]$ProcessId = 0)
    $process = Resolve-GameProcess -ProcessId $ProcessId
    if ($null -eq $process) {
        return [ordered]@{
            ok = $true; running = $false; pid = $null; allowed_path = $AllowedExe
            process_alive = $false; main_hwnd = $null
            message = 'No permitted staged Magicka process is running.'
        }
    }
    $main = Get-MainGameWindow -Process $process
    $status = [ordered]@{
        ok = $true; running = $true; pid = $process.Id; path = $AllowedExe; allowed_path = $AllowedExe
        process_alive = (-not $process.HasExited); main_hwnd = $(if ($main -ne [IntPtr]::Zero) { $main.ToInt64() } else { $null })
        start_time_utc = $null; responding = $null; cpu_seconds = $null; working_set_bytes = $null; private_memory_bytes = $null
    }
    try { $status.start_time_utc = $process.StartTime.ToUniversalTime().ToString('o') } catch { }
    try { $status.responding = $process.Responding } catch { }
    try { $status.cpu_seconds = $process.TotalProcessorTime.TotalSeconds } catch { }
    try { $status.working_set_bytes = $process.WorkingSet64 } catch { }
    try { $status.private_memory_bytes = $process.PrivateMemorySize64 } catch { }
    if ($main -ne [IntPtr]::Zero) {
        $info = Get-WindowInfo -Hwnd $main -ProcessId $process.Id -Process $process
        $status.title = $info.title
        $status.rect = $info.rect
        $status.client_size = $info.client_size
        $status.dpi = $info.dpi
        $status.foreground = $info.foreground
        $status.window_responding = $info.responding
        $status.window_enabled = $info.enabled
        $status.minimized = $info.minimized
    } else {
        $status.title = $null; $status.rect = $null; $status.client_size = $null
        $status.dpi = $null; $status.foreground = $false; $status.window_responding = $null
        $status.message = 'The process is running but has not created a main game window.'
    }
    return $status
}

function Invoke-Windows {
    $process = Resolve-GameProcess
    if ($null -eq $process) { return [ordered]@{ ok = $true; running = $false; windows = @(); message = 'No permitted staged Magicka process is running.' } }
    $items = New-Object 'System.Collections.Generic.List[object]'
    foreach ($window in @(Find-AllowedWindows -Process $process)) {
        if ([MagickaMCPNative]::IsWindow($window) -and (Get-WindowProcessId -Hwnd $window) -eq $process.Id) {
            $items.Add((Get-WindowInfo -Hwnd $window -ProcessId $process.Id -Process $process))
        }
    }
    return [ordered]@{ ok = $true; running = $true; pid = $process.Id; windows = @($items.ToArray()) }
}

function Invoke-Focus {
    param($Arguments)
    $hwnd = Get-HwndArgument -Arguments $Arguments -Required
    $timeout = Get-OptionalInt64 -Arguments $Arguments -Name 'timeout_ms' -Default 1800 -Minimum 100 -Maximum 5000
    $process = Assert-AllowedWindow -Hwnd $hwnd
    return (Invoke-FocusWindow -Hwnd $hwnd -ProcessId $process.Id -TimeoutMs ([int]$timeout))
}

function Invoke-Screenshot {
    param($Arguments)
    $process = Resolve-GameProcess
    if ($null -eq $process) { return [ordered]@{ ok = $false; code = 'GAME_NOT_RUNNING'; message = 'No permitted staged Magicka process is running.' } }
    $main = Get-MainGameWindow -Process $process
    $requested = Get-HwndArgument -Arguments $Arguments
    $hwnd = if ($requested -ne [IntPtr]::Zero) { $requested } else { $main }
    if ($hwnd -eq [IntPtr]::Zero) { return [ordered]@{ ok = $false; code = 'WINDOW_NOT_FOUND'; pid = $process.Id; message = 'The game process has no usable window.' } }
    Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
    $focus = Invoke-FocusWindow -Hwnd $hwnd -ProcessId $process.Id
    if (-not $focus.ok) { return [ordered]@{ ok = $false; code = 'FOCUS_FAILED'; pid = $process.Id; hwnd = $hwnd.ToInt64(); message = $focus.message; screenshot_path = $null } }
    $process = Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id
    if ([MagickaMCPNative]::IsIconic($hwnd)) { return [ordered]@{ ok = $false; code = 'WINDOW_MINIMIZED'; message = 'The game window remained minimized.' } }
    $rect = New-Object 'MagickaMCPNative+RECT'
    if (-not [MagickaMCPNative]::GetWindowRect($hwnd, [ref]$rect)) { throw (New-ToolException -Code 'WINDOW_RECT_UNAVAILABLE' -Message 'Windows did not return a rectangle for the game window.') }
    $windowWidth = $rect.Right - $rect.Left
    $windowHeight = $rect.Bottom - $rect.Top
    if ($windowWidth -le 0 -or $windowHeight -le 0 -or $windowWidth -gt 16384 -or $windowHeight -gt 16384 -or
        ([long]$windowWidth * [long]$windowHeight) -gt 16000000) {
        throw (New-ToolException -Code 'INVALID_WINDOW_SIZE' -Message "Unsupported screenshot size ${windowWidth}x${windowHeight}.")
    }
    Assert-ForegroundWindow -Hwnd $hwnd -ProcessId $process.Id
    New-Item -ItemType Directory -Path $ScreenshotDirectory -Force | Out-Null
    $env:TMP = $BridgeTempDirectory; $env:TEMP = $BridgeTempDirectory; $env:TMPDIR = $BridgeTempDirectory
    Add-Type -AssemblyName System.Drawing
    $bitmap = $null
    $width = $windowWidth
    $height = $windowHeight
    $captureMethod = $null
    $wgcError = $null
    $fallbackReason = $null
    $path = $null
    try {
        try {
            Initialize-CaptureNative
            $frame = [MagickaWgcCapture]::Capture($hwnd, 6000)
            if ($null -eq $frame -or $frame.Pixels.Length -ne ($frame.Width * $frame.Height * 4)) {
                throw (New-ToolException -Code 'WGC_INVALID_FRAME' -Message 'WGC returned an empty or invalid BGRA frame.')
            }
            $width = [int]$frame.Width
            $height = [int]$frame.Height
            $bitmap = New-Object System.Drawing.Bitmap($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $lock = $bitmap.LockBits((New-Object System.Drawing.Rectangle(0, 0, $width, $height)),
                [System.Drawing.Imaging.ImageLockMode]::WriteOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            try {
                $rowBytes = $width * 4
                for ($y = 0; $y -lt $height; $y++) {
                    [Runtime.InteropServices.Marshal]::Copy([IntPtr]::Add($lock.Scan0, ($y * $lock.Stride)), $frame.Pixels, ($y * $rowBytes), $rowBytes)
                }
            } finally { $bitmap.UnlockBits($lock) }
            $captureMethod = 'Windows.Graphics.Capture (WGC/D3D11)'
        } catch {
            $wgcError = $_.Exception.Message
            if ($null -ne $bitmap) { $bitmap.Dispose(); $bitmap = $null }
        }
        if ($null -eq $bitmap) {
            Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
            Assert-ForegroundWindow -Hwnd $hwnd -ProcessId $process.Id
            $bitmap = New-Object System.Drawing.Bitmap($windowWidth, $windowHeight, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.Clear([System.Drawing.Color]::Black)
                $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0,
                    (New-Object System.Drawing.Size($windowWidth, $windowHeight)), [System.Drawing.CopyPixelOperation]::SourceCopy)
            } finally { $graphics.Dispose() }
            $width = $windowWidth
            $height = $windowHeight
            $captureMethod = 'Graphics.CopyFromScreen'
            $fallbackReason = 'WGC was unavailable or failed: ' + $wgcError
        }
        Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
        $name = 'magicka_' + $process.Id + '_' + $hwnd.ToInt64().ToString('x') + '_' + [DateTime]::UtcNow.ToString('yyyyMMdd_HHmmss_fff') + '_' + [Guid]::NewGuid().ToString('N').Substring(0, 6) + '.png'
        $path = Join-Path $ScreenshotDirectory $name
        $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally {
        if ($null -ne $bitmap) { $bitmap.Dispose() }
    }
    if ($null -eq $path) { throw (New-ToolException -Code 'SCREENSHOT_FAILED' -Message 'No screenshot file was produced.') }
    $bytes = [IO.File]::ReadAllBytes($path)
    return [ordered]@{
        ok = $true; pid = $process.Id; hwnd = $hwnd.ToInt64(); screenshot_path = $path
        width = $width; height = $height; mime_type = 'image/png'; capture_method = $captureMethod
        wgc_error = $wgcError; fallback_reason = $fallbackReason
        foreground = ([MagickaMCPNative]::GetForegroundWindow() -eq $hwnd)
        base64_png = [Convert]::ToBase64String($bytes)
        note = $(if ($captureMethod -like '*WGC*') { 'Window capture excludes occluding desktop overlays.' } else { 'Screen capture may include occluding desktop overlays.' })
    }
}

function Invoke-Click {
    param($Arguments)
    $process = Resolve-GameProcess
    if ($null -eq $process) { return [ordered]@{ ok = $false; code = 'GAME_NOT_RUNNING'; message = 'No permitted staged Magicka process is running.' } }
    $hwnd = Get-HwndArgument -Arguments $Arguments -Required
    $x = Get-RequiredInt64 -Arguments $Arguments -Name 'x' -Minimum 0 -Maximum 1000000
    $y = Get-RequiredInt64 -Arguments $Arguments -Name 'y' -Minimum 0 -Maximum 1000000
    $button = Get-StringArgument -Arguments $Arguments -Name 'button' -Default 'left'
    if ($button -notin @('left', 'right', 'middle')) { throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'button must be left, right, or middle.') }
    $count = Get-OptionalInt64 -Arguments $Arguments -Name 'click_count' -Default 1 -Minimum 1 -Maximum 100
    $interval = Get-OptionalInt64 -Arguments $Arguments -Name 'click_interval_ms' -Default 45 -Minimum 0 -Maximum 1000
    $space = Get-StringArgument -Arguments $Arguments -Name 'coordinate_space' -Default 'client'
    $mode = Get-InputMode -Arguments $Arguments
    $process = Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id
    Resolve-ClientScreenPoint -Hwnd $hwnd -X $x -Y $y -Space $space | Out-Null
    $flags = @{ left = @(0x0002, 0x0004); right = @(0x0008, 0x0010); middle = @(0x0020, 0x0040) }[$button]
    $messages = @{ left = @(0x0201, 0x0202); right = @(0x0204, 0x0205); middle = @(0x0207, 0x0208) }[$button]
    $buttonMask = @{ left = 0x0001; right = 0x0002; middle = 0x0010 }[$button]
    $completed = 0
    for ($i = 0; $i -lt $count; $i++) {
        $point = Resolve-ClientScreenPoint -Hwnd $hwnd -X $x -Y $y -Space $space
        if ($mode -eq 'send_input') {
            Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $process.Id
            Send-GlobalInput -Input ([MagickaMCPNative]::AbsoluteMouseInput($point.screen_x, $point.screen_y, $true))
            Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $process.Id
            Send-GlobalInput -Input ([MagickaMCPNative]::MouseInput(0, 0, [uint32]$flags[0]))
            if ($interval -gt 0) { Start-Sleep -Milliseconds $interval }
            Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $process.Id
            Send-GlobalInput -Input ([MagickaMCPNative]::MouseInput(0, 0, [uint32]$flags[1]))
        } else {
            Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
            $lparam = [MagickaMCPNative]::PackClientPoint($point.client_x, $point.client_y)
            if (-not [MagickaMCPNative]::PostMessage($hwnd, [uint32]$messages[0], [IntPtr]$buttonMask, $lparam)) { throw (New-ToolException -Code 'POST_MESSAGE_FAILED' -Message 'PostMessage rejected the mouse-down event.') }
            if ($interval -gt 0) { Start-Sleep -Milliseconds $interval }
            Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
            if (-not [MagickaMCPNative]::PostMessage($hwnd, [uint32]$messages[1], [IntPtr]::Zero, $lparam)) { throw (New-ToolException -Code 'POST_MESSAGE_FAILED' -Message 'PostMessage rejected the mouse-up event.') }
        }
        $completed++
    }
    return [ordered]@{ ok = $true; pid = $process.Id; hwnd = $hwnd.ToInt64(); input_mode = $mode; button = $button; requested_count = $count; completed_count = $completed; message = $(if ($mode -eq 'post_message') { 'Events were posted to the game HWND; delivery does not prove gameplay handling.' } else { 'Foreground-checked SendInput clicks were accepted by Windows.' }) }
}

function Invoke-Key {
    param($Arguments)
    $process = Resolve-GameProcess
    if ($null -eq $process) { return [ordered]@{ ok = $false; code = 'GAME_NOT_RUNNING'; message = 'No permitted staged Magicka process is running.' } }
    $hwnd = Get-HwndArgument -Arguments $Arguments -Required
    $keyText = Get-StringArgument -Arguments $Arguments -Name 'key'
    $action = Get-StringArgument -Arguments $Arguments -Name 'action' -Default 'press'
    if ($action -notin @('press', 'down', 'up')) { throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'action must be press, down, or up.') }
    $hold = Get-OptionalInt64 -Arguments $Arguments -Name 'hold_ms' -Default 60 -Minimum 0 -Maximum 60000
    $mode = Get-InputMode -Arguments $Arguments
    $sequence = @(Get-KeySequence -KeyText $keyText)
    $process = Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id
    $pressed = New-Object 'System.Collections.Generic.List[int]'
    $cleanupError = $null
    try {
        if ($action -eq 'up') {
            for ($i = $sequence.Count - 1; $i -ge 0; $i--) {
                if ($mode -eq 'send_input') {
                    Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $process.Id
                    Send-GlobalInput -Input ([MagickaMCPNative]::KeyInput([uint16]$sequence[$i].vk, $true))
                } else {
                    Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
                    $keyLParam = [MagickaMCPNative]::KeyLParam([uint16]$sequence[$i].vk, $true)
                    if (-not [MagickaMCPNative]::PostMessage($hwnd, 0x0101, [IntPtr]$sequence[$i].vk, $keyLParam)) { throw (New-ToolException -Code 'POST_MESSAGE_FAILED' -Message 'PostMessage rejected the key-up event.') }
                }
            }
        } else {
            for ($i = 0; $i -lt $sequence.Count; $i++) {
                if ($mode -eq 'send_input') {
                    Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $process.Id
                    Send-GlobalInput -Input ([MagickaMCPNative]::KeyInput([uint16]$sequence[$i].vk, $false))
                } else {
                    Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
                    $keyLParam = [MagickaMCPNative]::KeyLParam([uint16]$sequence[$i].vk, $false)
                    if (-not [MagickaMCPNative]::PostMessage($hwnd, 0x0100, [IntPtr]$sequence[$i].vk, $keyLParam)) { throw (New-ToolException -Code 'POST_MESSAGE_FAILED' -Message 'PostMessage rejected the key-down event.') }
                }
                $pressed.Add([int]$sequence[$i].vk)
                if ($action -eq 'down') { continue }
                if ($i -eq $sequence.Count - 1 -and $hold -gt 0) { Start-Sleep -Milliseconds $hold }
            }
            if ($action -eq 'press') {
                for ($i = $sequence.Count - 1; $i -ge 0; $i--) {
                    if ($mode -eq 'send_input') {
                        Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $process.Id
                        Send-GlobalInput -Input ([MagickaMCPNative]::KeyInput([uint16]$sequence[$i].vk, $true))
                    } else {
                        Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
                        $keyLParam = [MagickaMCPNative]::KeyLParam([uint16]$sequence[$i].vk, $true)
                    if (-not [MagickaMCPNative]::PostMessage($hwnd, 0x0101, [IntPtr]$sequence[$i].vk, $keyLParam)) { throw (New-ToolException -Code 'POST_MESSAGE_FAILED' -Message 'PostMessage rejected the key-up event.') }
                    }
                    $pressed.RemoveAt($pressed.Count - 1)
                }
            }
        }
    } catch {
        $cleanupError = $_
        if ($mode -eq 'send_input' -and $pressed.Count -gt 0) {
            for ($i = $pressed.Count - 1; $i -ge 0; $i--) {
                try {
                    $valid = Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id
                    if ([MagickaMCPNative]::GetForegroundWindow() -ne $hwnd) { break }
                    Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $valid.Id
                    Send-GlobalInput -Input ([MagickaMCPNative]::KeyInput([uint16]$pressed[$i], $true))
                } catch { break }
            }
        }
    }
    if ($null -ne $cleanupError) {
        $remaining = $pressed.Count
        throw (New-ToolException -Code 'KEY_INPUT_FAILED' -Message ($cleanupError.Exception.Message + $(if ($remaining -gt 0) { " Warning: $remaining key-down event(s) may not have been released." } else { '' })))
    }
    return [ordered]@{ ok = $true; pid = $process.Id; hwnd = $hwnd.ToInt64(); key = $keyText; action = $action; input_mode = $mode; held_keys = @($pressed.ToArray()); message = $(if ($action -eq 'down' -and $mode -eq 'send_input') { 'A key-down was sent; call game_key with action=up to release it.' } else { 'Key events were accepted.' }) }
}

function Invoke-MouseMove {
    param($Arguments)
    $process = Resolve-GameProcess
    if ($null -eq $process) { return [ordered]@{ ok = $false; code = 'GAME_NOT_RUNNING'; message = 'No permitted staged Magicka process is running.' } }
    $hwnd = Get-HwndArgument -Arguments $Arguments -Required
    $hasDx = $Arguments.PSObject.Properties.Name -contains 'dx'
    $hasDy = $Arguments.PSObject.Properties.Name -contains 'dy'
    $hasX = $Arguments.PSObject.Properties.Name -contains 'x'
    $hasY = $Arguments.PSObject.Properties.Name -contains 'y'
    if ($hasDx -ne $hasDy -or $hasX -ne $hasY -or ($hasDx -and $hasX)) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'Supply either both dx/dy or both absolute x/y client coordinates.')
    }
    if (-not $hasDx -and -not $hasX) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'Supply either dx/dy or x/y.')
    }
    $mode = Get-InputMode -Arguments $Arguments
    $process = Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id
    if ($hasX) {
        $x = Get-RequiredInt64 -Arguments $Arguments -Name 'x' -Minimum 0 -Maximum 1000000
        $y = Get-RequiredInt64 -Arguments $Arguments -Name 'y' -Minimum 0 -Maximum 1000000
        $point = Resolve-ClientScreenPoint -Hwnd $hwnd -X $x -Y $y -Space 'client'
        if ($mode -eq 'send_input') {
            Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $process.Id
            Send-GlobalInput -Input ([MagickaMCPNative]::AbsoluteMouseInput($point.screen_x, $point.screen_y, $true))
        } else {
            Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
            $lparam = [MagickaMCPNative]::PackClientPoint($point.client_x, $point.client_y)
            if (-not [MagickaMCPNative]::PostMessage($hwnd, 0x0200, [IntPtr]::Zero, $lparam)) { throw (New-ToolException -Code 'POST_MESSAGE_FAILED' -Message 'PostMessage rejected WM_MOUSEMOVE.') }
        }
    } else {
        $dx = Get-RequiredInt64 -Arguments $Arguments -Name 'dx' -Minimum -10000 -Maximum 10000
        $dy = Get-RequiredInt64 -Arguments $Arguments -Name 'dy' -Minimum -10000 -Maximum 10000
        if ($mode -eq 'send_input') {
            Assert-GlobalInputReady -Hwnd $hwnd -ProcessId $process.Id
            Send-GlobalInput -Input ([MagickaMCPNative]::MouseInput([int]$dx, [int]$dy, 0x0001))
        } else {
            $cursor = New-Object 'MagickaMCPNative+POINT'
            if (-not [MagickaMCPNative]::GetCursorPos([ref]$cursor)) { throw (New-ToolException -Code 'CURSOR_UNAVAILABLE' -Message 'GetCursorPos failed.') }
            $screenX = $cursor.X + [int]$dx; $screenY = $cursor.Y + [int]$dy
            $rect = New-Object 'MagickaMCPNative+RECT'
            [void][MagickaMCPNative]::GetWindowRect($hwnd, [ref]$rect)
            $origin = New-Object 'MagickaMCPNative+POINT'
            [void][MagickaMCPNative]::ClientToScreen($hwnd, [ref]$origin)
            $lparam = [MagickaMCPNative]::PackClientPoint($screenX - $origin.X, $screenY - $origin.Y)
            Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id | Out-Null
            if (-not [MagickaMCPNative]::PostMessage($hwnd, 0x0200, [IntPtr]::Zero, $lparam)) { throw (New-ToolException -Code 'POST_MESSAGE_FAILED' -Message 'PostMessage rejected WM_MOUSEMOVE.') }
        }
    }
    $after = New-Object 'MagickaMCPNative+POINT'
    [void][MagickaMCPNative]::GetCursorPos([ref]$after)
    return [ordered]@{ ok = $true; pid = $process.Id; hwnd = $hwnd.ToInt64(); input_mode = $mode; cursor_after = [ordered]@{ x = $after.X; y = $after.Y }; message = 'Mouse move was accepted by Windows.' }
}

function Convert-AudioSnapshot {
    param([System.Diagnostics.Process]$Process)
    Initialize-AudioNative
    $snapshot = [MagickaCoreAudio]::ForProcess([uint32]$Process.Id)
    $sessions = New-Object 'System.Collections.Generic.List[object]'
    $stateNames = @{ 0 = 'inactive'; 1 = 'active'; 2 = 'expired' }
    foreach ($session in $snapshot.Sessions) {
        $volume = $null; $mute = $null; $state = $null; $stateError = $null
        if (-not [double]::IsNaN($session.Volume)) { $volume = [double]$session.Volume }
        if ($session.Mute.HasValue) { $mute = [bool]$session.Mute }
        if ($stateNames.ContainsKey([int]$session.State)) {
            $state = $stateNames[[int]$session.State]
        } else {
            $stateError = $(if ([string]::IsNullOrWhiteSpace($session.StateError)) { 'Core Audio returned an unknown session state.' } else { $session.StateError })
        }
        $sessions.Add([ordered]@{
            pid = [long]$session.Pid
            state = $state
            state_error = $stateError
            volume = $volume
            volume_error = $session.VolumeError
            mute = $mute
            mute_error = $session.MuteError
            peak_meter = [ordered]@{ value = $(if ($session.Peak.HasValue) { [double]$session.Peak.Value } else { $null }); channel_count = $session.PeakChannelCount; explanation = $session.PeakExplanation }
            session_identifier = $session.SessionIdentifier
            session_instance_identifier = $session.SessionInstanceIdentifier
            display_name = $session.DisplayName
            endpoint_id = $session.EndpointId
        })
    }
    $active = @($sessions.ToArray() | Where-Object { $_.state -eq 'active' }).Count -gt 0
    return [ordered]@{
        ok = $true; running = $true; pid = $Process.Id; audio_available = [bool]$snapshot.Available
        status = $(if ($snapshot.Available) { 'ok' } else { 'unavailable' })
        render_endpoint_count = [int]$snapshot.RenderEndpointCount; session_endpoint_count = [int]$snapshot.SessionEndpointCount
        audio_active = $active; session_count = $sessions.Count; sessions = @($sessions.ToArray())
        unavailable_reason = $(if ($snapshot.Available) { $null } else { $snapshot.Message })
        message = $snapshot.Message
        peak_meter_note = 'Peak values are null when the session does not expose usable Core Audio metering; the per-session explanation identifies why.'
    }
}

function Invoke-Audio {
    $process = Resolve-GameProcess
    if ($null -eq $process) {
        return [ordered]@{ ok = $true; running = $false; pid = $null; audio_available = $false; audio_active = $false; session_count = 0; sessions = @(); unavailable_reason = 'No permitted staged Magicka process is running; Core Audio was not queried.'; peak_meter_note = 'Peak is null because there is no game PID to query.'; message = 'No permitted staged Magicka process is running.' }
    }
    return (Convert-AudioSnapshot -Process $process)
}

function Invoke-Wait {
    param($Arguments)
    $condition = Get-StringArgument -Arguments $Arguments -Name 'condition'
    if ($condition -notin @('process_alive', 'window_exists', 'window_foreground', 'audio_active')) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'condition must be process_alive, window_exists, window_foreground, or audio_active.')
    }
    $expected = $true
    if ($Arguments.PSObject.Properties.Name -contains 'expected' -and $Arguments.expected -isnot [bool]) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'expected must be a boolean.')
    }
    if ($Arguments.PSObject.Properties.Name -contains 'expected') { $expected = [bool]$Arguments.expected }
    $timeout = Get-OptionalInt64 -Arguments $Arguments -Name 'timeout_ms' -Default 10000 -Minimum 0 -Maximum 300000
    $interval = Get-OptionalInt64 -Arguments $Arguments -Name 'interval_ms' -Default 200 -Minimum 10 -Maximum 5000
    $requestedHwnd = Get-HwndArgument -Arguments $Arguments
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    $last = $false
    do {
        $process = Resolve-GameProcess
        $hwnd = $requestedHwnd
        if ($hwnd -eq [IntPtr]::Zero -and $null -ne $process) { $hwnd = Get-MainGameWindow -Process $process }
        switch ($condition) {
            'process_alive' { $last = ($null -ne $process) }
            'window_exists' { $last = ($hwnd -ne [IntPtr]::Zero -and [MagickaMCPNative]::IsWindow($hwnd) -and $null -ne $process -and (Get-WindowProcessId -Hwnd $hwnd) -eq $process.Id) }
            'window_foreground' { $last = ($hwnd -ne [IntPtr]::Zero -and [MagickaMCPNative]::IsWindow($hwnd) -and $null -ne $process -and [MagickaMCPNative]::GetForegroundWindow() -eq $hwnd -and (Get-WindowProcessId -Hwnd $hwnd) -eq $process.Id) }
            'audio_active' { $last = ($null -ne $process -and (Convert-AudioSnapshot -Process $process).audio_active) }
        }
        if ($last -eq $expected) {
            return [ordered]@{ ok = $true; condition = $condition; expected = $expected; condition_met = $true; actual = $last; timed_out = $false; elapsed_ms = $deadline.ElapsedMilliseconds; pid = $(if ($null -ne $process) { $process.Id } else { $null }) }
        }
        $remaining = $timeout - $deadline.ElapsedMilliseconds
        if ($remaining -le 0) { break }
        Start-Sleep -Milliseconds ([int][Math]::Min($interval, $remaining))
    } while ($deadline.ElapsedMilliseconds -lt $timeout)
    return [ordered]@{ ok = $true; condition = $condition; expected = $expected; condition_met = $false; actual = $last; timed_out = $true; elapsed_ms = $deadline.ElapsedMilliseconds; message = 'The bounded wait timed out.' }
}

function Stop-ExactAllowedProcess {
    param([System.Diagnostics.Process]$Process)
    if (-not (Test-ProcessAllowed -Process $Process)) {
        throw (New-ToolException -Code 'PROCESS_NOT_ALLOWED' -Message 'Refusing to stop a process whose full executable path is not the permitted staged exe.')
    }
    $start = $null
    try { $start = $Process.StartTime.ToUniversalTime().Ticks } catch { }
    if ($null -eq $start) {
        throw (New-ToolException -Code 'PROCESS_IDENTITY_UNAVAILABLE' -Message 'The process start time is unavailable; refusing PID-based termination.')
    }
    $exactPid = [uint32]$Process.Id
    $handle = [MagickaMCPNative]::OpenProcess(0x1001, $false, $exactPid)
    if ($handle -eq [IntPtr]::Zero) {
        $Process.Refresh()
        if ($Process.HasExited) { return $false }
        throw (New-ToolException -Code 'PROCESS_STOP_FAILED' -Message ("OpenProcess failed for exact PID $exactPid with Win32 error $([Runtime.InteropServices.Marshal]::GetLastWin32Error())."))
    }
    try {
        $pathLength = [uint32]32768
        $pathBuilder = New-Object System.Text.StringBuilder(32768)
        if (-not [MagickaMCPNative]::QueryFullProcessImageName($handle, 0, $pathBuilder, [ref]$pathLength)) {
            throw (New-ToolException -Code 'PROCESS_STOP_FAILED' -Message ("QueryFullProcessImageName failed with Win32 error $([Runtime.InteropServices.Marshal]::GetLastWin32Error())."))
        }
        if (-not (Test-AllowedExePath -Path $pathBuilder.ToString())) {
            throw (New-ToolException -Code 'PROCESS_NOT_ALLOWED' -Message 'The exact process handle resolves to a different executable; nothing was terminated.')
        }
        [long]$creation = 0; [long]$exit = 0; [long]$kernel = 0; [long]$user = 0
        if (-not [MagickaMCPNative]::GetProcessTimes($handle, [ref]$creation, [ref]$exit, [ref]$kernel, [ref]$user)) {
            throw (New-ToolException -Code 'PROCESS_STOP_FAILED' -Message ("GetProcessTimes failed with Win32 error $([Runtime.InteropServices.Marshal]::GetLastWin32Error())."))
        }
        if ($creation -ne $start) {
            throw (New-ToolException -Code 'PROCESS_IDENTITY_CHANGED' -Message 'The exact process handle has a different start time; refusing PID-reuse termination.')
        }
        if (-not [MagickaMCPNative]::TerminateProcess($handle, 1)) {
            if ([MagickaMCPNative]::WaitForSingleObject($handle, 0) -eq 0) { return $false }
            throw (New-ToolException -Code 'PROCESS_STOP_FAILED' -Message ("TerminateProcess failed for exact PID $exactPid with Win32 error $([Runtime.InteropServices.Marshal]::GetLastWin32Error())."))
        }
        [void][MagickaMCPNative]::WaitForSingleObject($handle, 5000)
    } finally {
        [void][MagickaMCPNative]::CloseHandle($handle)
    }
    $Process.Refresh()
    return (-not $Process.HasExited)
}

function Invoke-Close {
    param($Arguments)
    $mutex = New-GameLaunchMutex
    $acquired = $false
    try {
        try { $acquired = $mutex.WaitOne(10000) } catch [Threading.AbandonedMutexException] { $acquired = $true }
        if (-not $acquired) { throw (New-ToolException -Code 'LAUNCH_BUSY' -Message 'Another bridge launch/close operation is in progress.') }
        return (Invoke-CloseCore -Arguments $Arguments)
    } finally {
        if ($acquired) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}

function Invoke-CloseCore {
    param($Arguments)
    $requestedPid = Get-OptionalInt64 -Arguments $Arguments -Name 'pid' -Default 0 -Minimum 1 -Maximum 2147483647
    $requestedHwnd = Get-HwndArgument -Arguments $Arguments
    $timeout = Get-OptionalInt64 -Arguments $Arguments -Name 'timeout_ms' -Default 5000 -Minimum 0 -Maximum 60000
    if ($requestedPid -gt 0) {
        $process = Resolve-GameProcess -ProcessId $requestedPid
        if ($null -eq $process) { return [ordered]@{ ok = $false; code = 'PROCESS_NOT_ALLOWED'; actions = @(); message = 'The requested PID is absent or its full path is not the permitted staged exe. Nothing was closed.' } }
    } else { $process = Resolve-GameProcess }
    if ($null -eq $process) { return [ordered]@{ ok = $true; running = $false; actions = @(); message = 'No permitted staged Magicka process is running.' } }
    if ($requestedHwnd -ne [IntPtr]::Zero) {
        $windowProcess = Assert-AllowedWindow -Hwnd $requestedHwnd -ExpectedPid $process.Id
        $hwnd = $requestedHwnd
    } else {
        $hwnd = Get-MainGameWindow -Process $process
    }
    $actions = New-Object 'System.Collections.Generic.List[string]'
    $graceful = $false
    if ($hwnd -ne [IntPtr]::Zero) {
        $windowProcess = Assert-AllowedWindow -Hwnd $hwnd -ExpectedPid $process.Id
        if (-not [MagickaMCPNative]::PostMessage($hwnd, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)) {
            $actions.Add('WM_CLOSE post failed for the permitted HWND.')
        } else {
            $actions.Add("Posted WM_CLOSE to permitted HWND $($hwnd.ToInt64()).")
            $graceful = $true
        }
    } else {
        $actions.Add('No permitted game HWND was available for graceful close.')
    }
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    do {
        $process.Refresh()
        if ($process.HasExited) { break }
        $remaining = $timeout - $deadline.ElapsedMilliseconds
        if ($remaining -le 0) { break }
        Start-Sleep -Milliseconds ([int][Math]::Min(100, $remaining))
    } while ($deadline.ElapsedMilliseconds -lt $timeout)
    $forced = $false
    if (-not $process.HasExited) {
        $stillRunning = Stop-ExactAllowedProcess -Process $process
        $forced = (-not $stillRunning)
        if ($forced) {
            $actions.Add("Stopped exact PID $($process.Id) only after revalidating the full staged path and start time on one process handle.")
        } else {
            $actions.Add("Exact PID $($process.Id) did not exit within the termination wait.")
        }
    }
    $process.Refresh()
    return [ordered]@{
        ok = (-not $process.HasExited); running = (-not $process.HasExited); pid = $process.Id; path = $AllowedExe
        hwnd = $(if ($null -ne $hwnd -and $hwnd -ne [IntPtr]::Zero) { $hwnd.ToInt64() } else { $null })
        graceful_close_sent = $graceful; forced_termination = $forced; actions = @($actions.ToArray())
        message = $(if (-not $process.HasExited) { 'The permitted process is closed.' } else { 'The permitted process is still running.' })
    }
}

function New-GameLaunchMutex {
    $hash = [Security.Cryptography.SHA256]::Create()
    try { $bytes = $hash.ComputeHash([Text.Encoding]::UTF8.GetBytes($AllowedExe.ToLowerInvariant())) }
    finally { $hash.Dispose() }
    $suffix = [BitConverter]::ToString($bytes).Replace('-', '').Substring(0, 16)
    return (New-Object System.Threading.Mutex($false, "Local\MagickaMCPLaunch_$suffix"))
}

function Invoke-Launch {
    if (-not [IO.File]::Exists($AllowedExe)) {
        throw (New-ToolException -Code 'STAGED_EXE_MISSING' -Message "The permitted staged exe does not exist: $AllowedExe")
    }
    if (-not [IO.File]::Exists($LaunchScript)) {
        throw (New-ToolException -Code 'LAUNCHER_MISSING' -Message "The required primary-profile launcher does not exist: $LaunchScript")
    }
    $mutex = New-GameLaunchMutex
    $acquired = $false
    $launcher = $null
    $launcherStdoutPath = Join-Path $BridgeTempDirectory ("launch-" + [Guid]::NewGuid().ToString('N') + '.stdout.txt')
    $launcherStderrPath = Join-Path $BridgeTempDirectory ("launch-" + [Guid]::NewGuid().ToString('N') + '.stderr.txt')
    $oldSteamAppId = $env:SteamAppId; $oldSteamGameId = $env:SteamGameId
    try {
        try { $acquired = $mutex.WaitOne(10000) } catch [Threading.AbandonedMutexException] { $acquired = $true }
        if (-not $acquired) { throw (New-ToolException -Code 'LAUNCH_BUSY' -Message 'Another bridge launch/close operation is in progress.') }
        $processes = @(Get-AllowedGameProcesses)
        if ($processes.Count -gt 0) {
            $process = Resolve-GameProcess
            $status = Invoke-Status -ProcessId $process.Id
            return [ordered]@{ ok = $true; launched = $false; duplicate_prevented = $true; running = $status.running; pid = $status.pid; hwnd = $status.main_hwnd; path = $status.path; allowed_path = $AllowedExe; start_time_utc = $status.start_time_utc; launcher = $LaunchScript; profile = $LaunchProfile; message = 'A permitted staged Magicka process already exists; no duplicate was started.' }
        }
        $env:SteamAppId = '42910'; $env:SteamGameId = '42910'
        $deadline = [Diagnostics.Stopwatch]::StartNew()
        try {
            $launcher = Start-Process -FilePath $PowerShellPath -ArgumentList @('-NoLogo', '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $LaunchScript, '-Profile', $LaunchProfile, '-SettleSeconds', "$LaunchSettleSeconds") -WorkingDirectory $GameDirectory -PassThru -WindowStyle Hidden -RedirectStandardOutput $launcherStdoutPath -RedirectStandardError $launcherStderrPath -ErrorAction Stop
        }
        catch { throw (New-ToolException -Code 'LAUNCHER_START_FAILED' -Message "Could not start the required primary-profile launcher: $($_.Exception.Message)") }
        if (-not $launcher.WaitForExit(45000)) {
            try { if (-not $launcher.HasExited) { $launcher.Kill(); $launcher.WaitForExit(5000) | Out-Null } } catch { }
            throw (New-ToolException -Code 'LAUNCHER_TIMEOUT' -Message 'The primary-profile launcher did not finish within 45 seconds; only the bridge-owned launcher process was stopped.')
        }
        $stdout = [IO.File]::ReadAllText($launcherStdoutPath)
        $stderr = [IO.File]::ReadAllText($launcherStderrPath)
        $launcherExitCode = $launcher.ExitCode
        $resultMatch = [regex]::Match($stdout, 'STAGED_LAUNCH_RESULT=PASS\s+pid=(\d+)')
        if ($launcherExitCode -ne 0 -or -not $resultMatch.Success) {
            $stdoutTail = $stdout.Trim()
            $stderrTail = $stderr.Trim()
            if ($stdoutTail.Length -gt 4000) { $stdoutTail = $stdoutTail.Substring($stdoutTail.Length - 4000) }
            if ($stderrTail.Length -gt 4000) { $stderrTail = $stderrTail.Substring($stderrTail.Length - 4000) }
            $detail = if (-not [string]::IsNullOrWhiteSpace($stderrTail)) { $stderrTail } elseif (-not [string]::IsNullOrWhiteSpace($stdoutTail)) { $stdoutTail } else { 'No launcher diagnostic was produced.' }
            return [ordered]@{
                ok = $false; code = $(if ($launcherExitCode -ne 0) { 'LAUNCHER_FAILED' } else { 'LAUNCHER_RESULT_INVALID' })
                launched = $false; running = $null; pid = $null; hwnd = $null; path = $AllowedExe
                launcher = $LaunchScript; profile = $LaunchProfile; settle_seconds = $LaunchSettleSeconds
                launcher_exit_code = $launcherExitCode; launcher_stdout_tail = $stdoutTail; launcher_stderr_tail = $stderrTail
                elapsed_ms = $deadline.ElapsedMilliseconds; message = "The primary-profile launcher did not report a verified staged launch (exit $launcherExitCode): $detail"
            }
        }
        $launchedPid = [long]$resultMatch.Groups[1].Value
        $process = Resolve-GameProcess -ProcessId $launchedPid
        if ($null -eq $process) {
            throw (New-ToolException -Code 'PROCESS_NOT_ALLOWED' -Message "Launcher PID $launchedPid is absent or its full path is not the exact permitted staged executable.")
        }
        $startTimeUtc = $null
        try { $startTimeUtc = $process.StartTime.ToUniversalTime().ToString('o') }
        catch { throw (New-ToolException -Code 'PROCESS_IDENTITY_UNAVAILABLE' -Message 'The launched staged process start time is unavailable; refusing an unverified launch result.') }
        $main = Get-MainGameWindow -Process $process
        if ($main -ne [IntPtr]::Zero) { Assert-AllowedWindow -Hwnd $main -ExpectedPid $launchedPid | Out-Null }
        $status = Invoke-Status -ProcessId $launchedPid
        if (-not $status.ok -or -not $status.running -or $status.pid -ne $launchedPid -or -not (Test-AllowedExePath -Path $status.path) -or $status.start_time_utc -ne $startTimeUtc) {
            throw (New-ToolException -Code 'LAUNCH_RESULT_MISMATCH' -Message 'The launched process did not retain the exact permitted PID, executable path, and start time through status verification.')
        }
        return [ordered]@{
            ok = $true; launched = $true; duplicate_prevented = $true; running = $status.running; pid = $status.pid; hwnd = $status.main_hwnd
            path = $status.path; allowed_path = $AllowedExe; start_time_utc = $status.start_time_utc; process_alive = $status.process_alive; responding = $status.responding
            steam_app_id = 42910; launcher = $LaunchScript; profile = $LaunchProfile; settle_seconds = $LaunchSettleSeconds; launcher_exit_code = $launcherExitCode
            working_directory = $GameDirectory; elapsed_ms = $deadline.ElapsedMilliseconds
            message = 'The primary-profile launcher completed successfully and the exact staged process was verified.'
        }
    } finally {
        $env:SteamAppId = $oldSteamAppId; $env:SteamGameId = $oldSteamGameId
        if ($null -ne $launcher) { $launcher.Dispose() }
        Remove-Item -LiteralPath $launcherStdoutPath, $launcherStderrPath -Force -ErrorAction SilentlyContinue
        if ($acquired) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}

function Invoke-BridgeTool {
    param([string]$Tool, $Arguments)
    if ($null -eq $Arguments) { $Arguments = New-Object psobject }
    if ($Tool -eq 'game_launch') {
        $argumentNames = if ($null -eq $Arguments) { @() } else { @($Arguments.PSObject.Properties | ForEach-Object { $_.Name }) }
        if (@($argumentNames).Count -gt 0) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'game_launch accepts no arguments; the fixed primary-profile launcher owns all game options.')
        }
    }
    switch ($Tool) {
        'game_launch' { return (Invoke-Launch) }
        'game_status' { return (Invoke-Status) }
        'game_windows' { return (Invoke-Windows) }
        'game_focus' { return (Invoke-Focus -Arguments $Arguments) }
        'game_screenshot' { return (Invoke-Screenshot -Arguments $Arguments) }
        'game_click' { return (Invoke-Click -Arguments $Arguments) }
        'game_key' { return (Invoke-Key -Arguments $Arguments) }
        'game_mouse_move' { return (Invoke-MouseMove -Arguments $Arguments) }
        'game_audio' { return (Invoke-Audio) }
        'game_wait' { return (Invoke-Wait -Arguments $Arguments) }
        'game_close' { return (Invoke-Close -Arguments $Arguments) }
        default { throw (New-ToolException -Code 'UNKNOWN_TOOL' -Message "Unknown bridge tool '$Tool'.") }
    }
}

try {
    Assert-DOnlyTemp
    Initialize-WindowNative
    Initialize-CaptureNative
    Initialize-AudioNative
    try { [void][MagickaMCPNative]::SetProcessDpiAwarenessContext([IntPtr](-4)) } catch { }
    if ([string]::IsNullOrWhiteSpace($RequestBase64)) { throw (New-ToolException -Code 'INVALID_REQUEST' -Message 'RequestBase64 is required.') }
    if ($RequestBase64.Length -gt 262144) { throw (New-ToolException -Code 'INVALID_REQUEST' -Message 'RequestBase64 exceeds the 256 KiB safety limit.') }
    $requestBytes = [Convert]::FromBase64String($RequestBase64)
    $requestJson = [Text.Encoding]::UTF8.GetString($requestBytes)
    $request = $requestJson | ConvertFrom-Json
    if ($request.version -ne 1 -or $request.tool -isnot [string]) {
        throw (New-ToolException -Code 'INVALID_REQUEST' -Message 'The backend request must contain version=1 and a string tool name.')
    }
    $arguments = $null
    if ($request.PSObject.Properties.Name -contains 'arguments') { $arguments = $request.arguments }
    $result = Invoke-BridgeTool -Tool $request.tool -Arguments $arguments
    $json = $result | ConvertTo-Json -Depth 12 -Compress
    [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
    [Console]::Out.WriteLine($json)
} catch {
    $exception = $_.Exception
    $code = 'BACKEND_ERROR'
    if ($exception.PSObject.Properties.Name -contains 'ToolCode') { $code = [string]$exception.ToolCode }
    $failure = [ordered]@{
        ok = $false; code = $code; message = $exception.Message; error_type = $exception.GetType().FullName
        script_stack_trace = $_.ScriptStackTrace; invocation_position = $_.InvocationInfo.PositionMessage
    }
    [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
    [Console]::Out.WriteLine(($failure | ConvertTo-Json -Depth 6 -Compress))
    exit 1
}
