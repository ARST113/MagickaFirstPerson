using System;
using Magicka;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.CharacterStates;
using Magicka.GameLogic.Entities.Items;
using Magicka.GameLogic.Spells;
using Microsoft.Xna.Framework.Input;

namespace MagickaFirstPerson
{
    public static partial class RuntimeHooks
    {
        private static readonly FavoriteKeys sFavorites = new FavoriteKeys();
        private static readonly SpellPreset sPlan = new SpellPreset();
        private static readonly FavoriteBook sBook = new FavoriteBook(AppDomain.CurrentDomain.BaseDirectory);
        private static bool sBuilding;
        private static float sPreviousStep = 1f/60f;
        private static object sPlanScene, sPlanOwner;
        private static volatile string sNotice;
        private static volatile int sNoticeAt;
        private static int sSlot;
        private static float sRecoveryWait;
        internal static int FavoriteMenu { get { return LayeredSpells ? sFavorites.View : 0; } }
        internal static int[] FavoriteList { get { return sBook.Slots; } }
        internal static string FavoriteNotice
        {
            get
            {
                return (LayeredSpells || V2Profile || V3Profile) && unchecked((uint)(Environment.TickCount-sNoticeAt))<1650u
                    ? sNotice : null;
            }
        }

        private static void Notice(string text)
        {
            sNoticeAt=Environment.TickCount;
            sNotice=text;
        }

        private static void EndFavorite(string text)
        {
            sPlan.Cancel();
            sRecoveryWait=0f;
            sPlanScene=sPlanOwner=null;
            Notice(text);
        }

        private static void ResetFavorites()
        {
            sFavorites.Reset();
            sBuilding=false;
            EndFavorite(null);
        }

        private static bool PollFavorites(KeyboardState keys, bool trigger, bool shift, bool blocked,
            bool cancel, bool nonempty, int dx, int dy)
        {
            int raw=(keys.IsKeyDown(Keys.T)?1:0) | (keys.IsKeyDown(Keys.Y)?2:0) |
                (keys.IsKeyDown(Keys.H)?4:0) | (keys.IsKeyDown(Keys.J)?8:0) |
                (keys.IsKeyDown(Keys.B)?16:0) | (keys.IsKeyDown(Keys.N)?32:0) | (trigger?64:0);
            return sFavorites.Poll(raw,shift,blocked,cancel,nonempty,dx,dy);
        }

        private static string FavoriteBlock(Avatar a, Elements needed)
        {
            if (!(a.CurrentState is IdleState || a.CurrentState is MoveState) ||
                a.IsInAEvent || a.IsFocused || a.Dead || a.Player==null || a.Player.IsNetworkGamer ||
                a.IsBlocking || a.Attacking || !a.Player.Playing || !Object.ReferenceEquals(a.Player.Avatar,a) ||
                a.Player.InputQueue.Count!=0 || a.CurrentSpell!=null || a.CastType!=CastType.None)
                return "Дождитесь конца действия";
            if (!WheelRecipe.MayPrepare(a,needed)) return "Эти стихии пока недоступны";
            return UnsafeElements(a,needed);
        }

        private static string UnsafeElements(Avatar a, Elements needed)
        {
            if ((needed & Elements.Lightning)!=0 && a.HasStatus(StatusEffects.Wet) &&
                !a.HasPassiveAbility(Item.PassiveAbilities.WetLightning)) return "Молния опасна, пока вы мокрые";
            if ((needed & Elements.Fire)!=0 && a.HasStatus(StatusEffects.Greased))
                return "Огонь опасен, пока вы в масле";
            return null;
        }

        private static void PrepareFavorite(Avatar a, bool manual, bool cast)
        {
            int slot=sFavorites.Request;
            if (!sPlan.Active && slot<0) return;
            try
            {
                if (manual) { EndFavorite(null); return; }
                if (!SpireView.Local() || a.PlayState==null || a.PlayState.Level==null ||
                    a.PlayState.Level.Busy || a.PlayState.Level.CurrentScene==null)
                { EndFavorite("Наборы доступны в одиночной игре"); return; }
                object scene=a.PlayState.Level.CurrentScene;
                int actual=SpellQueueView.Snapshot(a.SpellQueue);
                if (!sPlan.Active)
                {
                    if (cast || actual<0) return;
                    string letter=FavoriteKeys.Names[slot].ToString();
                    if (sFavorites.Store)
                    {
                        if (!SpellPreset.CanBuild(actual)) Notice("Этот набор можно собрать только вручную");
                        else Notice(sBook.Record(slot,actual) ? letter+"    Набор сохранён" : "Не удалось записать набор");
                        return;
                    }
                    int target=slot==4 ? sBook.Last : sBook.Slots[slot];
                    if (target==0) { Notice("Сначала наберите первое заклинание"); return; }
                    if (actual>0) { Notice("Сначала примените набранные стихии"); return; }
                    if (!sPlan.Start(target,actual)) { Notice("Этот набор доступен только вручную"); return; }
                    sSlot=slot;
                    sPlanOwner=a;
                    sPlanScene=scene;
                    Notice(letter+"    Набор стихий…");
                }
                if (!Object.ReferenceEquals(a,sPlanOwner) || !Object.ReferenceEquals(scene,sPlanScene))
                { EndFavorite(null); return; }
                // A tap just after releasing an area, self or directed spell
                // can land in the recovery of the previous animation. Hold
                // the selection briefly. Never retain or issue a cast.
                if (sPlan.Step==0 && actual==0 && a.CurrentState is CastState &&
                    !a.IsBlocking && !a.Attacking && (a.CastType==CastType.None ||
                    a.CastType==CastType.Area || a.CastType==CastType.Self || a.CastType==CastType.Force))
                {
                    if (cast || !(sPreviousStep>0f) || (sRecoveryWait+=sPreviousStep)>.30f)
                    { EndFavorite("Дождитесь конца действия"); return; }
                    return;
                }
                string blocked=FavoriteBlock(a,(Elements)sPlan.ElementsRequired);
                if (blocked!=null) { EndFavorite(blocked); return; }
                // Native cooldowns and confirmation still apply during Time Warp.
                sBuilding=true;
                int next=sPlan.NextBinding;
                Magicka.CoreFramework.CoreGame.ElementManager elements =
                    Magicka.Misc.Singleton<Magicka.CoreFramework.CoreGame.ElementManager>.Instance;
                int ready=elements.CanCast((Elements)SpellPreset.Element(next)) ? 1<<next : 0;
                int emit=sPlan.Next(actual,sPreviousStep,true,false,ready);
                if (emit>=0) sDial.Pressed=1<<emit;
                if (!sPlan.Active) EndFavorite("Набор прерван");
            }
            catch (Exception e) { EndFavorite("Набор недоступен"); LogError(e); }
        }

        private static void ConfirmFavorite(Avatar a, float dt)
        {
            sPreviousStep=dt;
            if (!sPlan.Awaiting && sDial.Pressed==0) return;
            int actual=SpellQueueView.Snapshot(a.SpellQueue);
            if (sPlan.Awaiting)
            {
                if (!Object.ReferenceEquals(a,sPlanOwner) || !sPlan.Confirm(actual))
                { EndFavorite("Игра прервала набор"); return; }
                if (!sPlan.Complete) return;
                EndFavorite(FavoriteKeys.Names[sSlot]+"    Готово");
            }
            // Last nonempty resolved set. Includes a handmade set subsequently
            // moved to an item, which never passes through Avatar.CombineSpell.
            if (actual>0) sBook.Last=actual;
        }
    }
}
