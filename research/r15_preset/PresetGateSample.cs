// Optional adapter example. SpellPreset.cs itself has no game dependencies.
// Call only from the game thread after the same-player, same-scene, offline,
// focus, menu, tutorial, binding and native locomotion gates in RuntimeHooks.
using Magicka;
using Magicka.CoreFramework.CoreGame;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.CharacterStates;
using Magicka.GameLogic.Entities.Items;
using Magicka.GameLogic.Spells;

namespace MagickaFirstPerson
{
    internal static class PresetGateSample
    {
        internal static bool Allowed(Avatar a, SpellPreset preset, out int readyMask)
        {
            readyMask = 0;
            if (a == null || !preset.Active || a.Dead || a.IsFocused || a.IsInAEvent ||
                a.IsGripped || a.IsEntangled || a.IsBlocking || a.Attacking ||
                a.CastType != CastType.None || a.CurrentSpell != null ||
                (!(a.CurrentState is IdleState) && !(a.CurrentState is MoveState)) ||
                a.Player == null || !a.Player.Playing || a.Player.IsNetworkGamer ||
                !object.ReferenceEquals(a.Player.Avatar,a) ||
                a.Player.InputQueue == null || a.Player.InputQueue.Count != 0 ||
                a.HasStatus(StatusEffects.Frozen)) return false;

            Elements needed = (Elements)preset.ElementsRequired;
            if ((needed & Elements.Lightning) != 0 && a.HasStatus(StatusEffects.Wet) &&
                !a.HasPassiveAbility(Item.PassiveAbilities.WetLightning)) return false;
            if ((needed & Elements.Fire) != 0 && a.HasStatus(StatusEffects.Greased)) return false;

            ElementManager elements = Magicka.Misc.Singleton<ElementManager>.Instance;
            if (elements == null) return false;
            for (int action=0; action<8; ++action)
            {
                if ((preset.Required & (1 << action)) == 0) continue;
                Elements bit = (Elements)SpellPreset.Element(action);
                MagickaElement element = elements.GetElement(bit);
                if (element == null || !element.Enabled) return false;
                if (elements.CanCast(bit)) readyMask |= 1 << action;
            }
            return true;
        }
    }
}
