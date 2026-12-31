namespace MagickaFirstPerson
{
    // Native KeyboardMouseController multiplexes weapon/use and area/force
    // through one Shift branch. Decide the branch at button-down. Never turn
    // a charged cast into a different spell by changing a modifier midway.
    internal sealed class FpsButtons
    {
        private const int Shift = 13, Move = 11, Cast = 8, Self = 9;
        private const int Primary = 1, Secondary = 2, Special = 4, Use = 8;
        private int previous, current;
        private bool armed, melee, area;

        internal bool Attacking { get { return melee && (current & Primary) != 0; } }
        internal bool Casting { get { return (current & (Secondary | Special)) != 0; } }
        internal bool UsePressed { get { return (current & ~previous & Use) != 0; } }

        // A Use press reaches this branch only after the native picker has
        // evaluated proximity for this exact tick. Never latch native Move.
        internal bool UseFallback;
        internal bool RouteUse(bool movePressed, bool canUse)
        {
            if (!UsePressed) return movePressed;
            UseFallback = !canUse;
            return canUse;
        }

        internal bool TryMeleePress()
        {
            if ((current & ~previous & Primary) == 0) return false;
            melee = true;
            return true;
        }

        internal void Reset()
        {
            UseFallback = false;
            previous = current = 0;
            armed = melee = area = false;
        }

        internal void Update(bool left, bool right, bool self, bool use, bool shift, bool canInteract)
        {
            UseFallback = false;
            previous = current;
            current = 0;
            int raw = (left ? Primary : 0) | (right ? Secondary : 0) |
                (self ? Special : 0) | (use ? Use : 0);
            if (!armed)
            {
                armed = raw == 0;
                return;
            }
            if (previous != 0)
            {
                current = previous & raw;
                // Keep the old branch for its release tick. A second held
                // button must be pressed again, never replay it as a new cast.
                if (current == 0 && raw != 0) armed = false;
                return;
            }
            if (raw == 0) return;
            current = use ? Use : self ? Special : right ? Secondary : Primary;
            melee = current == Primary && (shift || !canInteract);
            area = current == Secondary && shift;
        }

        internal bool Query(bool native, int action, int edge)
        {
            if (action == Shift)
            {
                if ((current & Use) != 0) return false;
                if (((current | previous) & Primary) != 0) return melee;
                if (((current | previous) & Secondary) != 0) return area;
                return native;
            }
            int button = action == Move ? Primary : action == Cast ? Secondary :
                action == Self ? Special : 0;
            if (button == 0) return native;
            int bits = edge == 1 ? current & ~previous :
                edge == 2 ? previous & ~current : current;
            return (bits & button) != 0;
        }
    }
}
