using System;

namespace MagickaFirstPerson
{
    // Pure fps_v3 hint helpers. No game runtime, input or XNA dependency, so
    // the offline QA harness can compile them with SpellPreset directly.
    internal static class V3HintKeys
    {
        // Indexed by snapshot nibble (1 + index in Magicka.Elements):
        // 1 Earth, 2 Water, 3 Cold, 4 Fire, 5 Lightning, 6 Arcane, 7 Life,
        // 8 Shield. The keys themselves follow the native 1234QERF order.
        // The setting is read once before the temporary bindings and HUD are built.
        internal static bool InteractOnF = true;
        internal static string FireLabel { get { return InteractOnF ? "B" : "F"; } }
        private static readonly string[] Names =
            { "", "R", "1", "4", "F", "Q", "E", "2", "3" };
        private static readonly string[] Resolved =
            { "", "Земля", "Вода", "Холод", "Огонь", "Молния", "Волшебство", "Жизнь", "Щит", "Лёд", "Пар" };

        // Describe the *result* in native slot order, independently of the
        // keystrokes that formed it. Only adjacent repeats can be grouped.
        internal static string Ingredients(int packed)
        {
            if (packed <= 0 || packed > 0xfffff) return null;
            string result = "";
            while (packed != 0)
            {
                int slot = packed & 15;
                if (slot == 0 || slot >= Resolved.Length) return null;
                int count = 0;
                do { packed >>= 4; ++count; } while ((packed & 15) == slot);
                if (result.Length > 0) result += "  +  ";
                result += Resolved[slot];
                if (count > 1) result += " ×" + count;
            }
            return result;
        }

        // Pack the native element bit masks of one combo into the HUD snapshot
        // nibbles used by SpellPreset. Nibble = 1 + index of the element bit;
        // Ice (256 -> 9) and Steam (512 -> 10) are valid final slots and are
        // what the native queue stores after Water+Cold / Water+Fire merges.
        internal static int Pack(int[] elementBits)
        {
            if (elementBits == null || elementBits.Length < 1 || elementBits.Length > 5) return 0;
            int packed = 0;
            for (int i = 0; i < elementBits.Length; ++i)
            {
                int bits = elementBits[i];
                if (bits <= 0 || (bits & (bits - 1)) != 0 || bits > 512) return 0;
                int value = 1;
                int t = bits;
                while ((t >>= 1) != 0) ++value;
                if (value < 1 || value > 10) return 0;
                packed |= value << (4 * i);
            }
            return packed;
        }

        // Human-readable keys for a queue snapshot, bottom slot first. Composite
        // Ice/Steam are shown as the two native keys that create them.
        internal static string ForPacked(int packed)
        {
            if (packed <= 0 || packed > 0xfffff) return null;
            string keys = "";
            int p = packed;
            for (int slot = 0; slot < 5 && p != 0; ++slot)
            {
                int tile = p & 15;
                p >>= 4;
                if (tile == 0) return null;
                string part;
                if (tile == 4) part = FireLabel;
                else if (tile <= 8) part = Names[tile];
                else if (tile == 9) part = "1 4";
                else if (tile == 10) part = "1 " + FireLabel;
                else return null;
                keys += (keys.Length > 0 ? " " : "") + part;
            }
            return keys.Length > 0 ? keys : null;
        }

        // Element bit mask (Magicka.Elements values) needed to prepare a
        // snapshot. Ice contributes Water|Cold and Steam Water|Fire, matching
        // what the tutorial gate and wet/greased checks expect.
        internal static int Required(int packed)
        {
            if (packed <= 0 || packed > 0xfffff) return 0;
            int required = 0;
            int p = packed;
            for (int slot = 0; slot < 5 && p != 0; ++slot)
            {
                int tile = p & 15;
                p >>= 4;
                if (tile >= 1 && tile <= 8) required |= 1 << (tile - 1);
                else if (tile == 9) required |= 2 | 4;   // Water + Cold (Ice)
                else if (tile == 10) required |= 2 | 8;  // Water + Fire (Steam)
                else return 0;
            }
            return required;
        }

        // Native Life applied while any self shield is active heals the shield,
        // not HP. Stone armor is a solid self shield, so it must block the heal
        // command as well; the player removes the shield with 3, then C.
        internal static bool HealAllowed(bool selfShielded, bool solidSelfShielded)
        {
            return !selfShielded && !solidSelfShielded;
        }
    }
}
