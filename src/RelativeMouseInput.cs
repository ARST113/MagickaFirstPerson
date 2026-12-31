using System;
namespace MagickaFirstPerson
{
    // Window-system calls stay on the render thread; this class transfers only
    // relative deltas to the simulation thread.
    public sealed class RelativeMouseInput
    {
        bool centered, confirming;
        int centerX, centerY, windowX, windowY, baselineX, baselineY, pendingX, pendingY;
        const uint WarmupMs = 220u;
        int acquiredAt;

        // ClipCursor can alternate between two monitors for many Draws while
        // the foreground HWND is still the old one. XNA reports either the
        // other client's coordinates or a point pinned to this client's rim.
        // Neither is a look delta or a usable post-warp baseline.
        static bool InsideClient(int x, int y, int cx, int cy)
        {
            return x > 0 && y > 0 && x < 2 * cx - 1 && y < 2 * cy - 1;
        }

        // A foreground hand-off can straddle Update, Draw and a WinForms
        // ClipCursor request. Re-measure every warp throughout that hand-off,
        // even on monitors running at very different frame rates.
        public bool SampleFrame(int x,int y,int cx,int cy,int left,int top,bool active,int now)
        {
            lock (this)
            {
                if (!active) return Sample(0,0,0,0,false);
                if (!centered || cx!=centerX || cy!=centerY || left!=windowX || top!=windowY)
                    acquiredAt = now;
                if (unchecked((uint)(now-acquiredAt)) < WarmupMs || !InsideClient(x,y,cx,cy))
                    confirming = true;
                return Sample(x,y,cx,cy,left,top,true);
            }
        }

        public void ConsumeFrame(bool foreground,int now,out int x,out int y)
        {
            lock (this)
            {
                x = y = 0;
                if (!foreground)
                {
                    Sample(0,0,0,0,false);
                    return;
                }
                if (!centered || unchecked((uint)(now-acquiredAt)) < WarmupMs) return;
                Consume(out x,out y);
            }
        }
        public bool Sample(int x, int y, int cx, int cy, bool active)
        {
            return Sample(x,y,cx,cy,0,0,active);
        }

        public bool Sample(int x, int y, int cx, int cy, int left, int top, bool active)
        {
            lock (this)
            {
                if (!active) { centered = confirming = false; pendingX = pendingY = 0; return false; }
                bool acquiring = !centered || cx != centerX || cy != centerY ||
                    left != windowX || top != windowY;
                // The first post-warp readback can still belong to the previous
                // window. Suppress the next delta and measure the centre again.
                // Never clamp or filter a normal turn after this one-frame guard.
                bool recenter = acquiring || confirming;
                confirming = acquiring;
                if (!recenter) { pendingX += x - baselineX; pendingY += y - baselineY; }
                else
                {
                    pendingX = pendingY = 0;
                    if (acquiring) { baselineX = cx; baselineY = cy; }
                }
                windowX = left; windowY = top;
                centerX = cx; centerY = cy; centered = true;
                return recenter;
            }
        }
        // XNA 3.1 can report a DPI-converted client coordinate after a warp.
        // Measure that coordinate on acquisition instead of assuming it equals
        // the SetPosition argument. A stationary cursor then has exactly zero delta.
        public void SetRecenterResult(int x, int y)
        {
            lock (this)
            {
                if (!centered) return;
                // A failed warp to a different display is not a new baseline.
                // This guard only applies to post-warp measurements.
                if (!InsideClient(x,y,centerX,centerY))
                {
                    confirming = true;
                    return;
                }
                baselineX = x;
                baselineY = y;
            }
        }
        public void Consume(out int x, out int y)
        {
            lock (this) { x = pendingX; y = pendingY; pendingX = pendingY = 0; }
        }
    }
}
