using System;

namespace MagickaFirstPerson
{
    // Physics-thread state. The render thread reads only the packed cursor.
    // Bits 0..7 are KeyboardBindings, NOT Elements or atlas tile numbers.
    internal sealed class SpellDial
    {
        private int rawKeys;
        private bool ready, held, leftHeld, open, clicked, cancelled;
        private double x, y;
        private int sector;
        internal int Pressed;
        internal volatile int View;
        internal volatile bool Upper;

        // Clockwise from fire at twelve o'clock. Corresponding Q/E/R/F
        // keys in the two rows are always across from one another.
        private static readonly int[] ring = { 7, 4, 5, 6, 3, 0, 1, 2 };
        internal static int Binding(int i) { return ring[i]; }

        internal void Reset()
        {
            ready = held = leftHeld = open = clicked = cancelled = Upper = false;
            View = Pressed = rawKeys = 0;
            sector = -1;
            x = y = 0;
        }

        private void Select(int dx, int dy)
        {
            x += dx;
            y += dy;
            double radius = Math.Sqrt(x * x + y * y);
            if (radius > 72.0)
            {
                x *= 72.0 / radius;
                y *= 72.0 / radius;
            }
            if (radius < (sector < 0 ? 16.0 : 11.0))
            {
                sector = -1;
                return;
            }
            double angle = Math.Atan2(x, -y) * (4.0 / Math.PI);
            if (sector >= 0)
            {
                double gap = Math.Abs(angle - sector);
                gap = Math.Min(gap, 8.0 - gap);
                if (gap < .572) return;
            }
            sector = ((int)Math.Floor(angle + .5)) & 7;
        }

        // Return true only on ticks owned by the dial. Never perform a
        // command directly. A press goes through the native element gate.
        internal bool Poll(int physical, bool shift, bool trigger, bool left, bool right,
            bool blocked, int dx, int dy)
        {
            Pressed = 0;
            Upper = shift;
            bool start = ready && trigger && !held;
            bool click = left && !leftHeld;
            int down = ready ? physical & ~rawKeys : 0;
            rawKeys = physical;
            ready = true;
            held = trigger;
            leftHeld = left;
            if (start && !left && !right && !blocked)
            {
                open = true;
                cancelled = clicked = false;
                x = y = 0;
                sector = -1;
            }
            if (open)
            {
                if (right || blocked) cancelled = true;
                if (!cancelled)
                {
                    Select(dx, dy);
                    if (sector >= 0 && (click || (!trigger && !clicked)))
                        Pressed = 1 << Binding(sector);
                    if (click) clicked = true;
                }
                open = trigger;
                View = (!open || cancelled) ? 0 : (sector + 2) |
                    (((int)Math.Round(x) + 72) << 4) |
                    (((int)Math.Round(y) + 72) << 12) | (clicked ? 1 << 20 : 0);
                return true;
            }
            // Shift changes the meaning of the physical edge, not its timing.
            // Holding Q while toggling Shift must never enter a second element.
            Pressed = shift ? (down & 15) | (down >> 4) : down;
            return false;
        }
    }
}
