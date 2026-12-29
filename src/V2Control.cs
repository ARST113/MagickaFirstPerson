using System;
using Magicka;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Spells;
using Magicka.GameLogic.Entities.Items;
using Microsoft.Xna.Framework.Input;

namespace MagickaFirstPerson
{
    // fps_v2 button router. Area is a distinct press, not a Shift side-effect.
    // A branch is chosen on button-down and kept through its release tick.
    internal sealed class V2Buttons
    {
        private const int Shift = 13, Move = 11, Cast = 8, Self = 9;
        private const int Primary = 1, Secondary = 2, Special = 4, Use = 8;
        private int previous, current;
        private bool armed, melee, area;

        internal bool Attacking { get { return melee && (current & Primary) != 0; } }
        internal bool Casting { get { return (current & (Secondary | Special)) != 0; } }
        internal bool UsePressed { get { return (current & ~previous & Use) != 0; } }

        internal bool UseFallback;

        internal bool RouteUse(bool movePressed, bool canUse)
        {
            if (!UsePressed) return movePressed;
            UseFallback = !canUse;
            return canUse;
        }

        internal void Reset()
        {
            UseFallback = false;
            previous = current = 0;
            armed = melee = area = false;
        }

        internal void Update(bool left, bool right, bool self, bool areaButton,
            bool use, bool shift, bool canInteract)
        {
            UseFallback = false;
            previous = current;
            current = 0;
            int raw = (left ? Primary : 0) | ((right || areaButton) ? Secondary : 0) |
                (self ? Special : 0) | (use ? Use : 0);
            if (!armed)
            {
                armed = raw == 0;
                return;
            }
            if (previous != 0)
            {
                current = previous & raw;
                if (current == 0 && raw != 0) armed = false;
                return;
            }
            if (raw == 0) return;
            if (use) { current = Use; return; }
            if (self) { current = Special; return; }
            if (areaButton) { current = Secondary; area = true; return; }
            if (right) { current = Secondary; area = false; return; }
            current = Primary;
            melee = shift || !canInteract;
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

    public static partial class RuntimeHooks
    {
        private static readonly V2Buttons sV2Buttons = new V2Buttons();
        private static readonly SpellPreset sV2Plan = new SpellPreset();
        // Card 5 is the last non-empty hand. The first four are the ruin combat set:
        // Shield+Arcane x4, Fire x5, Life x5 and Lightning x5.
        private static readonly int[] sV2Deck = { 0x66668, 0x44444, 0x77777, 0x55555 };
        private static int sV2DeckIndex;
        private static int sV2Last;
        private static int sV2Op;       // 0 none, 1 deck build, 2 heal, 3 armor, 4 sword charge
        private static int sV2Pending;  // 1 self cast, 2 primary (sword charge)
        private static bool sV2HealCast;
        private static float sV2Dt = 1f / 60f;
        private static bool sV2SideButtons = true;
        private static bool sV2NeedNeutral = true;
        private static Item sV2Weapon;
        private static Avatar sV2Owner;
        private static object sV2Scene;
        private static bool sV2PrevC, sV2PrevZ, sV2PrevX, sV2PrevB, sV2PrevX1, sV2PrevX2;

        private static int V2DeckTarget()
        {
            return sV2DeckIndex == 4 ? sV2Last : sV2Deck[sV2DeckIndex];
        }

        private static string V2DeckLabel()
        {
            return sV2DeckIndex == 4 ? "Карта 5 (повтор)" : "Карта " + (sV2DeckIndex + 1);
        }

        private static void CancelV2Plan()
        {
            sV2Plan.Cancel();
            sV2Op = 0;
            sV2Pending = 0;
            sV2HealCast = false;
            sV2Owner = null;
            sV2Weapon = null;
            sV2Scene = null;
        }

        private static void ResetV2()
        {
            CancelV2Plan();
            sV2Buttons.Reset();
            sV2NeedNeutral = true;
            sV2Dt = 1f / 60f;
            sV2PrevC = sV2PrevZ = sV2PrevX = sV2PrevB = sV2PrevX1 = sV2PrevX2 = false;
        }

        // A plan can outlive a change of weapon, status, room or queue.
        // Check before every element and again before a virtual button.
        private static string QuickBlock(Avatar a, Elements needed, int op)
        {
            if (!SpireView.Local() || a.PlayState == null || a.PlayState.Level == null ||
                a.PlayState.Level.Busy || a.PlayState.Level.CurrentScene == null)
                return "Наборы доступны в одиночной игре";
            if (a.IsStunned || a.IsGripped || a.IsEntangled ||
                (op != 5 && a.HasStatus(StatusEffects.Frozen))) return "Дождитесь конца действия";
            string reason = FavoriteBlock(a,needed);
            if (reason != null) return reason;
            if (op == 5 && WheelRecipe.Thaw(a) == null) return "Оттаивание прервано";
            if (op == 2 && V3Profile && a.IsSelfShielded) return ShieldTip(a);
            if (op == 4 && !V3WeaponReady(a,out reason)) return reason;
            CastType cast = op == 4 ? CastType.Weapon : op == 6 ? CastType.Force :
                op == 2 || op == 3 || op == 5 ? CastType.Self : CastType.None;
            return cast == CastType.None || WheelRecipe.MayCast(cast) ? null : "Применение пока недоступно";
        }

        private static bool QuickValid(Avatar a, SpellPreset plan, int op, Avatar owner,
            object scene, Item weapon)
        {
            string reason = QuickBlock(a,(Elements)plan.ElementsRequired,op);
            if (reason == null && Object.ReferenceEquals(owner,a) &&
                Object.ReferenceEquals(scene,a.PlayState.Level.CurrentScene) &&
                (op != 4 || Object.ReferenceEquals(weapon,a.Equipment[0].Item)) &&
                SpellQueueView.Snapshot(a.SpellQueue) == plan.Expected) return true;
            Notice(reason ?? "Набор прерван");
            return false;
        }

        private static bool V2Start(Avatar a, int target, int op, string label)
        {
            if (sV2Plan.Active || sV2Plan.Awaiting || sV2Plan.Complete) return false;
            int actual = SpellQueueView.Snapshot(a.SpellQueue);
            if (actual < 0) return false;
            if (actual > 0)
            {
                Notice("Сначала примените набранные стихии");
                return false;
            }
            if (target == 0)
            {
                Notice(op == 1 ? "Повтор пока пуст" : "Набор недоступен");
                return false;
            }
            if (!SpireView.Local() || a.PlayState == null || a.PlayState.Level == null ||
                a.PlayState.Level.Busy || a.PlayState.Level.CurrentScene == null)
            {
                Notice("Заклинания доступны в одиночной игре");
                return false;
            }
            if (!sV2Plan.Start(target, actual))
            {
                Notice("Этот набор доступен только вручную");
                return false;
            }
            string blocked = QuickBlock(a, (Elements)sV2Plan.ElementsRequired,op);
            if (blocked != null)
            {
                sV2Plan.Cancel();
                Notice(blocked);
                return false;
            }
            sV2Op = op;
            sV2Weapon = op == 4 ? a.Equipment[0].Item : null;
            sV2Owner = a;
            sV2Scene = a.PlayState.Level.CurrentScene;
            Notice(label);
            return true;
        }

        private static void AdvanceV2(Avatar a)
        {
            if (!sV2Plan.Active) return;
            int actual = SpellQueueView.Snapshot(a.SpellQueue);
            if (actual < 0) { CancelV2Plan(); return; }
            int next = sV2Plan.NextBinding;
            if (next < 0) { CancelV2Plan(); return; }
            Magicka.CoreFramework.CoreGame.ElementManager elements =
                Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance;
            int ready = elements.CanCast((Elements)SpellPreset.Element(next)) ? 1 << next : 0;
            int emit = sV2Plan.Next(actual, sV2Dt, true, false, ready, sV2Op == 4);
            if (emit >= 0) sDial.Pressed = 1 << emit;
            if (!sV2Plan.Active && !sV2Plan.Complete)
            {
                if (sV2Op == 1) Notice("Набор прерван");
                CancelV2Plan();
            }
        }

        private static void PollV2Actions(KeyboardState keys, Avatar avatar, MouseState mouse,
            ref int dx, ref int dy)
        {
            bool cNow = keys.IsKeyDown(Keys.C);
            bool zNow = keys.IsKeyDown(Keys.Z);
            bool xNow = keys.IsKeyDown(Keys.X);
            bool bNow = keys.IsKeyDown(Keys.B);
            bool x1Now = mouse.XButton1 == ButtonState.Pressed;
            bool x2Now = sV2SideButtons && mouse.XButton2 == ButtonState.Pressed;
            bool cEdge = cNow && !sV2PrevC;
            bool zEdge = zNow && !sV2PrevZ;
            bool xEdge = xNow && !sV2PrevX;
            bool buildEdge = (bNow && !sV2PrevB) || (x2Now && !sV2PrevX2);
            bool blocked = sControlHelp || keys.IsKeyDown(Keys.Escape) ||
                keys.IsKeyDown(Keys.Tab) || sGripped;
            if (blocked)
            {
                ResetV2();
                sDial.Reset();
                sDial.Pressed = 0;
                sButtonRoute = true;
                sV2PrevC = cNow; sV2PrevZ = zNow; sV2PrevX = xNow; sV2PrevB = bNow;
                sV2PrevX1 = x1Now; sV2PrevX2 = x2Now;
                dx = dy = 0;
                return;
            }

            bool shift = keys.IsKeyDown(Keys.LeftShift);
            bool left = (Swapped ? mouse.RightButton : mouse.LeftButton) == ButtonState.Pressed;
            bool right = (Swapped ? mouse.LeftButton : mouse.RightButton) == ButtonState.Pressed;
            bool middle = mouse.MiddleButton == ButtonState.Pressed;
            bool use = keys.IsKeyDown(Keys.V);
            bool fallbackArea = !sV2SideButtons && shift && right;
            bool areaInput = sV2SideButtons ? x1Now : fallbackArea;
            bool forward = sV2SideButtons ? right : (right && !shift);

            int physical = (keys.IsKeyDown(Keys.D1) ? 1 : 0) | (keys.IsKeyDown(Keys.D2) ? 2 : 0) |
                (keys.IsKeyDown(Keys.D3) ? 4 : 0) | (keys.IsKeyDown(Keys.D4) ? 8 : 0) |
                (keys.IsKeyDown(Keys.Q) ? 16 : 0) | (keys.IsKeyDown(Keys.E) ? 32 : 0) |
                (keys.IsKeyDown(Keys.R) ? 64 : 0) | (keys.IsKeyDown(Keys.F) ? 128 : 0);
            sDialTick = sDial.Poll(physical, shift, false, false, false, false, 0, 0);
            if (sV2NeedNeutral)
            {
                if (left || right || middle || use || areaInput || cNow || zNow || xNow || bNow || x2Now || physical != 0)
                {
                    sButtonRoute = true;
                    sDial.Pressed = 0;
                    return;
                }
                sV2NeedNeutral = false;
            }
            int manual = sDial.Pressed;
            bool manualCast = manual != 0 || left || forward || middle || use || areaInput || keys.IsKeyDown(Keys.G);
            if ((sV2Plan.Active || sV2Pending != 0) && (left || forward || middle || areaInput))
                sV2Buttons.Reset(); // do not discharge an unfinished recipe

            if (manualCast && (sV2Plan.Active || sV2Plan.Awaiting || sV2Plan.Complete))
                CancelV2Plan();

            bool planRunning = sV2Plan.Active || sV2Plan.Awaiting || sV2Plan.Complete;
            if (planRunning && (cEdge || zEdge || xEdge || buildEdge))
                CancelV2Plan();

            if (!sV2Plan.Active && !sV2Plan.Awaiting && !sV2Plan.Complete && !manualCast)
            {
                int actual = SpellQueueView.Snapshot(avatar.SpellQueue);
                if (zEdge) V2Start(avatar, 0x41118, 3, "Каменная броня...");
                else if (xEdge) V2Start(avatar, 0x86599, 4, "Заряд меча...");
                else if (buildEdge)
                {
                    int target = V2DeckTarget();
                    if (target == 0) Notice("Повтор пока пуст");
                    else V2Start(avatar, target, 1, V2DeckLabel() + "...");
                }
                else if (cNow && actual == 0)
                    V2Start(avatar, 0x77777, 2, "Лечение...");
            }

            if (!cNow && sV2Op == 2) CancelV2Plan();

            if ((sV2Plan.Active || sV2Pending != 0 || sV2HealCast) &&
                !QuickValid(avatar,sV2Plan,sV2Op,sV2Owner,sV2Scene,sV2Weapon)) CancelV2Plan();
            if (sV2Plan.Active && !manualCast) AdvanceV2(avatar);

            bool vSelf = middle || sV2Pending == 1 || sV2HealCast ||
                (sV2Op == 2 && cNow && sV2Plan.Complete);
            bool vPrimary = sV2Pending == 2;
            sV2Buttons.Update(left || vPrimary, forward, vSelf, areaInput, use,
                shift, false);
            sButtonRoute = true;
            sV2PrevC = cNow; sV2PrevZ = zNow; sV2PrevX = xNow; sV2PrevB = bNow;
            sV2PrevX1 = x1Now; sV2PrevX2 = x2Now;
        }

        private static void AfterV2Input(Avatar a, float dt)
        {
            sV2Dt = dt > 0f && dt <= .25f ? dt : 1f / 60f;
            bool prePending = sV2Pending != 0;
            bool preHeal = sV2HealCast;
            int actual = SpellQueueView.Snapshot(a.SpellQueue);
            if ((sV2Owner != null && !Object.ReferenceEquals(sV2Owner, a)) ||
                (sV2Scene != null && (a.PlayState == null || a.PlayState.Level == null ||
                    !Object.ReferenceEquals(sV2Scene, a.PlayState.Level.CurrentScene))))
            {
                CancelV2Plan();
                return;
            }
            if (sV2Plan.Awaiting)
            {
                if (!sV2Plan.Confirm(actual))
                {
                    if (sV2Op == 1) Notice("Набор прерван");
                    CancelV2Plan();
                    return;
                }
                if (sV2Plan.Complete)
                {
                    if (sV2Op == 1)
                    {
                        sV2Last = sV2Plan.Target;
                        sV2Plan.Cancel();
                        sV2Op = 0;
                        sV2Owner = null;
                        sV2Scene = null;
                        Notice(V2DeckLabel() + " собрана — примените стихии");
                    }
                    else if (sV2Op == 2)
                    {
                        if (Game.Instance.KeyboardState.IsKeyDown(Keys.C)) sV2HealCast = true;
                        else CancelV2Plan();
                    }
                    else if (sV2Op == 3) sV2Pending = 1;
                    else if (sV2Op == 4) sV2Pending = 2;
                    else CancelV2Plan();
                }
            }
            if (prePending)
            {
                sV2Pending = 0;
                if (sV2Op == 3 || sV2Op == 4) CancelV2Plan();
            }
            if (preHeal)
            {
                sV2HealCast = false;
                sV2Plan.Cancel();
                sV2Op = 0;
                sV2Owner = null;
                sV2Scene = null;
            }
            if (actual > 0 && !sV2Plan.Active && !sV2Plan.Awaiting && sV2Op == 0)
                sV2Last = actual;
        }
    }
}
