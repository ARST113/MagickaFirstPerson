namespace MagickaFirstPerson
{
    // One game-thread instance. Uses only integer snapshots of the five native
    // spell slots. Never writes a slot, presses a physical key or casts a spell.
    internal sealed class SpellPreset
    {
        // KeyboardBindings order is 1234QERF. Each resolved HUD nibble is
        // 1 + the index of its bit in Magicka.Elements (Ice = 9, Steam = 10).
        private static readonly int[] elements = { 2, 64, 128, 4, 16, 32, 1, 8 };
        private static readonly int[] binding = { -1, 6, 0, 3, 7, 4, 5, 1, 2 };
        private const int Earth = 1, Water = 2, Cold = 3, Fire = 4, Lightning = 5;
        private const int Arcane = 6, Life = 7, Shield = 8, Ice = 9, Steam = 10;
        private const int MaxKeys = 19;
        private readonly int[] actions = new int[MaxKeys], snapshots = new int[MaxKeys];
        private int total, step, target, required, elementsRequired;
        private bool waiting;
        private float elapsed;

        internal bool Active { get { return step < total; } }
        internal bool Awaiting { get { return waiting; } }
        internal bool Complete { get { return total > 0 && step == total; } }
        internal int Step { get { return step; } }
        internal int Total { get { return total; } }
        internal int Target { get { return target; } }
        internal int Required { get { return required; } }
        internal int ElementsRequired { get { return elementsRequired; } }
        internal int NextBinding { get { return Active ? actions[step] : -1; } }
        internal int Expected { get { return waiting ? snapshots[step] : step == 0 ? 0 : snapshots[step-1]; } }

        internal static int Element(int action)
        {
            return action < 0 || action >= 8 ? 0 : elements[action];
        }

        internal void Cancel()
        {
            total = step = target = required = elementsRequired = 0;
            waiting = false;
            elapsed = 0f;
        }

        internal static bool CanBuild(int packed) { return Plan(packed, null); }
        internal bool Start(int packedTarget) { return Start(packedTarget, 0); }
        internal bool Start(int packedTarget, int actual)
        {
            if (Active) return false;
            Cancel();
            if (actual != 0 || !Plan(packedTarget, this))
            {
                Cancel();
                return false;
            }
            target = packedTarget;
            return true;
        }

        internal int Next(int actual, float dt, bool allowed, bool manual)
        {
            return Next(actual, dt, allowed, manual, 255);
        }

        // Call once in PollActions. readyMask uses KeyboardBindings bits.
        // On a blocked cooldown wait without submitting an action to the game.
        internal int Next(int actual, float dt, bool allowed, bool manual, int readyMask)
        {
            return Next(actual,dt,allowed,manual,readyMask,false);
        }

        // A quick charge still emits at most one element per native Update.
        // CanCast and the exact post-input snapshot remain mandatory.
        internal int Next(int actual, float dt, bool allowed, bool manual, int readyMask, bool nativePace)
        {
            if (!Active) return -1;
            if (!allowed || manual || waiting || actual != Expected || !(dt >= 0f && dt <= .25f))
            {
                Cancel();
                return -1;
            }
            if (dt == 0f) return -1;
            elapsed += dt;
            int action = actions[step];
            // Space distinct inputs by 1/15 s. Repeats must clear the 125 ms cooldown.
            float gap = nativePace || step == 0 ? 0f : actions[step-1] == action ? 2f/15f : 1f/15f;
            if (elapsed + .000001f < gap) return -1;
            if ((readyMask & (1 << action)) == 0)
            {
                if (elapsed > .5f) Cancel();
                return -1;
            }
            waiting = true;
            return action;
        }

        // AfterInput, only when Awaiting. Match every slot, even after a merge
        // that leaves the count unchanged. Never repeat an unconfirmed press.
        internal bool Confirm(int actual)
        {
            if (!waiting) return false;
            if (actual != snapshots[step])
            {
                Cancel();
                return false;
            }
            waiting = false;
            ++step;
            elapsed = 0f;
            return true;
        }

        private static void Put(SpellPreset plan, int tile, int after)
        {
            if (plan == null) return;
            int action = binding[tile];
            plan.actions[plan.total] = action;
            plan.snapshots[plan.total++] = after;
            plan.required |= 1 << action;
            plan.elementsRequired |= elements[action];
        }

        // A canonical plan appends one stable slot at a time. Reject any
        // prefix with a cancellation or an unintended change to older slots.
        private static bool Appendable(int packed, int tile)
        {
            while (packed != 0)
            {
                int old = packed & 15;
                packed >>= 4;
                if ((tile == Earth && old == Lightning) || (tile == Lightning && old == Earth) ||
                    (tile == Arcane && old == Life) || (tile == Life && old == Arcane) ||
                    (tile == Shield && old == Shield) ||
                    (tile == Water && old >= Cold && old <= Lightning) ||
                    (old == Water && tile >= Cold && tile <= Lightning) ||
                    (tile == Cold && (old == Fire || old == Steam)) ||
                    (tile == Fire && (old == Cold || old == Ice))) return false;
            }
            return true;
        }

        private static bool Pair(int prefix, int first, int second)
        {
            // The first half must become a new slot. The second merges with
            // that newest slot unless an earlier opposite or reversal wins.
            if (!Appendable(prefix,first)) return false;
            for (int p = prefix; p != 0; p >>= 4)
            {
                int old = p & 15;
                if ((second == Water && old == Lightning) ||
                    (second == Cold && (old == Fire || old == Steam)) ||
                    (second == Fire && (old == Cold || old == Ice))) return false;
            }
            return true;
        }

        private static bool Exact(int packed, SpellPreset plan)
        {
            if (plan != null) plan.Cancel();
            int prefix = 0;
            for (int shift = 0; packed != 0; packed >>= 4, shift += 4)
            {
                int tile = packed & 15;
                if (tile == 0 || tile > Steam) return false;
                int after = prefix | (tile << shift);
                if (tile < Ice)
                {
                    if (!Appendable(prefix,tile)) return false;
                    Put(plan,tile,after);
                }
                else
                {
                    int first = Water, second = tile == Ice ? Cold : Fire;
                    if (!Pair(prefix,first,second))
                    {
                        first = second;
                        second = Water;
                        if (!Pair(prefix,first,second)) return false;
                    }
                    Put(plan,first,prefix | (first << shift));
                    Put(plan,second,after);
                }
                prefix = after;
            }
            return true;
        }

        private static bool Plan(int packed, SpellPreset plan)
        {
            if (packed <= 0 || packed > 0xfffff) return false;
            if (Exact(packed,plan)) return true;

            // Preserve Amalgameddon's freeze-then-thaw. In a full queue the
            // native resolver changes only the newest match. This lets several
            // Water slots coexist with Lightning without adding a sixth slot.
            int firstWater = -1, lastLiquid = -1;
            bool lightning = false, steam = false;
            for (int p = packed, shift = 0; p != 0; p >>= 4, shift += 4)
            {
                int tile = p & 15;
                if (tile == Cold || tile == Fire) return false;
                if (tile == Water && firstWater < 0) firstWater = shift;
                if (tile == Water || tile == Ice || tile == Steam) lastLiquid = shift;
                if (tile == Lightning) lightning = true;
                if (tile == Steam) steam = true;
            }
            if (!lightning || firstWater < 0) return false;

            // Multiple transformations need five occupied slots. For a four-
            // slot target append another Lightning, then remove it with Water.
            bool fill = firstWater < lastLiquid && packed < 0x10000;
            if (fill && packed < 0x1000) return false;
            int state = fill ? packed | (Lightning << 16) : packed;
            for (int i = firstWater; i <= lastLiquid; i += 4)
                if (((state >> i) & 15) == Water)
                    state = (state & ~(15 << i)) | ((steam ? Steam : Ice) << i);
            if (!Exact(state,plan)) return false;

            // Resolve left to right. To change one slot, the original game
            // must change every matching slot to its right first.
            for (int i = firstWater; i <= lastLiquid; i += 4)
            {
                int from = (state >> i) & 15, to = (packed >> i) & 15;
                if (from == to) continue;
                int trigger = from == Steam || to == Ice ? Cold : Fire;
                for (int j = lastLiquid; j >= i; j -= 4)
                {
                    if (((state >> j) & 15) != from) continue;
                    state = (state & ~(15 << j)) | (to << j);
                    Put(plan,trigger,state);
                }
            }
            if (fill) Put(plan,Water,packed);
            return true;
        }
    }
}
