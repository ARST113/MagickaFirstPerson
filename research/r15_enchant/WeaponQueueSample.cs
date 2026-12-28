// Read-only usage example for SpellQueueView. No cached Item or mutable slots.
using System;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.Items;
using Magicka.GameLogic.Spells;

namespace MagickaFirstPerson
{
    internal static class WeaponQueueSample
    {
        // Positive = packed SpellSlots. 0 = empty. -1 = suppress this frame.
        internal static int Read(Avatar avatar)
        {
            if (avatar == null || avatar.Dead) return 0;
            Attachment[] gear = avatar.Equipment;
            if (gear == null || gear.Length == 0 || gear[0] == null) return 0;
            Attachment hand = gear[0];
            Item item = hand.Item;
            if (item == null) return 0;
            Magicka.StaticList<Spell> slots = item.SpellList;
            if (slots == null) return 0;
            int n = slots.Count, packed = 0;
            if (n == 0) return 0;
            if (n < 0 || n > 5) return -1;
            try
            {
                for (int i = 0; i < n; ++i)
                {
                    packed = SpellSlots.Append(packed, i, (int)slots[i].Element);
                    if (packed < 0) return -1;
                }
                if (slots.Count != n) return -1;
                for (int i = 0; i < n; ++i)
                    if ((int)slots[i].Element != (1 << SpellSlots.Tile(packed, i))) return -1;
                if (slots.Count != n || !Object.ReferenceEquals(avatar.Equipment,gear) ||
                    !Object.ReferenceEquals(gear[0],hand) || !Object.ReferenceEquals(hand.Item,item) ||
                    !Object.ReferenceEquals(item.SpellList,slots)) return -1;
                return packed;
            }
            catch (IndexOutOfRangeException) { return -1; }
            catch (ArgumentOutOfRangeException) { return -1; }
        }
    }
}
