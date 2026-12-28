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

        // The sword marks a second, independent list. Keep the hilt and the
        // first gem fixed while the enchanted item gains or loses elements.
        internal static int WeaponWidth(int count) { return 68+48*count; }
        internal static float WeaponLayout(int w, int h, out int x, out int y)
        {
            int left, top;
            float scale = Layout(w,h,out left,out top);
            int gap = Math.Max(5,(int)Math.Round(18*scale));
            x = left+(int)Math.Round(Width*scale)+gap;
            int limit = w-x-gap;
            if (limit < WeaponWidth(5)*scale*.50f)
            {
                // Compact viewports have no space alongside the native HUD.
                // Use the area below the slots, clear of the lower left HUD.
                x = left;
                y = top+(int)Math.Round(Height*scale)+3;
                return Math.Max(0f,Math.Min(scale*.92f,(w-x-4f)/WeaponWidth(5)));
            }
            float s = Math.Min(scale*.92f,limit/(float)WeaponWidth(5));
            y = top+(int)Math.Round((scale-s)*Height*.5f);
            return s;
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
