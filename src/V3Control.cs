using System;
using System.Collections.Generic;
using Magicka;
using Magicka.GameLogic;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.CharacterStates;
using Magicka.GameLogic.Entities.Items;
using Magicka.GameLogic.Spells;
using Microsoft.Xna.Framework.Input;

namespace MagickaFirstPerson
{
    // Magicka empties SpellQueue as soon as the cast begins. Remember the
    // intent until release so a held heal cannot turn into a ground strike.
    internal enum WheelPress { Up, Area, Self, QuickHeal }
    internal static class CastWheel
    {
        internal static WheelPress Read(WheelPress held, bool down, bool area, int queue)
        {
            if (!down) return WheelPress.Up;
            if (held != WheelPress.Up) return held;
            if (area) return WheelPress.Area;
            return queue == 0 ? WheelPress.QuickHeal : WheelPress.Self;
        }
    }

    // fps_v3: direct native element keys, a contextual recipe hint with
    // hold-Shift completion, one-key armor/heal/sword charge and N as the
    // primary attack / repeat-last key. No cards, deck, wheel selection or
    // side mouse buttons are required.
    public static partial class RuntimeHooks
    {
        private sealed class V3HintItem
        {
            internal int Type;
            internal int Packed;
            internal string Name;
            internal string Keys;
        }

        private static readonly List<V3HintItem> sV3Hints = new List<V3HintItem>();
        private static readonly V2Buttons sV3Buttons = new V2Buttons();
        private static WheelPress sV3WheelPress;
        private static bool HealingHeld()
        {
            return Game.Instance.KeyboardState.IsKeyDown(Keys.X) || sV3WheelPress == WheelPress.QuickHeal;
        }
        private static SpellPreset sV3Plan = new SpellPreset();
        private static readonly SpellPreset sV3HintProbe = new SpellPreset();
        private const int V3MaxPlan = 24;
        private static readonly int[] sV3HintActions = new int[V3MaxPlan];
        private static readonly int[] sV3HintSnaps = new int[V3MaxPlan + 1];
        private static readonly string[] sV3KeyNames = { "1", "2", "3", "4", "Q", "E", "R", "F" };
        private static string V3KeyName(int action)
        {
            return action == 7 ? V3HintKeys.FireLabel : sV3KeyNames[action];
        }
        private static readonly string[] sV3ElementNames = {
            "Вода", "Жизнь", "Щит", "Холод", "Молния", "Волшебство", "Земля", "Огонь"
        };

        private static int sV3HintSteps;
        private static string sV3HintSequence;
        private static int sV3HintTarget;
        private static int sV3HintPlanTarget = -1;
        private static int sV3HintChoice = -1;
        // 0 idle, 1 clue, 2 heal, 3 armor, 4 sword charge, 5 thaw, 6 N attack/repeat,
        // 7 J strong beam (build only; the player holds RMB), 8 area.
        private static int sV3Op, sChainConfirmations;
        // 1 self cast, 2 primary, 3 forward, 4 area. Next native tick only.
        private static int sV3Pending;
        private static bool sV3HealCast;
        private static float sV3Dt = 1f / 60f;
        private static int sV3Last;
        private static bool sV3PrevZ, sV3PrevX, sV3PrevT, sV3PrevH, sV3PrevN, sV3PrevShift, sV3PrevJ;
        private static bool sV3WheelInit;
        private static int sV3PrevWheel;
        private static bool sV3NQueued;
        private static bool sV3NForward;
        private static bool sV3NeedNeutral = true;
        private static Item sV3Weapon;
        private static float sV3NTimeout;
        private static Avatar sV3NSource;
        private static object sV3NRoom;
        private static int sV3NHand;
        private static Elements sV3HintRequired;
        private static StatusEffects sV3HintRisk;
        private static Avatar sV3Owner;
        private static object sV3Scene;
        private static Player sV3ArmorPlayer;
        private static bool sV3ArmorPaused;

        private static bool sV3FeedActive;
        private static bool sV3FeedWaiting;
        private static float sV3FeedElapsed;
        private static int sV3FeedPos;
        private static int sV3FeedExpected;
        private static int sV3FeedTarget;
        private static Avatar sV3FeedOwner;
        private static object sV3FeedScene;

        private static bool sV3HintCacheValid;
        private static ulong sV3HintUnlocked;
        private static int sV3HintLanguage = -1;
        private static object sV3HintListScene;
        private static int sV3HintAge;
        // Only a deliberate selection opens a recipe over an empty hand.
        private static float sV3Preview;
        private static string sV3Caption, sV3CaptionName;
        private static int sV3CaptionStep, sV3CaptionType, sV3CaptionTarget;
        private static bool sV3CaptionSwap;

        // Render-thread snapshot of the caption shown above the real queue.
        internal static volatile string V3Hint;

        private static int V3PackCombo(Elements[] combo)
        {
            if (combo == null || combo.Length < 1 || combo.Length > 5) return 0;
            int[] bits = new int[combo.Length];
            for (int i = 0; i < combo.Length; ++i) bits[i] = (int)combo[i];
            // Ice (9) and Steam (10) are valid queue slots: unlocked Magicks
            // whose native combo contains them must not disappear from hints.
            return V3HintKeys.Pack(bits);
        }

        private static void CancelV3Feed()
        {
            sV3FeedActive = false;
            sV3FeedWaiting = false;
            sV3FeedElapsed = 0f;
            sV3FeedPos = 0;
            sV3FeedExpected = 0;
            sV3FeedTarget = 0;
            sV3FeedOwner = null;
            sV3FeedScene = null;
        }

        private static void CancelV3Plan()
        {
            if (sChainFlight) sChainPress.Stop();
            sChainFlight = false;
            sV3Plan.Cancel();
            sV3Op = 0;
            sV3Pending = 0;
            sV3HealCast = false;
            sV3Weapon = null;
            sV3Owner = null;
            sV3Scene = null;
            sV3ArmorPlayer = null;
            sV3ArmorPaused = false;
        }

        private static void ResetV3()
        {
            ResetChain();
            sV3WheelPress = WheelPress.Up;
            CancelV3Feed();
            CancelV3Plan();
            sV3NSource = null;
            sV3NRoom = null;
            sV3Dt = 1f / 60f;
            sV3PrevZ = sV3PrevX = sV3PrevT = sV3PrevH = sV3PrevN = sV3PrevShift = sV3PrevJ = false;
            sV3WheelInit = false;
            sV3PrevWheel = 0;
            sV3NQueued = false;
            sV3NForward = false;
            sV3NeedNeutral = true;
            sV3HintCacheValid = false;
            sV3Preview = 0f;
            V3Hint = null;
            sV3Buttons.Reset();
        }

        private static bool BuildV3HintPlan(int packed)
        {
            sV3HintPlanTarget = -1;
            sV3HintSteps = 0;
            sV3HintTarget = 0;
            sV3HintActions[0] = 0;
            sV3HintSnaps[0] = 0;
            if (packed == 0) return false;
            sV3HintProbe.Cancel();
            if (!sV3HintProbe.Start(packed, 0)) return false;
            int actual = 0;
            int steps = 0;
            while (sV3HintProbe.Active && steps < V3MaxPlan - 1)
            {
                int emit = -1;
                for (int tries = 0; tries < 4 && emit < 0; ++tries)
                    emit = sV3HintProbe.Next(actual, .25f, true, false, 255);
                if (emit < 0)
                {
                    sV3HintProbe.Cancel();
                    return false;
                }
                actual = sV3HintProbe.Expected;
                if (!sV3HintProbe.Confirm(actual))
                {
                    sV3HintProbe.Cancel();
                    return false;
                }
                if (steps >= sV3HintActions.Length) { sV3HintProbe.Cancel(); return false; }
                sV3HintActions[steps] = emit;
                ++steps;
                sV3HintSnaps[steps] = actual;
            }
            sV3HintRequired = (Elements)sV3HintProbe.ElementsRequired;
            bool complete = sV3HintProbe.Complete;
            sV3HintProbe.Cancel();
            if (!complete || steps == 0) return false;
            string[] keys = new string[steps];
            for (int i = 0; i < steps; ++i) keys[i] = V3KeyName(sV3HintActions[i]);
            sV3HintSequence = String.Join(" ", keys);
            sV3HintSteps = steps;
            sV3HintTarget = packed;
            sV3HintPlanTarget = packed;
            return true;
        }

        private static int V3CurrentHintIndex()
        {
            for (int i = 0; i < sV3Hints.Count; ++i)
                if (sV3Hints[i].Type == sV3HintChoice) return i;
            return -1;
        }

        private static void UpdateV3HintList(Avatar a)
        {
            if (!LocalRecipes(a))
            {
                sV3Hints.Clear();
                sV3HintCacheValid = false;
                sV3HintChoice = -1;
                sV3HintPlanTarget = -1;
                sV3HintSteps = 0;
                sV3HintTarget = 0;
                return;
            }
            Player player = a.Player;
            object scene = a.PlayState.Level == null ? null : a.PlayState.Level.CurrentScene;
            ulong unlocked = player.UnlockedMagicks;
            StatusEffects risk = a.CurrentStatusEffect & (StatusEffects.Wet | StatusEffects.Greased);
            int language = (int)Magicka.Localization.LanguageManager.Instance.CurrentLanguage;
            if (sV3HintCacheValid && risk == sV3HintRisk && sV3HintAge > 0 && unlocked == sV3HintUnlocked &&
                language == sV3HintLanguage && Object.ReferenceEquals(scene, sV3HintListScene))
            {
                --sV3HintAge;
            }
            else
            {
                sV3Hints.Clear();
                // Four proven combat sets are available from the first room,
                // before any Magick is unlocked. They also teach the recipes
                // that the one-key commands Z/X/T build. Negative ids never
                // collide with MagickType values.
                AddV3BaseHint(a, -1, 0x655aa, "Сильный луч");
                AddV3BaseHint(a, -2, 0x86599, "Заряд меча");
                AddV3BaseHint(a, -3, 0x41118, "Каменная броня");
                AddV3BaseHint(a, -4, 0x77777, "Лечение");
                for (int t = 1; t < (int)MagickType.NrOfMagicks; ++t)
                {
                    try
                    {
                        MagickType choice = (MagickType)t;
                        if ((player.UnlockedMagicks & (1UL << t)) == 0) continue;
                        if (!SpellManager.Instance.IsMagickAllowed(player, a.PlayState.GameType, choice)) continue;
                        Elements[] combo = SpellManager.Instance.GetMagickCombo(choice);
                        if (combo == null || combo.Length < 1 || combo.Length > 5) continue;
                        Elements required;
                        string keys = WheelRecipe.KeysFor(combo, out required);
                        if (String.IsNullOrEmpty(keys)) continue;
                        if (!WheelRecipe.MayPrepare(a, required) || !WheelRecipe.MayCast(CastType.Magick) ||
                            UnsafeElements(a,required) != null) continue;
                        int packed = V3PackCombo(combo);
                        if (packed == 0 || !SpellPreset.CanBuild(packed)) continue;
                        bool duplicate = false;
                        for (int j = 0; j < sV3Hints.Count; ++j)
                            if (sV3Hints[j].Packed == packed) { duplicate = true; break; }
                        if (duplicate) continue;
                        string name = Magicka.Localization.LanguageManager.Instance.GetString(
                            Magicka.GameLogic.Spells.Magick.NAME_LOCALIZATION[t]);
                        if (String.IsNullOrEmpty(name)) continue;
                        if (Magicka.Localization.LanguageManager.Instance.CurrentLanguage ==
                            Magicka.Localization.Language.rus)
                            name = RussianMagickName(name);
                        V3HintItem item = new V3HintItem();
                        item.Type = t;
                        item.Packed = packed;
                        item.Name = name;
                        item.Keys = keys;
                        sV3Hints.Add(item);
                    }
                    catch (Exception) { }
                }
                sV3HintRisk = risk;
                sV3HintUnlocked = unlocked;
                sV3HintLanguage = language;
                sV3HintListScene = scene;
                sV3HintCacheValid = true;
                // Magick unlocks, the tutorial gate and the active scene change
                // rarely. Refresh often enough to notice them, not every frame.
                sV3HintAge = 15;
            }
            if (sV3Hints.Count == 0)
            {
                sV3HintChoice = -1;
                sV3HintPlanTarget = -1;
                sV3HintSteps = 0;
                sV3HintTarget = 0;
                return;
            }
            int index = V3CurrentHintIndex();
            if (index < 0)
            {
                index = 0;
                sV3HintChoice = sV3Hints[0].Type;
            }
            if (sV3HintPlanTarget != sV3Hints[index].Packed)
            {
                if (sV3FeedActive) CancelV3Feed();
                if (!BuildV3HintPlan(sV3Hints[index].Packed))
                {
                    sV3HintSteps = 0;
                    sV3HintTarget = 0;
                }
            }
        }

        private static void CycleV3Hint(int direction)
        {
            if (sV3Hints.Count == 0) return;
            int index = V3CurrentHintIndex();
            if (index < 0) index = 0;
            int count = sV3Hints.Count;
            index = (index + (direction < 0 ? -1 : 1) + count) % count;
            sV3HintChoice = sV3Hints[index].Type;
            CancelV3Feed();
            if (!BuildV3HintPlan(sV3Hints[index].Packed))
            {
                sV3HintSteps = 0;
                sV3HintTarget = 0;
            }
            Notice(null); // the selected recipe itself is the immediate feedback
            sV3Preview = 4.5f;
            UpdateV3HintText(sAvatar);
        }

        private static V3HintItem CurrentV3Hint()
        {
            int index = V3CurrentHintIndex();
            return index < 0 || sV3HintSteps == 0 ? null : sV3Hints[index];
        }

        private static int V3HintTargetPacked()
        {
            return sV3HintSteps > 0 ? sV3HintTarget : 0;
        }

        private static void AddV3BaseHint(Avatar a, int type, int packed, string name)
        {
            if (packed == 0 || !SpellPreset.CanBuild(packed)) return;
            string keys = V3HintKeys.ForPacked(packed);
            if (String.IsNullOrEmpty(keys)) return;
            // Same tutorial/polymorph gate as a Magick hint. Without it H could
            // offer a set the player cannot prepare, and Shift would spend a
            // prefix before the native guard refused the rest.
            int required = V3HintKeys.Required(packed);
            if (required == 0 || !WheelRecipe.MayPrepare(a, (Elements)required) ||
                UnsafeElements(a,(Elements)required) != null) return;
            for (int j = 0; j < sV3Hints.Count; ++j)
                if (sV3Hints[j].Packed == packed) return;
            V3HintItem item = new V3HintItem();
            item.Type = type;
            item.Packed = packed;
            item.Name = name;
            item.Keys = keys;
            sV3Hints.Add(item);
        }

        private static int V3HintStepForActual(int actual)
        {
            for (int i = 0; i <= sV3HintSteps && i <= V3MaxPlan; ++i)
                if (sV3HintSnaps[i] == actual) return i;
            return -1;
        }

        private static string ShieldTip(Avatar a)
        {
            return a.IsSolidSelfShielded ? "Снять броню и щит   3, СКМ   затем ещё раз   3, СКМ" :
                "Сначала снимите щит   3, затем СКМ";
        }

        private static bool V3CanThaw(Avatar a)
        {
            // Share the preflight used by QuickValid before the actual self cast.
            try { return QuickBlock(a,Elements.Fire,5) == null; }
            catch (Exception) { return false; }
        }

        private static void UpdateV3HintText(Avatar a)
        {
            if (!V3Profile || a == null || a.Player == null || a.Player.IsNetworkGamer)
            {
                V3Hint = null;
                return;
            }
            if (a.HasStatus(StatusEffects.Frozen))
            {
                V3Hint = !V3CanThaw(a) ? "Заморозка   ·   Дождитесь оттаивания" :
                    a.SpellQueue.Count == 0 || sV3Op == 5 ?
                    "Оттаять   Удерживайте X   ·   Возможен урон" :
                    "Оттаять   СКМ   ·   Возможен урон";
                return;
            }
            if ((a.IsSelfShielded || a.IsSolidSelfShielded) &&
                HealingHeld())
            {
                V3Hint = ShieldTip(a);
                return;
            }
            if (sV3ArmorPaused)
            {
                V3Hint = V3ArmorHit(a) ? "Броня прервана   ·   После удара нажмите Z" :
                    "Z   ·   Продолжить набор брони";
                return;
            }
            if (sChainFlight)
            {
                V3Hint = null;
                return;
            }
            if (sV3Op == 4)
            {
                V3Hint = "Заряд меча   " + sV3Plan.Step + " / " + sV3Plan.Total;
                return;
            }
            // Quick actions own their notices. Never put a recipe over them.
            V3Hint = sV3Op >= 2 ? null : V3RecipeCaption(a, SpellQueueView.Snapshot(a.SpellQueue),
                sV3Preview > 0f || sV3FeedActive);
        }

        private static string V3RecipeCaption(Avatar a, int actual, bool preview)
        {
            if (actual < 0 || (actual == 0 && !preview)) return null;
            V3HintItem hint = CurrentV3Hint();
            if (hint == null) return null;
            int step = V3HintStepForActual(actual);
            // Recognise a manually completed recipe without changing the H
            // selection or the plan used by Shift. Other free-form casts stay quiet.
            if (actual != 0 && actual != hint.Packed && !preview)
            {
                for (int i = 0; i < sV3Hints.Count; ++i)
                    if (sV3Hints[i].Packed == actual) { hint = sV3Hints[i]; break; }
            }
            if (actual == hint.Packed)
            {
                string why;
                if (hint.Type == -2 && !V3WeaponReady(a, out why)) return why;
                if (hint.Type == -4 && (a.IsSelfShielded || a.IsSolidSelfShielded))
                    return "Щит мешает лечению здоровья";
                step = V3MaxPlan;
            }
            else if (step < 0 && !preview) return null;
            // The hint list is rebuilt periodically. Cache by value, not object
            // identity. The render thread only receives the final immutable string.
            if (sV3Caption != null && sV3CaptionStep == step && sV3CaptionType == hint.Type &&
                sV3CaptionTarget == hint.Packed && sV3CaptionName == hint.Name && sV3CaptionSwap == Swapped)
                return sV3Caption;

            string text;
            if (step < 0)
                text = hint.Name + "   ·   Сначала освободите очередь";
            else if (step == 0)
                text = hint.Name + "   ·   Удерживайте левый Shift";
            else if (step == V3MaxPlan)
            {
                string apply = hint.Type > 0 ? "G — применить магику" :
                    hint.Type == -1 ? (Swapped ? "Удерживайте ЛКМ" : "Удерживайте ПКМ") :
                    hint.Type == -2 ? (Swapped ? "ПКМ — зарядить оружие" : "ЛКМ — зарядить оружие") :
                    hint.Type == -4 ? "Держите СКМ" : "СКМ — на себя";
                text = hint.Name + "   ·   " + apply;
            }
            else
            {
                int action = sV3HintActions[step];
                text = hint.Name + "   ·   " + V3KeyName(action) + " (" + sV3ElementNames[action] +
                    ")   ·   Осталось " + (sV3HintSteps - step) + "   ·   Shift — добрать";
            }
            // Hold the entire formula on screen after Shift is released.
            // For an independently completed manual spell, never borrow
            // the keystrokes of a different recipe selected with H.
            string sequence = hint.Packed == sV3HintPlanTarget ? sV3HintSequence :
                V3HintKeys.ForPacked(hint.Packed);
            if (!String.IsNullOrEmpty(sequence) && step >= 0)
                text += "\n" + sequence + "    ·    " + V3HintKeys.Ingredients(hint.Packed);
            sV3CaptionStep = step;
            sV3CaptionType = hint.Type;
            sV3CaptionTarget = hint.Packed;
            sV3CaptionName = hint.Name;
            sV3CaptionSwap = Swapped;
            return sV3Caption = text;
        }

        private static void StartV3Feed(Avatar a, int step)
        {
            if (step < 0 || step >= sV3HintSteps || sV3HintSteps <= 0) return;
            sV3FeedActive = true;
            sV3FeedWaiting = false;
            sV3FeedElapsed = 0f;
            sV3FeedPos = step;
            sV3FeedExpected = sV3HintSnaps[step];
            sV3FeedTarget = sV3HintTarget;
            sV3FeedOwner = a;
            sV3FeedScene = a.PlayState == null || a.PlayState.Level == null ? null : a.PlayState.Level.CurrentScene;
        }

        private static void AdvanceV3Feed(Avatar a, int actual)
        {
            if (!sV3FeedActive || sV3FeedWaiting) return;
            string reason = QuickBlock(a,sV3HintRequired,0);
            if (reason != null || (sV3HintChoice > 0 && !WheelRecipe.MayCast(CastType.Magick)))
            {
                Notice(reason ?? "Магика пока недоступна");
                CancelV3Feed();
                return;
            }
            if (sV3FeedPos < 0 || sV3FeedPos >= sV3HintSteps || sV3FeedTarget != sV3HintTarget)
            {
                CancelV3Feed();
                return;
            }
            if (actual != sV3HintSnaps[sV3FeedPos] || SpellQueueView.Snapshot(a.SpellQueue) != actual)
            {
                CancelV3Feed();
                return;
            }
            int action = sV3HintActions[sV3FeedPos];
            sV3FeedElapsed += sV3Dt;
            float gap = sV3FeedPos == 0 || sV3HintActions[sV3FeedPos - 1] == action
                ? 2f / 15f : 1f / 15f;
            if (sV3FeedElapsed + .000001f < gap) return;
            Magicka.CoreFramework.CoreGame.ElementManager elements =
                Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance;
            if (!elements.CanCast((Elements)SpellPreset.Element(action)))
            {
                if (sV3FeedElapsed > .5f) CancelV3Feed();
                return;
            }
            sDial.Pressed = 1 << action;
            ++sV3FeedPos;
            sV3FeedExpected = sV3HintSnaps[sV3FeedPos];
            sV3FeedWaiting = true;
            sV3FeedElapsed = 0f;
        }

        private static bool V3Start(Avatar a, int target, int op, string label)
        {
            if (sV3Plan.Active || sV3Plan.Awaiting || sV3Plan.Complete) return false;
            int actual = SpellQueueView.Snapshot(a.SpellQueue);
            if (actual < 0) return false;
            if (actual > 0)
            {
                Notice("Сначала примените набранные стихии");
                return false;
            }
            if (target == 0)
            {
                Notice("Набор недоступен");
                return false;
            }
            if (!LocalRecipes(a) || a.PlayState.Level == null ||
                a.PlayState.Level.Busy || a.PlayState.Level.CurrentScene == null)
            {
                Notice("Быстрый набор пока недоступен");
                return false;
            }
            if (!sV3Plan.Start(target, actual))
            {
                Notice("Этот набор доступен только вручную");
                return false;
            }
            string blocked = QuickBlock(a, (Elements)sV3Plan.ElementsRequired,op);
            if (blocked != null)
            {
                sV3Plan.Cancel();
                Notice(blocked);
                return false;
            }
            sV3Op = op;
            sV3Weapon = op == 4 ? a.Equipment[0].Item : null;
            sV3Owner = a;
            sV3ArmorPlayer = op == 3 ? a.Player : null;
            sV3Scene = a.PlayState.Level.CurrentScene;
            Notice(op == 4 ? null : label);
            return true;
        }

        private static bool V3CanStartNow(Avatar a)
        {
            return QuickBlock(a, Elements.None, 6) == null;
        }

        private static bool V3WeaponReady(Avatar a, out string reason)
        {
            reason = null;
            Attachment[] gear = a == null ? null : a.Equipment;
            Attachment hand = gear != null && gear.Length > 0 ? gear[0] : null;
            Item weapon = hand == null ? null : hand.Item;
            if (weapon == null || weapon.Type == -1652141975) // weapon_unarmed
            {
                reason = "В руке нет оружия — заряд невозможен";
                return false;
            }
            if (weapon.IsCoolingdown)
            {
                reason = "Оружие ещё не готово";
                return false;
            }
            if (weapon.SpellCharged)
            {
                reason = "Оружие уже заряжено — сначала выпустите заряд";
                return false;
            }
            return true;
        }

        private static bool V3ArmorHit(Avatar a)
        {
            return a.CurrentState is HitState || a.CurrentState is KnockDownState;
        }

        // Keep only the original, confirmed Z plan. No inference from a
        // matching hand, no queued Z and no virtual button during recoil.
        private static void PollV3Armor(Avatar a, bool other, ref bool zEdge)
        {
            if (sV3Op != 3 || sChainFlight) return;
            if (sV3ArmorPlayer == null || !Object.ReferenceEquals(sV3ArmorPlayer, a.Player) ||
                !Object.ReferenceEquals(sV3Owner, a) || !Object.ReferenceEquals(a.Player.Avatar, a))
            {
                zEdge = false;
                CancelV3Plan();
                return;
            }
            bool hit = V3ArmorHit(a);
            if (!hit && !sV3ArmorPaused) return;
            bool resume = zEdge && !hit;
            zEdge = false; // a press during the hit cannot fire on recovery
            Elements needed = (Elements)sV3Plan.ElementsRequired;
            if (other || sV3Plan.Step == 0 || sV3Plan.Awaiting ||
                SpellQueueView.Snapshot(a.SpellQueue) != sV3Plan.Expected ||
                !LocalRecipes(a) ||
                a.PlayState == null || a.PlayState.Level == null || a.PlayState.Level.Busy ||
                !Object.ReferenceEquals(sV3Scene, a.PlayState.Level.CurrentScene) ||
                a.IsInAEvent || a.IsFocused || a.IsGripped || a.IsEntangled || a.IsStunned ||
                a.HasStatus(StatusEffects.Frozen) || a.Player.InputQueue.Count != 0 ||
                a.Attacking || a.IsBlocking || a.CurrentSpell != null || a.CastType != CastType.None ||
                (!hit && !(a.CurrentState is IdleState || a.CurrentState is MoveState)) ||
                !WheelRecipe.MayPrepare(a,needed) || !WheelRecipe.MayCast(CastType.Self) ||
                UnsafeElements(a,needed) != null)
            {
                CancelV3Plan();
                return;
            }
            if (!sV3ArmorPaused) Notice(null);
            sV3ArmorPaused = !resume;
            // A blow can also arrive between the last confirmed element
            // and C. QuickValid checks the full queue again before the cast.
            sV3Pending = resume && sV3Plan.Complete ? 1 : 0;
            if (resume) Notice("Каменная броня...");
        }

        private static void AdvanceV3(Avatar a)
        {
            if (!sV3Plan.Active) return;
            int actual = SpellQueueView.Snapshot(a.SpellQueue);
            if (actual < 0) { CancelV3Plan(); sV3NQueued = false; sV3NForward = false; return; }
            int next = sV3Plan.NextBinding;
            if (next < 0) { CancelV3Plan(); sV3NQueued = false; sV3NForward = false; return; }
            Magicka.CoreFramework.CoreGame.ElementManager elements =
                Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance;
            int ready = elements.CanCast((Elements)SpellPreset.Element(next)) ? 1 << next : 0;
            int emit = sV3Plan.Next(actual, sV3Dt, true, false, ready, sV3Op == 4 || sChainFlight);
            if (emit >= 0) sDial.Pressed = 1 << emit;
            if (!sV3Plan.Active && !sV3Plan.Complete)
            {
                if (sV3Op == 2 || sV3Op == 3 || sV3Op == 4 || sV3Op == 5 ||
                    sV3Op == 6 || sV3Op == 7 || sV3Op == SpellChain.Area)
                    Notice("Набор прерван");
                sV3NQueued = false;
                sV3NForward = false;
                CancelV3Plan();
            }
        }

        private static void PollV3Actions(KeyboardState keys, Avatar avatar, MouseState mouse,
            ref int dx, ref int dy)
        {
            bool xNow = keys.IsKeyDown(Keys.X);
            bool zNow = keys.IsKeyDown(Keys.Z);
            bool tNow = keys.IsKeyDown(Keys.T);
            bool hNow = keys.IsKeyDown(Keys.H);
            bool nNow = keys.IsKeyDown(Keys.N);
            bool jNow = keys.IsKeyDown(Keys.J);
            bool shiftNow = keys.IsKeyDown(Keys.LeftShift);
            bool xEdge = xNow && !sV3PrevX;
            bool zEdge = zNow && !sV3PrevZ;
            bool tEdge = tNow && !sV3PrevT;
            bool hEdge = hNow && !sV3PrevH;
            bool nEdge = nNow && !sV3PrevN;
            bool jEdge = jNow && !sV3PrevJ;
            bool shiftEdge = shiftNow && !sV3PrevShift;
            bool blocked = sControlHelp || keys.IsKeyDown(Keys.Escape) ||
                keys.IsKeyDown(Keys.Tab) || sGripped;

            if (blocked)
            {
                ResetV3();
                sDial.Reset();
                sDial.Pressed = 0;
                sButtonRoute = true;
                sV3PrevX = xNow; sV3PrevZ = zNow; sV3PrevT = tNow; sV3PrevH = hNow;
                sV3PrevN = nNow; sV3PrevShift = shiftNow; sV3PrevJ = jNow;
                sV3PrevWheel = mouse.ScrollWheelValue;
                sV3WheelInit = true;
                dx = dy = 0;
                return;
            }

            bool left = (Swapped ? mouse.RightButton : mouse.LeftButton) == ButtonState.Pressed;
            bool right = (Swapped ? mouse.LeftButton : mouse.RightButton) == ButtonState.Pressed;
            bool middle = mouse.MiddleButton == ButtonState.Pressed;
            bool selfKey = keys.IsKeyDown(Keys.C);
            bool use = keys.IsKeyDown(InteractionKey);

            if (sV3NeedNeutral)
            {
                if (left || right || middle || selfKey || use || xNow || zNow || tNow || nNow ||
                    hNow || jNow || shiftNow || keys.IsKeyDown(Keys.F2) ||
                    (ChainEnabled && (keys.IsKeyDown(Keys.Q) || keys.IsKeyDown(Keys.E) || keys.IsKeyDown(Keys.R))))
                {
                    sV3FeedPos = 0;
                    sV3Buttons.Reset();
                    sDialTick = false;
                    sDial.Pressed = 0;
                    sButtonRoute = true;
                    sV3PrevX = xNow; sV3PrevZ = zNow; sV3PrevT = tNow; sV3PrevH = hNow;
                    sV3PrevN = nNow; sV3PrevShift = shiftNow; sV3PrevJ = jNow;
                    sV3PrevWheel = mouse.ScrollWheelValue;
                    sV3WheelInit = true;
                    return;
                }
                sV3NeedNeutral = false;
            }

            int physical = (keys.IsKeyDown(Keys.D1) ? 1 : 0) | (keys.IsKeyDown(Keys.D2) ? 2 : 0) |
                (keys.IsKeyDown(Keys.D3) ? 4 : 0) | (keys.IsKeyDown(Keys.D4) ? 8 : 0) |
                (keys.IsKeyDown(Keys.Q) ? 16 : 0) | (keys.IsKeyDown(Keys.E) ? 32 : 0) |
                (keys.IsKeyDown(Keys.R) ? 64 : 0) | (keys.IsKeyDown(V3FireKey) ? 128 : 0);
            sDialTick = sDial.Poll(physical, false, false, false, false, false, 0, 0);
            PollChain(avatar, keys, use || selfKey || keys.IsKeyDown(Keys.G) || xNow || zNow || tNow ||
                hNow || nNow || jNow || shiftNow || (sV3WheelInit && mouse.ScrollWheelValue != sV3PrevWheel),
                ref left, ref right, ref middle);

            sV3WheelPress = CastWheel.Read(sV3WheelPress, middle,
                keys.IsKeyDown(Keys.LeftAlt) || keys.IsKeyDown(Keys.RightAlt),
                middle && sV3WheelPress == WheelPress.Up ? SpellQueueView.Snapshot(avatar.SpellQueue) : 0);
            middle = sV3WheelPress == WheelPress.Area;
            selfKey |= sV3WheelPress == WheelPress.Self;
            if (sV3WheelPress == WheelPress.QuickHeal && !avatar.HasStatus(StatusEffects.Frozen))
            {
                xNow = true;
                xEdge = !sV3PrevX;
            }

            // Thaw() checks the active route before allowing X in this same tick.
            sButtonRoute = true;
            int manual = sDial.Pressed;
            bool anyManual = manual != 0 || left || right || middle || selfKey || use || keys.IsKeyDown(Keys.G);
            // Cancel before the active-plan click guard. A parked Z must
            // never consume a manual click, element, shortcut or hint change.
            PollV3Armor(avatar, anyManual || physical != 0 || xNow || tNow || hNow || nNow ||
                jNow || shiftNow || (sV3WheelInit && mouse.ScrollWheelValue != sV3PrevWheel), ref zEdge);
            if (anyManual) nEdge = false;
            if ((sV3Plan.Active || sV3Pending != 0) && (left || right || middle || selfKey))
                sV3Buttons.Reset(); // rearm after release, never cast a partial charge
            if (nEdge && sV3Op != 6 && (sV3Plan.Active || sV3Pending != 0 || sV3FeedActive))
            {
                CancelV3Plan();
                CancelV3Feed();
                nEdge = false;
                Notice("Набор прерван");
            }

            bool wheelEdge = false;
            int wheelDir = 0;
            if (sV3WheelInit)
            {
                int delta = mouse.ScrollWheelValue - sV3PrevWheel;
                if (delta != 0)
                {
                    wheelEdge = true;
                    wheelDir = delta > 0 ? -1 : 1;
                }
            }
            else sV3WheelInit = true;
            sV3PrevWheel = mouse.ScrollWheelValue;

            int actual = SpellQueueView.Snapshot(avatar.SpellQueue);
            if (actual < 0) actual = 0;
            if ((sV3Owner != null && !Object.ReferenceEquals(sV3Owner, avatar)) ||
                (sV3Scene != null && (avatar.PlayState == null || avatar.PlayState.Level == null ||
                    !Object.ReferenceEquals(sV3Scene, avatar.PlayState.Level.CurrentScene))))
            {
                sV3NQueued = false;
                sV3NForward = false;
                CancelV3Plan();
            }
            if ((sV3FeedOwner != null && !Object.ReferenceEquals(sV3FeedOwner, avatar)) ||
                (sV3FeedScene != null && (avatar.PlayState == null || avatar.PlayState.Level == null ||
                    !Object.ReferenceEquals(sV3FeedScene, avatar.PlayState.Level.CurrentScene))))
                CancelV3Feed();

            if (sV3Preview > 0f) sV3Preview -= sV3Dt;
            if (left || right || middle || selfKey || use || keys.IsKeyDown(Keys.G) ||
                xNow || zNow || tNow || jNow || nNow) sV3Preview = 0f;
            else if (shiftEdge) sV3Preview = 4.5f;

            int hintBefore = sV3HintPlanTarget;
            UpdateV3HintList(avatar);

            if (actual > 0 && sV3Op == 0 && !sV3FeedActive &&
                !sV3Plan.Active && !sV3Plan.Awaiting && !sV3Plan.Complete)
                sV3Last = actual;

            if ((hEdge || wheelEdge) && sV3Op < 2)
            {
                if (sV3FeedActive) CancelV3Feed();
                CycleV3Hint(hEdge && !wheelEdge ? 1 : wheelDir);
            }
            else if (sV3HintPlanTarget != hintBefore && sV3FeedActive)
            {
                CancelV3Feed();
            }

            // A short recovery buffer is local to this avatar, scene and hand.
            // Never cast a different queue after an interruption.
            object room = avatar.PlayState == null || avatar.PlayState.Level == null
                ? null : avatar.PlayState.Level.CurrentScene;
            if (nEdge)
            {
                sV3NTimeout = 1f;
                sV3NSource = avatar;
                sV3NRoom = room;
                sV3NHand = actual;
            }
            else if ((sV3NForward || sV3NQueued) &&
                ((sV3NTimeout -= sV3Dt) <= 0f || !Object.ReferenceEquals(sV3NSource,avatar) ||
                !Object.ReferenceEquals(sV3NRoom,room) || (sV3NForward && actual != sV3NHand)))
                sV3NForward = sV3NQueued = false;

            bool repeatActive = sV3Op == 6;
            bool nForwardNow = false;
            if (nEdge)
            {
                if (repeatActive)
                {
                    // One new N press during an attack buffers exactly one more attack.
                    sV3NForward = false;
                    sV3NQueued = true;
                }
                else
                {
                    if (sV3FeedActive) CancelV3Feed();
                    if (sV3Op >= 2) CancelV3Plan();
                    sV3NQueued = false;
                    sV3NForward = false;
                    if (avatar.HasStatus(StatusEffects.Frozen))
                    {
                        Notice("Дождитесь оттаивания");
                    }
                    else if (actual > 0)
                    {
                        // Buffer the forward cast until recovery ends; one
                        // press still produces one cast and never repeats.
                        sV3NForward = true;
                    }
                    else
                    {
                        int target = sV3Last != 0 ? sV3Last : V3HintTargetPacked();
                        if (target == 0) Notice("Повтор пока пуст — выберите подсказку H");
                        else sV3NQueued = true;
                    }
                }
            }
            else if (repeatActive && (anyManual || xEdge || zEdge || tEdge || jEdge))
            {
                sV3NQueued = false;
                sV3NForward = false;
                CancelV3Plan();
                repeatActive = false;
            }

            if (!repeatActive)
            {
                bool macroEdge = xEdge || zEdge || tEdge || jEdge;
                if (sV3Op >= 2 && (anyManual || macroEdge))
                {
                    sV3NQueued = false;
                    sV3NForward = false;
                    CancelV3Plan();
                }
                if (sV3FeedActive && (anyManual || macroEdge)) CancelV3Feed();
            }

            if (!nEdge && (anyManual || xEdge || zEdge || tEdge || jEdge || hEdge ||
                wheelEdge || shiftEdge || avatar.HasStatus(StatusEffects.Frozen) || sGripped))
            {
                sV3NQueued = false;
                sV3NForward = false;
                if (sV3FeedActive) CancelV3Feed();
            }

            // A queued repeat builds from an empty queue. If the queue became
            // non-empty (or vanished) before it could start, drop the buffer.
            if (sV3NQueued && sV3Op == 0 && actual != 0) sV3NQueued = false;
            if (sV3NForward && sV3Op == 0 && actual == 0) sV3NForward = false;

            if (sV3NForward && sV3Op == 0 && !anyManual &&
                !sV3Plan.Active && !sV3Plan.Awaiting && !sV3Plan.Complete &&
                !sV3FeedActive && actual > 0 && V3CanStartNow(avatar))
            {
                sV3NForward = false;
                nForwardNow = true;
            }

            if (sV3NQueued && sV3Op == 0 && !anyManual &&
                !sV3Plan.Active && !sV3Plan.Awaiting && !sV3Plan.Complete &&
                !sV3FeedActive && actual == 0 && V3CanStartNow(avatar))
            {
                int target = sV3Last != 0 ? sV3Last : V3HintTargetPacked();
                if (target == 0) sV3NQueued = false;
                else
                {
                    sV3NQueued = false;
                    if (V3Start(avatar, target, 6, "Атака / повтор..."))
                        repeatActive = true;
                }
            }

            bool planBusy = sV3Plan.Active || sV3Plan.Awaiting || sV3Plan.Complete;
            if (!planBusy && sV3Op == 0 && !sV3FeedActive && !anyManual && !nEdge &&
                !nForwardNow)
            {
                if (xNow)
                {
                    if (avatar.HasStatus(StatusEffects.Frozen))
                    {
                        if (xEdge)
                        {
                            if (!V3CanThaw(avatar)) Notice("Оттаивание огнём недоступно");
                            else if (avatar.SpellQueue.Count != 0) Notice("Оттаять   СКМ   ·   Возможен урон");
                            else V3Start(avatar, 0x4, 5, "Оттаивание...");
                        }
                    }
                    else if (!V3HintKeys.HealAllowed(avatar.IsSelfShielded,
                        avatar.IsSolidSelfShielded))
                    {
                        if (xEdge) Notice(ShieldTip(avatar));
                    }
                    else
                    {
                        // Held X starts healing as soon as the queue and recovery
                        // allow it, then keeps the native self cast alive.
                        V3Start(avatar, 0x77777, 2, "Лечение...");
                    }
                }
                else if (zEdge)
                {
                    V3Start(avatar, 0x41118, 3, "Каменная броня...");
                }
                else if (tEdge)
                {
                    string why;
                    if (!V3WeaponReady(avatar, out why)) Notice(why);
                    else V3Start(avatar, 0x86599, 4, "Заряд меча...");
                }
                else if (jEdge)
                {
                    // Direct strong beam: only builds the native queue. The
                    // player then holds RMB to channel it, as in J -> RMB.
                    V3Start(avatar, 0x655aa, 7, "Сильный луч...");
                }
            }

            if (!sV3FeedActive && sV3Op == 0 &&
                !sV3Plan.Active && !sV3Plan.Awaiting && !sV3Plan.Complete &&
                shiftEdge && !anyManual && !nEdge && !nForwardNow)
            {
                int step = V3HintStepForActual(actual);
                if (step >= 0 && step < sV3HintSteps) StartV3Feed(avatar, step);
            }

            if (!xNow && (sV3Op == 2 || sV3Op == 5)) CancelV3Plan();
            if (!sV3ArmorPaused && (sV3Plan.Active || sV3Pending != 0 || sV3HealCast) &&
                !QuickValid(avatar,sV3Plan,sV3Op,sV3Owner,sV3Scene,sV3Weapon))
            {
                sV3NQueued = sV3NForward = false;
                CancelV3Plan();
            }
            if (!sV3ArmorPaused && sV3Op >= 2 && sV3Op <= SpellChain.Area && sV3Plan.Active &&
                !anyManual && !nForwardNow && !sV3FeedActive)
                AdvanceV3(avatar);

            if (sV3FeedActive)
            {
                if (!shiftNow || anyManual || nEdge || sGripped)
                    CancelV3Feed();
                else
                    AdvanceV3Feed(avatar, actual);
            }

            bool vSelf = sV3Pending == 1 || sV3HealCast || sChainPress.Held == SpellChain.Self ||
                (sV3Op == 2 && xNow && sV3Plan.Complete);
            bool vPrimary = sV3Pending == 2;
            bool vForward = sV3Pending == 3 || nForwardNow || sChainPress.Held == SpellChain.Forward;
            middle |= sV3Pending == 4;
            sV3Buttons.Update(left || vPrimary, right || vForward, selfKey || vSelf,
                middle, use, false, false);
            sButtonRoute = true;
            sV3PrevX = xNow; sV3PrevZ = zNow; sV3PrevT = tNow; sV3PrevH = hNow;
            sV3PrevN = nNow; sV3PrevShift = shiftNow; sV3PrevJ = jNow;
            UpdateV3HintText(avatar);
        }

        private static void AfterV3Input(Avatar a, float dt)
        {
            sV3Dt = dt > 0f && dt <= .25f ? dt : 1f / 60f;
            bool prePending = sV3Pending != 0;
            bool preHeal = sV3HealCast;
            int actual = SpellQueueView.Snapshot(a.SpellQueue);
            if (actual < 0) actual = 0;

            if (sV3FeedActive)
            {
                if ((sV3FeedOwner != null && !Object.ReferenceEquals(sV3FeedOwner, a)) ||
                    (sV3FeedScene != null && (a.PlayState == null || a.PlayState.Level == null ||
                        !Object.ReferenceEquals(sV3FeedScene, a.PlayState.Level.CurrentScene))))
                {
                    CancelV3Feed();
                }
                else if (sV3FeedWaiting)
                {
                    if (actual == sV3FeedExpected)
                    {
                        sV3FeedWaiting = false;
                        if (sV3FeedPos >= sV3HintSteps)
                        {
                            sV3Last = sV3FeedTarget;
                            CancelV3Feed();
                            Notice(null); // show the exact ready key immediately
                        }
                    }
                    else CancelV3Feed();
                }
            }

            if ((sV3ArmorPaused && actual != sV3Plan.Expected) ||
                (sV3Op == 3 && !Object.ReferenceEquals(sV3ArmorPlayer, a.Player)) ||
                (sV3Owner != null && !Object.ReferenceEquals(sV3Owner, a)) ||
                (sV3Scene != null && (a.PlayState == null || a.PlayState.Level == null ||
                    !Object.ReferenceEquals(sV3Scene, a.PlayState.Level.CurrentScene))))
            {
                sV3NQueued = false;
                sV3NForward = false;
                CancelV3Plan();
            }

            if (sV3Plan.Awaiting)
            {
                if (!sV3Plan.Confirm(actual))
                {
                    sV3NQueued = false;
                    sV3NForward = false;
                    CancelV3Plan();
                }
                else if (sV3Plan.Complete)
                {
                    if (sChainFlight && sInputDiagnostics && sChainConfirmations++ < 96)
                        LogSpellProfileDiagnostic("chain confirmed=" + actual.ToString("X") +
                            " route=" + sV3Op + " keys=" + sV3Plan.Total);
                    if (sV3Op == 2)
                    {
                        if (HealingHeld()) sV3HealCast = true;
                        else CancelV3Plan();
                    }
                    else if (sV3Op == 3) sV3Pending = 1;
                    else if (sV3Op == 4)
                    {
                        string why;
                        if (!V3WeaponReady(a, out why))
                        {
                            Notice(why);
                            sV3NQueued = false;
                            sV3NForward = false;
                            CancelV3Plan();
                        }
                        else sV3Pending = 2;
                    }
                    else if (sV3Op == 5) sV3Pending = 1;
                    else if (sV3Op == 6) { sV3Last = actual; sV3Pending = 3; }
                    else if (sV3Op == SpellChain.Area) sV3Pending = 4;
                    else if (sV3Op == 7)
                    {
                        // Build only: the queue stays ready for the player's
                        // own RMB hold. Never issue a virtual cast.
                        Notice(null); // the ready cue lasts exactly as long as the queue
                        CancelV3Plan();
                    }
                    else CancelV3Plan();
                }
            }

            if (prePending)
            {
                sV3Pending = 0;
                int finishedOp = sV3Op;
                if (finishedOp == 3 || finishedOp == 4 || finishedOp == 5 || finishedOp == 6 ||
                    finishedOp == SpellChain.Area)
                {
                    if (sChainFlight)
                    {
                        sChainPress.Finish(finishedOp);
                        sChainFlight = false;
                    }
                    // For op 6 keep a queued N press alive until the cast
                    // recovery ends. PollV3Actions starts the next attack when
                    // FavoriteBlock allows it; this is the "spam N" buffer.
                    if (finishedOp != 6) { sV3NQueued = false; sV3NForward = false; }
                    Notice(null);
                    CancelV3Plan();
                }
            }

            if (preHeal)
            {
                sV3HealCast = false;
                if (!(sV3Op == 2 && HealingHeld() && sV3Plan.Complete))
                {
                    if (sV3Op == 2) CancelV3Plan();
                }
            }

            if (actual > 0 && sV3Op == 0 && !sV3FeedActive &&
                !sV3Plan.Active && !sV3Plan.Awaiting && !sV3Plan.Complete)
                sV3Last = actual;

            UpdateV3HintText(a);
        }
    }
}
