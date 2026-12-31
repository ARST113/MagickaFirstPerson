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

        // The game clears the actual list at CombineSpell. Only a live cast
        // owned by this avatar can substitute its last committed selection.
        internal static int VisibleQueue(int live, int committed, bool holding)
        {
            if (live > 0) return live;
            return live == 0 && holding && committed > 0 ? committed : 0;
        }

        // The sword marks a second, independent list. Keep the hilt and the
        // first gem fixed while the enchanted item gains or loses elements.
        internal static int WeaponWidth(int count) { return 68+48*count; }
        internal static float WeaponLayout(int w, int h, bool footer, bool pickup, out int x, out int y)
        {
            int left, top;
            float scale = Layout(w,h,footer,pickup,out left,out top);
            int gap = Math.Max(5,(int)Math.Round(18*scale));
            x = left+(int)Math.Round(Width*scale)+gap;
            int limit = w-x-gap;
            float s = Math.Max(0f,Math.Min(scale*.92f,limit/(float)WeaponWidth(5)));
            y = top+(int)Math.Round((scale-s)*Height*.5f);
            return s;
        }

        // Normally flush with the bottom safe margin. Compact a little while
        // the recipe wheel footer is visible. A native pickup banner occupies
        // the bottom row for two seconds, so temporarily use the gap above it.
        internal static float Layout(int w, int h, bool footer, bool pickup, out int x, out int y)
        {
            float s = Math.Min(w / 1120f, h / 750f);
            int margin = Math.Max(6,(int)Math.Round(h*.016f));
            int bottom = pickup ? (int)Math.Ceiling(h*.817f) : h-margin;
            if (footer && !pickup) s = Math.Min(s,h/1100f);
            // The fixed-pixel native keyboard ends at x=265. Scale equally
            // about screen centre instead of moving a narrow row to the right.
            if (w>=600) s = Math.Min(s,(w-544f)/Width);
            else bottom = Math.Min(bottom,h-160);
            int width = (int)Math.Round(Width*s);
            x = (w-width)/2;
            y = bottom-(int)Math.Round(Height*s);
            return s;
        }
    }
}
