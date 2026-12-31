using System;
using Magicka;
using Magicka.GameLogic;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Spells;
using Microsoft.Xna.Framework.Input;

namespace MagickaFirstPerson
{
    public static partial class RuntimeHooks
    {
        private static readonly ChainPress sChainPress = new ChainPress();
        private static volatile bool sChainEnabled;
        private static volatile int sChainNode;
        private static bool sChainToggle, sChainFlight;
        private static int sChainButtons;
        private static Avatar sChainOwner;
        private static object sChainRoom;
        private static bool sChainIntroduced;
        private static volatile int sChainUntil;
        internal static bool ChainEnabled { get { return V3Profile && sChainEnabled && sCombatHud; } }
        internal static int ChainNode
        {
            get
            {
                if (!ChainEnabled) return 0;
                int node = sChainNode, end = sChainUntil;
                return node == 0 && end != 0 && unchecked(end - Environment.TickCount) > 0 ? -1 : node;
            }
        }

        private static void CloseChain()
        {
            sChainNode = 0;
            sChainOwner = null;
            sChainRoom = null;
        }

        private static void ResetChain()
        {
            CloseChain();
            sChainPress.Reset();
            sChainToggle = sChainFlight = false;
            sChainButtons = sChainUntil = 0;
        }

        // F2 changes only the local v3 input route for this process. No change
        // to the keyboard map, Steam settings, game time or remote players.
        private static void PollChain(Avatar a, KeyboardState keys, bool shortcut,
            ref bool left, ref bool right, ref bool middle)
        {
            bool toggle = keys.IsKeyDown(Keys.F2);
            int raw = (left ? SpellChain.Left : 0) | (right ? SpellChain.Right : 0) |
                (middle ? SpellChain.Middle : 0);
            int edge = raw & ~sChainButtons;
            sChainButtons = raw;
            int available = sChainPress.Consume(raw);
            left = (available & SpellChain.Left) != 0;
            right = (available & SpellChain.Right) != 0;
            middle = (available & SpellChain.Middle) != 0;

            if (toggle && !sChainToggle)
            {
                if (!sCombatHud) Notice("Для цепочек включите combat_hud");
                else if (raw != 0 || sV3Op != 0 || sV3FeedActive || sDial.Pressed != 0)
                    Notice("F2   ·   Сначала закончите действие");
                else
                {
                    CloseChain();
                    sChainEnabled = !sChainEnabled;
                    sChainIntroduced = false;
                    sChainUntil = 0;
                    sV3NForward = sV3NQueued = false;
                    Notice(sChainEnabled ? null :
                        "Прямой набор   ·   Q Молния    E Волшебство    R Земля    ·    F2 Цепочки");
                }
            }
            sChainToggle = toggle;
            if (!ChainEnabled) return;
            object room = a.PlayState == null || a.PlayState.Level == null ? null : a.PlayState.Level.CurrentScene;
            bool alt = keys.IsKeyDown(Keys.LeftAlt) || keys.IsKeyDown(Keys.RightAlt);
            int picked = sDial.Pressed & SpellChain.KeysMask;
            // Direct input wins with Alt, any other element, or an existing hand.
            // A running recipe owns its slots until confirmed or interrupted.
            if (shortcut || (sDial.Pressed & ~SpellChain.KeysMask) != 0 || (alt && picked != 0) ||
                room == null || !LocalRecipes(a) || a.PlayState.Level.Busy || a.IsStunned ||
                a.IsGripped || a.IsEntangled || a.HasStatus(StatusEffects.Frozen) ||
                sV3FeedActive || sV3Op != 0 || a.SpellQueue.Count != 0 ||
                (sChainNode != 0 && (!Object.ReferenceEquals(a,sChainOwner) ||
                    !Object.ReferenceEquals(room,sChainRoom))))
            {
                CloseChain();
                sChainUntil = 0;
                if (shortcut) sChainPress.Stop();
                return;
            }

            // A short, non-modal legend only on entry. Ordinary mouse actions
            // remain live until the first Q/E/R choice.
            if (!sChainIntroduced)
            {
                sChainIntroduced = true;
                sChainUntil = unchecked(Environment.TickCount + 4000);
            }
            if (raw != 0 || picked != 0) sChainUntil = 0;
            if (picked != 0 && (raw == 0 || edge != 0) && sChainPress.Held == 0)
            {
                sDial.Pressed &= ~SpellChain.KeysMask;
                int next = SpellChain.Step(sChainNode, picked);
                if (next != 0)
                {
                    sV3NForward = sV3NQueued = false;
                    sV3Preview = 0f;
                    Notice(null);
                    sChainOwner = a;
                    sChainRoom = room;
                    sChainNode = next;
                }
            }
            if (sChainNode == 0 || edge == 0) return;

            // Consume the entire physical press, including a rejected selection.
            // No fallback swing, empty heal or right-click leaks from this point.
            sChainPress.Take(raw);
            left = right = middle = false;
            int node = sChainNode;
            int route = SpellChain.Route(node, raw, alt);
            CloseChain();
            if (route == 0) return;
            SpellChain.Choice pick = SpellChain.At(node);
            if (route == SpellChain.Self && (V3HintKeys.Required(pick.Target) & (int)Elements.Life) != 0 &&
                !V3HintKeys.HealAllowed(a.IsSelfShielded, a.IsSolidSelfShielded))
            {
                Notice(ShieldTip(a));
                return;
            }
            sChainFlight = V3Start(a, pick.Target, route, pick.Name + "   ·   " + SpellChain.Verb(route));
        }
    }
}
