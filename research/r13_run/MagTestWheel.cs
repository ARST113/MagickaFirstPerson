using System;
using System.Runtime.InteropServices;
public static class MagTestWheel
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern void mouse_event(uint button, uint x, uint y, int delta, UIntPtr extra);
    public static void Step(IntPtr window, int direction)
    {
        if (window == IntPtr.Zero || window != GetForegroundWindow() || (direction != 1 && direction != -1))
            throw new InvalidOperationException("Wheel requires a focused test window and one notch.");
        mouse_event(0x0800u, 0, 0, direction * 120, UIntPtr.Zero);
    }
}
