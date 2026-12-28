using System;
namespace MagickaFirstPerson
{
    // Window-system calls stay on the render thread; this class transfers only
    // relative deltas to the simulation thread.
    public sealed class RelativeMouseInput
    {
        bool centered;
        int centerX, centerY, baselineX, baselineY, pendingX, pendingY;
        public bool Sample(int x, int y, int cx, int cy, bool active)
        {
            lock (this)
            {
                if (!active) { centered = false; pendingX = pendingY = 0; return false; }
                bool acquiring = !centered || cx != centerX || cy != centerY;
                if (!acquiring) { pendingX += x - baselineX; pendingY += y - baselineY; }
                else { pendingX = pendingY = 0; baselineX = cx; baselineY = cy; }
                centerX = cx; centerY = cy; centered = true;
                return acquiring;
            }
        }
        // XNA 3.1 can report a DPI-converted client coordinate after a warp.
        // Measure that coordinate on acquisition instead of assuming it equals
        // the SetPosition argument. A stationary cursor then has exactly zero delta.
        public void SetRecenterResult(int x, int y)
        {
            lock (this) { baselineX = x; baselineY = y; }
        }
        public void Consume(out int x, out int y)
        {
            lock (this) { x = pendingX; y = pendingY; pendingX = pendingY = 0; }
        }
    }
}
