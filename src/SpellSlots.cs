using System;

namespace MagickaFirstPerson
{
    // Five resolved slots in order. A nonzero nibble is a HUD tile plus one.
    // The value is independent of the key layout and fits in an atomic int.
    internal static class SpellSlots
    {
        internal const int Width = 352;
        internal const int Height = 60;

        internal static int Append(int packed, int index, int bits)
        {
            // Earth through Steam, including Ice. "All" is a magick sentinel.
            if (index < 0 || index >= 5 || bits < 1 || bits > 512 || (bits & (bits-1)) != 0)
                return -1;
            int value = 1;
            while ((bits >>= 1) != 0) ++value;
            return packed | (value << (4*index));
        }

        internal static int Tile(int packed, int i) { return ((packed >> (4*i)) & 15)-1; }
        internal static int Count(int packed)
        {
            int n = 0;
            while (packed > 0) { ++n; packed >>= 4; }
            return n;
        }

        // Keep the five sockets stationary, even with no spells selected. The
        // dial ends at 73.54%, unobstructed dialog starts at 82% of height.
        internal static float Layout(int w, int h, out int x, out int y)
        {
            float s = Math.Min(w / 1120f, h / 750f);
            // Lower-left KeyboardHUD is in pixels, regardless of UI scale.
            if (w >= 320 && h*.819f >= h-158)
                s = Math.Min(s,(w-280f)/Width);
            int width = (int)Math.Round(Width*s);
            x = (w-width)/2;
            if (x < 272 && h*.819f >= h-158 && w >= 320) x = 272;
            y = (int)Math.Round(h*.778f - Height*s*.5f);
            return s;
        }
    }
}
