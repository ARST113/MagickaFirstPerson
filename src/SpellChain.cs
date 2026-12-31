namespace MagickaFirstPerson
{
    // One immutable selection per node. The game thread publishes just the node
    // number, so captions, the preview and the cast all use the same recipe.
    internal static class SpellChain
    {
        internal const int Self = 3, Weapon = 4, Forward = 6, Area = 8;
        internal const int Left = 1, Right = 2, Middle = 4;
        internal const int KeysMask = 16 | 32 | 64;
        internal sealed class Choice
        {
            internal readonly string Name;
            internal readonly int Target, Route;
            internal Choice(string name, int slots, int route)
            {
                Name = name;
                Target = slots;
                Route = route;
            }
        }

        // Breadth first, Q/E/R in every row. Packed slots are read low nibble
        // first, just like SpellQueueView. A variant replaces the preview only.
        private static readonly Choice[] book = {
            new Choice("", 0, 0),
            new Choice("Атака", 0, 0), new Choice("Защита", 0, 0), new Choice("Помощь", 0, 0),
            new Choice("Огненный шар", 0x41, Forward), new Choice("Луч", 0x6a, Forward),
            new Choice("Чары оружия", 0x899, Weapon),
            new Choice("Каменная броня", 0x18, Self), new Choice("Щит", 0x8, Self),
            new Choice("Ледяная броня", 0x98, Self),
            new Choice("Лечение", 0x77, Self), new Choice("Лечебный луч", 0x7, Forward),
            new Choice("Струя воды", 0x22, Forward),

            new Choice("Больше огня", 0x44441, Forward), new Choice("Взрыв", 0x66441, Forward),
            new Choice("Тяжёлый шар", 0x41111, Forward),
            new Choice("Грозовой луч", 0x655aa, Forward), new Choice("Жгучий луч", 0x644aa, Forward),
            new Choice("Луч пара", 0x6aaaa, Forward),
            new Choice("QRQRASE", 0x86599, Weapon), new Choice("Огненные чары", 0x86644, Weapon),
            new Choice("Ледяные чары", 0x86999, Weapon),

            new Choice("С огнём", 0x41118, Self), new Choice("Укрепить", 0x11118, Self),
            new Choice("С холодом", 0x31118, Self),
            new Choice("От огня", 0x44448, Self), new Choice("От холода", 0x33338, Self),
            new Choice("От молний", 0x55558, Self),
            new Choice("Толстый лёд", 0x99998, Self), new Choice("С холодом", 0x33998, Self),
            new Choice("С молнией", 0x55998, Self),

            new Choice("Полная сила", 0x77777, Self), new Choice("Три жизни", 0x777, Self),
            new Choice("Четыре жизни", 0x7777, Self),
            new Choice("Полная сила", 0x77777, Forward), new Choice("Три жизни", 0x777, Forward),
            new Choice("Четыре жизни", 0x7777, Forward),
            new Choice("Сильная струя", 0x22222, Forward), new Choice("Водяной шар", 0x22221, Forward),
            new Choice("Волна воды", 0x22222, Area)
        };

        internal static Choice At(int node) { return book[node]; }
        internal static int Next(int node, int column) { return node * 3 + 1 + column; }
        internal static int Parent(int node) { return node == 0 ? 0 : (node - 1) / 3; }
        internal static bool Final(int node) { return node >= 13; }
        internal static string Path(int node)
        {
            if (node == 0) return "";
            return (node <= 3 ? "" : Path(Parent(node)) + "  ›  ") + "QER"[(node-1)%3];
        }
        internal static int Step(int node, int pressed)
        {
            int edge = pressed & KeysMask;
            int column = edge == 16 ? 0 : edge == 32 ? 1 : edge == 64 ? 2 : -1;
            return column < 0 || Final(node) ? node : Next(node, column);
        }
        internal static int Route(int node, int mouse, bool alt)
        {
            if (node < 4 || (mouse & Right) != 0) return 0;
            if ((mouse & Middle) != 0) return alt ? Area : Self;
            return (mouse & Left) != 0 ? At(node).Route : 0;
        }
        internal static string Verb(int route)
        {
            return route == Weapon ? "зарядить" : route == Self ? "на себя" :
                route == Area ? "по площади" : "вперёд";
        }
    }

    // A click belongs to its original branch until the physical button is up.
    // Releasing early still issues a single tap once the game confirms all slots.
    internal sealed class ChainPress
    {
        private int consumed, trigger, sustain;
        internal int Held { get { return sustain; } }
        internal int Consume(int buttons)
        {
            consumed &= buttons;
            if ((buttons & trigger) == 0) trigger = sustain = 0;
            return buttons & ~consumed;
        }
        internal void Take(int buttons)
        {
            consumed |= buttons;
            trigger = (buttons & SpellChain.Middle) != 0 ? SpellChain.Middle : buttons & SpellChain.Left;
            sustain = 0;
        }
        internal void Finish(int route)
        {
            if (trigger != 0 && (route == SpellChain.Self || route == SpellChain.Forward))
                sustain = route;
        }
        internal void Stop() { sustain = trigger = 0; }
        internal void Reset() { consumed = 0; Stop(); }
    }
}
