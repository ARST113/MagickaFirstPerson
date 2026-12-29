using System;
using System.IO;
using Gdi = System.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Magicka.Localization;

namespace MagickaFirstPerson
{
    // Rasterize once per device. A game-font atlas is not required and
    // no resources are written into the original Content directory.
    internal static class ControlCard
    {
        private static GraphicsDevice owner;
        private static SpriteBatch sprites;
        private static Texture2D card, prompt, tip, escape, magick;
        private static int firstFrame;
        private static bool failed;

        // Negative cursor = the native picker highlights the target but has not
        // accepted it for interaction. Keep its original name and highlight.
        private static Texture2D approach;
        private static Language approachLanguage;
        private static Texture2D InteractionPrompt(GraphicsDevice device, int aim)
        {
            if (aim > 0) return prompt;
            if (aim == 0 || !RuntimeHooks.FpsLayout) return null;
            Language language = LanguageManager.Instance.CurrentLanguage;
            if (approach != null && !approach.IsDisposed && approachLanguage == language)
                return approach;
            if (approach != null) approach.Dispose();
            string text;
            switch (language)
            {
                case Language.rus: text = "Подойдите ближе"; break;
                case Language.deu: text = "Näher herangehen"; break;
                case Language.fra: text = "Approchez-vous"; break;
                case Language.hun: text = "Menj közelebb"; break;
                case Language.ita: text = "Avvicinati"; break;
                case Language.pol: text = "Podejdź bliżej"; break;
                case Language.spa: text = "Acércate"; break;
                default: text = "Move closer"; break;
            }
            approachLanguage = language;
            return approach = Make(device, 194, 32, text);
        }

        private static Texture2D Make(GraphicsDevice device, int width, int height, string caption)
        {
            using (Gdi.Bitmap image = new Gdi.Bitmap(width, height))
            using (Gdi.Graphics g = Gdi.Graphics.FromImage(image))
            using (Gdi.Pen border = new Gdi.Pen(Gdi.Color.FromArgb(190, 166, 136, 83), 2f))
            using (Gdi.Brush gold = new Gdi.SolidBrush(Gdi.Color.FromArgb(246, 201, 111)))
            using (Gdi.Brush ivory = new Gdi.SolidBrush(Gdi.Color.FromArgb(248, 242, 226)))
            using (Gdi.Font title = new Gdi.Font("Georgia", 26, Gdi.FontStyle.Bold, Gdi.GraphicsUnit.Pixel))
            using (Gdi.Font label = new Gdi.Font("Segoe UI", 18, Gdi.FontStyle.Regular, Gdi.GraphicsUnit.Pixel))
            using (Gdi.Font key = new Gdi.Font("Segoe UI", 18, Gdi.FontStyle.Bold, Gdi.GraphicsUnit.Pixel))
            using (MemoryStream data = new MemoryStream())
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Gdi.Color.FromArgb(231, 21, 19, 20));
                g.DrawRectangle(border, 1, 1, width-2, height-2);
                if (caption != null)
                {
                    Gdi.SizeF size = g.MeasureString(caption, key);
                    g.DrawString(caption, key, gold, (width-size.Width)/2f, (height-size.Height)/2f);
                }
                else
                {
                    g.DrawString("Управление от первого лица", title, ivory, 23, 16);
                    g.DrawString("F1   Закрыть", label, gold, width-140, 21);
                    g.DrawLine(border, 26, 62, width-26, 62);
                    string[] spells = { "1   Вода", "2   Жизнь", "3   Щит", "4   Холод",
                        "Q   Молния", "E   Волшебство", "R   Земля", "F   Огонь" };
                    for (int i=0; i<8; i++)
                        g.DrawString(spells[i], key, gold, 23+(i%4)*157, 76+(i/4)*34);
                    g.DrawLine(border, 26, 151, width-26, 151);
                    string hit = RuntimeHooks.Swapped ? "ПКМ" : "ЛКМ";
                    string cast = RuntimeHooks.Swapped ? "ЛКМ" : "ПКМ";
                    string[] keys = { "WASD", "Пробел", "V", "Ctrl", "Tab", "F8 / F9",
                        hit, cast, RuntimeHooks.DialProfile ? "Z / X2" : "Shift + "+cast, "C / СКМ", "G", "Колесо" };
                    string[] labels = { "Движение", "Прыжок", "Взаимодействие", "Блок",
                        "Инвентарь", "Камера / руки", "Удар или чары оружия", "Чары вперёд",
                        "По площади", "На себя", "Магика / усиление", "Рецепты магик" };
                    if (RuntimeHooks.V2Profile)
                    {
                        keys[8] = RuntimeHooks.V2Side ? "X1" : "Shift + "+cast;
                        keys[9] = "СКМ";
                        labels[11] = "Сменить карту";
                    }
                    for (int i=0; i<keys.Length; i++)
                    {
                        int x = i<6 ? 23 : 310, y = 165+(i%6)*32;
                        g.DrawString(keys[i], key, gold, x, y);
                        g.DrawString(labels[i], label, ivory, x+(i<6 ? 92 : 120), y);
                    }
                    g.DrawLine(border, 26, 364, width-26, 364);
                    g.DrawString("Меч", key, gold, 23, 378);
                    g.DrawString("A / D   боковые удары       W   сверху       S   выпад", label, ivory, 115, 378);
                    g.DrawString("Чары", key, gold, 23, 407);
                    g.DrawString("Стихии + "+hit+"   зарядить меч. Ещё раз "+hit+"   выпустить.", label, ivory, 115, 407);
                    g.DrawString("Захват", key, gold, 23, 445);
                    g.DrawString("Часто нажимайте G, чтобы вырваться.", label, ivory, 115, 445);
                    g.DrawString("Цель", key, gold, 23, 479);
                    g.DrawString("Подойдите и нажмите V, когда она появится над прицелом.", label, ivory, 115, 479);
                    if (RuntimeHooks.V2Profile)
                    {
                        g.DrawLine(border, 26, 516, width-26, 516);
                        g.DrawString("Shift + Q E R F   Верхний ряд стихий", key, gold, 23, 527);
                        g.DrawString("Z   Броня       X   Заряд меча       C   Держать для лечения", key, gold, 23, 561);
                        g.DrawString(RuntimeHooks.V2Side ? "B / X2   Собрать карту" : "B   Собрать карту",key,gold,23,595);
                        g.DrawString("1   Мины      2   Огонь      3   Жизнь      4   Молнии      5   Повтор",label,ivory,23,625);
                    }
                    if (RuntimeHooks.DialProfile)
                    {
                        g.DrawLine(border, 26, 516, width-26, 516);
                        g.DrawString("Shift", key, gold, 23, 527);
                        g.DrawString("С Q E R F выбирает верхний ряд, с "+cast+" — площадь.", label, ivory, 115, 527);
                        g.DrawString("X / X1", key, gold, 23, 558);
                        g.DrawString("Держите, укажите стихию мышью и отпустите.", label, ivory, 115, 558);
                        g.DrawString("Для серии нажимайте ЛКМ. ПКМ закрывает круг.", label, ivory, 115, 586);
                        g.DrawLine(border, 26, 617, width-26, 617);
                        g.DrawString("T Y H J", key, gold, 23, 627);
                        g.DrawString("Избранное       B   повторить последний набор", label, ivory, 115, 627);
                        g.DrawString("N", key, gold, 23, 657);
                        g.DrawString("Выбор мышью. С набранными стихиями N + буква", label, ivory, 115, 657);
                        g.DrawString("сохранит их. Круг также открывает Shift + X1.", label, ivory, 115, 685);
                    }
                }
                image.Save(data, System.Drawing.Imaging.ImageFormat.Png);
                data.Position = 0;
                return Texture2D.FromFile(device, data);
            }
        }

        // fps_v3 has a different control model: direct native elements, one
        // key armor/heal/charge, N attack/repeat and contextual H/Shift hints.
        // A separate card avoids accidentally showing the old fps_dial text.
        private static Texture2D MakeV3(GraphicsDevice device)
        {
            const int width = 720, height = 650;
            using (Gdi.Bitmap image = new Gdi.Bitmap(width, height))
            using (Gdi.Graphics g = Gdi.Graphics.FromImage(image))
            using (Gdi.Pen border = new Gdi.Pen(Gdi.Color.FromArgb(190, 166, 136, 83), 2f))
            using (Gdi.Brush gold = new Gdi.SolidBrush(Gdi.Color.FromArgb(246, 201, 111)))
            using (Gdi.Brush ivory = new Gdi.SolidBrush(Gdi.Color.FromArgb(248, 242, 226)))
            using (Gdi.Brush muted = new Gdi.SolidBrush(Gdi.Color.FromArgb(210, 183, 157)))
            using (Gdi.Font title = new Gdi.Font("Georgia", 26, Gdi.FontStyle.Bold, Gdi.GraphicsUnit.Pixel))
            using (Gdi.Font section = new Gdi.Font("Segoe UI", 18, Gdi.FontStyle.Bold, Gdi.GraphicsUnit.Pixel))
            using (Gdi.Font key = new Gdi.Font("Segoe UI", 17, Gdi.FontStyle.Bold, Gdi.GraphicsUnit.Pixel))
            using (Gdi.Font label = new Gdi.Font("Segoe UI", 17, Gdi.FontStyle.Regular, Gdi.GraphicsUnit.Pixel))
            using (MemoryStream data = new MemoryStream())
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Gdi.Color.FromArgb(231, 21, 19, 20));
                g.DrawRectangle(border, 1, 1, width - 2, height - 2);
                g.DrawString("Управление fps_v3", title, ivory, 24, 15);
                g.DrawString("F1   Закрыть", label, gold, width - 140, 21);
                g.DrawLine(border, 26, 60, width - 26, 60);

                g.DrawString("СТИХИИ — ПРЯМЫЕ КЛАВИШИ", section, gold, 26, 72);
                g.DrawString("1 Вода    2 Жизнь    3 Щит    4 Холод", key, ivory, 38, 102);
                g.DrawString("Q Молния    E Волшебство    R Земля    F Огонь", key, ivory, 38, 130);
                g.DrawString("Удерживайте Shift, чтобы добрать стихии по подсказке.", label, muted, 38, 158);
                g.DrawLine(border, 26, 187, width - 26, 187);

                g.DrawString("МЫШЬ И ДВИЖЕНИЕ", section, gold, 26, 199);
                g.DrawString("WASD — идти   Пробел — прыжок   Ctrl — блок   V — взаимодействие", label, ivory, 38, 229);
                string hit = RuntimeHooks.Swapped ? "ПКМ" : "ЛКМ";
                string cast = RuntimeHooks.Swapped ? "ЛКМ" : "ПКМ";
                g.DrawString(hit+" — меч / чары оружия        "+cast+" — вперёд, в прицел", key, ivory, 38, 257);
                g.DrawString("СКМ — по площади               C — на себя / умение посоха", key, ivory, 38, 285);
                g.DrawString("G — магия / усиление / вырваться из захвата", label, ivory, 38, 313);
                g.DrawLine(border, 26, 342, width - 26, 342);

                g.DrawString("ОДНОЙ КЛАВИШЕЙ", section, gold, 26, 354);
                g.DrawString("Z — каменная броня (сразу на себя, одно нажатие)", key, ivory, 38, 384);
                g.DrawString("X — держать для лечения или оттаивания с риском урона", key, ivory, 38, 412);
                g.DrawString("T — зарядить меч      "+hit+" — выпустить заряд и отойти", key, ivory, 38, 440);
                g.DrawString("N — атака / повтор     J — сильный луч, затем держите "+cast, key, ivory, 38, 468);
                g.DrawLine(border, 26, 497, width - 26, 497);

                g.DrawString("ПОДСКАЗКИ И НАБОР", section, gold, 26, 509);
                g.DrawString("H или колесо — выбрать подсказку (колесо необязательно)", label, ivory, 38, 539);
                g.DrawString("Shift — добрать стихии      G — применить изученную магику", label, ivory, 38, 567);
                g.DrawString("Сильный луч, заряд, броня, лечение и изученные магики.", label, muted, 38, 595);
                g.DrawString("Без карт, B, X1 и X2.  Tab — инвентарь, Esc — пауза.", label, muted, 38, 621);
                image.Save(data, System.Drawing.Imaging.ImageFormat.Png);
                data.Position = 0;
                return Texture2D.FromFile(device, data);
            }
        }

        // IconRenderer already owns the live HUD atlas. Never load, copy or dispose it.
        private static readonly System.Reflection.FieldInfo QueueAtlasField =
            typeof(Magicka.GameLogic.UI.IconRenderer).GetField("mHUDTexture",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        private static Texture2D recipeCard;
        private static string recipeText;

        // Only the most recent title is cached. Avoid creating intermediate
        // textures while the player scrolls rapidly through several entries.
        private static Texture2D RecipeCard(GraphicsDevice device, out Color tint)
        {
            tint = Color.White;
            string note = RuntimeHooks.ThawNotice ?? RuntimeHooks.FavoriteNotice ?? RuntimeHooks.V3Hint;
            if (note!=null) return CaptionBar(device,note);
            RuntimeHooks.WheelRecipe hint = RuntimeHooks.Recipe;
            if (hint == null || hint.Ready || !RuntimeHooks.FpsLayout || !RuntimeHooks.HudEnabled) return null;
            uint age = unchecked((uint)(Environment.TickCount - hint.Started));
            if (age < 70u || age >= 3600u) return null;
            if (age > 3250u) tint.A = (byte)((3600u-age)*255u/350u);
            return CaptionBar(device,hint.Text);
        }

        private static Texture2D CaptionBar(GraphicsDevice device, string text)
        {
            if (recipeCard != null && !recipeCard.IsDisposed && recipeText == text)
                return recipeCard;
            if (recipeCard != null) recipeCard.Dispose();
            recipeText = text;
            using (Gdi.Bitmap blank = new Gdi.Bitmap(1,1))
            using (Gdi.Graphics g = Gdi.Graphics.FromImage(blank))
            using (Gdi.Font font = new Gdi.Font("Segoe UI", 18, Gdi.FontStyle.Bold, Gdi.GraphicsUnit.Pixel))
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                int width = (int)Math.Ceiling(g.MeasureString(recipeText,font).Width) + 26;
                recipeCard = Make(device,width,34,recipeText);
            }
            return recipeCard;
        }

        internal static void Draw(GraphicsDevice device)
        {
            if (failed) return;
            try
            {
                if (owner != device || sprites == null || tip == null || tip.IsDisposed)
                {
                    if (sprites != null) sprites.Dispose();
                    if (card != null) card.Dispose();
                    if (prompt != null) prompt.Dispose();
                    if (approach != null) { approach.Dispose(); approach = null; }
                    if (recipeCard != null) { recipeCard.Dispose(); recipeCard = null; }
                    if (tip != null) tip.Dispose();
                    if (escape != null) escape.Dispose();
                    if (magick != null) magick.Dispose();
                    SpellDialView.Dispose();
                    FavoriteView.Dispose();
                    SpellQueueView.Dispose();
                    owner = device;
                    sprites = new SpriteBatch(device);
                    card = RuntimeHooks.V3Profile ? MakeV3(device) :
                        Make(device, 662, RuntimeHooks.DialProfile ? 722 : RuntimeHooks.V2Profile ? 658 : 524, null);
                    escape = Make(device, 380, 36, "Часто нажимайте G, чтобы вырваться");
                    magick = Make(device, 44, 30, "G");
                    prompt = Make(device, 44, 30, "V");
                    tip = RuntimeHooks.DialProfile ? Make(device, 642, 34, "T Y H J   Наборы    N   Выбор    B   Повтор    X   Стихии    F1   Помощь")
                        : RuntimeHooks.V3Profile ? Make(device, 900, 34, "H — подсказка · Shift — собрать · Z — броня · X — лечить · N — атака · J — луч · F1 — помощь")
                        : Make(device, 194, 34, "F1    Управление");
                    firstFrame = Environment.TickCount;
                }
                int w = device.Viewport.Width, h = device.Viewport.Height;
                bool help = RuntimeHooks.FpsLayout && RuntimeHooks.ControlHelp;
                Texture2D t = help ? card : RuntimeHooks.MagickPrompt ? magick :
                    RuntimeHooks.EscapePrompt ? escape : InteractionPrompt(device, RuntimeHooks.AimCursor);
                if (t == null && RuntimeHooks.FpsLayout && unchecked((uint)(Environment.TickCount - firstFrame)) < 8000u)
                    t = tip;
                Magicka.GameLogic.Entities.Avatar avatar = help ? null : RuntimeHooks.HudAvatar;
                // A restart can put the first frame directly under a boss HP
                // bar. Keep the optional eight-second reminder out of combat.
                if (t == tip && avatar != null && avatar.PlayState != null)
                {
                    Magicka.GameLogic.Entities.Bosses.BossFight boss = avatar.PlayState.BossFight;
                    if (boss != null && boss.IsRunning && !boss.Dead) t = null;
                }
                int wheel = help ? 0 : RuntimeHooks.SpellWheelView;
                int favorites = help ? 0 : RuntimeHooks.FavoriteMenu;
                if (wheel != 0 || favorites != 0) t = null;
                if (t == null && avatar == null && wheel == 0) return;
                Texture2D row = null;
                Color tint = Color.White;
                if (avatar != null && wheel == 0 && favorites == 0 && !RuntimeHooks.EscapePrompt)
                {
                    try { row = RecipeCard(device, out tint); }
                    catch (Exception) { recipeCard = null; }
                }
                float scale = Math.Min(w / 1120f, h / (help && RuntimeHooks.DialProfile ? 752f : 660f));
                sprites.Begin(SpriteBlendMode.AlphaBlend, SpriteSortMode.Immediate, SaveStateMode.SaveState);
                try
                {
                    if (avatar != null)
                    {
                        CombatHud.Draw(device, sprites, avatar);
                        SpellQueueView.Draw(device, sprites, QueueAtlasField == null ? null :
                            QueueAtlasField.GetValue(null) as Texture2D, avatar, wheel != 0);
                        if (row != null)
                        {
                            float fit = Math.Min(scale, w*.56f/row.Width);
                            int rw = (int)(row.Width * fit), rh = (int)(row.Height * fit);
                            int left = (w-rw)/2, top = (int)(h*.68f);
                            // The native keyboard panel occupies x <= 265 and the last 152 rows.
                            if (left < 272 && top+rh > h-158) left = Math.Min(272,w-rw);
                            sprites.Draw(row,new Rectangle(left,top,rw,rh),tint);
                        }
                    }
                    if (favorites != 0)
                        FavoriteView.Draw(device, sprites, QueueAtlasField == null ? null :
                            QueueAtlasField.GetValue(null) as Texture2D, favorites, RuntimeHooks.FavoriteList);
                    else if (wheel != 0)
                        SpellDialView.Draw(device, sprites, QueueAtlasField == null ? null :
                            QueueAtlasField.GetValue(null) as Texture2D, wheel);
                    if (t != null)
                    {
                        int tw = (int)(t.Width * scale), th = (int)(t.Height * scale);
                        int y = help ? (h-th)/2 : t == tip ? 20 :
                            t == approach ? h/2 + Math.Max(42, h/10) : h/2 - th - (int)(20*scale);
                        sprites.Draw(t, new Rectangle((w-tw)/2, y, tw, th), Color.White);
                    }
                }
                finally { sprites.End(); }
            }
            catch (Exception e)
            {
                failed = true;
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.log"), "Control card: " + e.ToString() + Environment.NewLine); }
                catch { }
            }
        }
    }
}
