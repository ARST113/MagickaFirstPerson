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
                    for (int i=0; i<keys.Length; i++)
                    {
                        int x = i<6 ? 23 : 310, y = 165+(i%6)*32;
                        g.DrawString(keys[i], key, gold, x, y);
                        g.DrawString(labels[i], label, ivory, x+(i<6 ? 92 : 120), y);
                    }
                    g.DrawLine(border, 26, 364, width-26, 364);
                    g.DrawString("Меч", key, gold, 23, 378);
                    g.DrawString("A / D   боковые удары       W   сверху       S   выпад", label, ivory, 115, 378);
                    g.DrawString("Без движения взмахи чередуются.", label, ivory, 115, 407);
                    g.DrawString("Захват", key, gold, 23, 445);
                    g.DrawString("Часто нажимайте G, чтобы вырваться.", label, ivory, 115, 445);
                    g.DrawString("Цель", key, gold, 23, 479);
                    g.DrawString("Подойдите и нажмите V, когда она появится над прицелом.", label, ivory, 115, 479);
                    if (RuntimeHooks.DialProfile)
                    {
                        g.DrawLine(border, 26, 516, width-26, 516);
                        g.DrawString("Shift", key, gold, 23, 527);
                        g.DrawString("С Q E R F выбирает верхний ряд, с "+cast+" — площадь.", label, ivory, 115, 527);
                        g.DrawString("X / X1", key, gold, 23, 558);
                        g.DrawString("Держите, укажите стихию мышью и отпустите.", label, ivory, 115, 558);
                        g.DrawString("Для серии нажимайте ЛКМ. ПКМ закрывает круг.", label, ivory, 115, 586);
                    }
                }
                image.Save(data, System.Drawing.Imaging.ImageFormat.Png);
                data.Position = 0;
                return Texture2D.FromFile(device, data);
            }
        }

        // IconRenderer already owns the live HUD atlas. Never load, copy or dispose it.
        private static readonly System.Reflection.FieldInfo QueueAtlasField =
            typeof(Magicka.GameLogic.UI.IconRenderer).GetField("mHUDTexture",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        private static readonly int[] queuePulseAt = new int[5];
        private static int queuePrevious;

        private static void DrawSpellQueue(GraphicsDevice device, SpriteBatch sprites,
            Magicka.GameLogic.Entities.Avatar avatar)
        {
            if (avatar == null || avatar.Dead || QueueAtlasField == null) return;
            Magicka.GameLogic.Player player = avatar.Player;
            if (player == null || player.IsNetworkGamer ||
                !Object.ReferenceEquals(player.Avatar, avatar) || player.IconRenderer == null) return;

            // Read the resolved slots, including repeats, Ice and Steam. Each
            // nibble stores one atlas index plus one. Zero means no queued slot.
            Magicka.StaticList<Magicka.GameLogic.Spells.Spell> queue = avatar.SpellQueue;
            int count = queue == null ? 0 : queue.Count;
            if (count < 1 || count > 5) { queuePrevious = 0; return; }
            int packed = 0;
            try
            {
                for (int i = 0; i < count; ++i)
                {
                    Magicka.Elements element = queue[i].Element;
                    int bits = (int)element;
                    // All is a transient token for a committed magick.
                    // Only the first two atlas rows contain castable elements.
                    if (bits <= 0 || bits > (int)Magicka.Elements.Steam ||
                        (bits & (bits - 1)) != 0) { queuePrevious = 0; return; }
                    packed |= (Magicka.Defines.ElementIndex(element) + 1) << (4 * i);
                }
                // A cast or merge can race this render-thread snapshot.
                if (queue.Count != count) return;
                for (int j = 0; j < count; ++j)
                    if ((int)queue[j].Element != (1 << (((packed >> (4*j)) & 15) - 1))) return;
            }
            catch (IndexOutOfRangeException) { return; }

            Texture2D atlas = QueueAtlasField.GetValue(null) as Texture2D;
            if (atlas == null || atlas.IsDisposed || atlas.GraphicsDevice != device ||
                atlas.Width < 250 || atlas.Height < 254) return;
            int w = device.Viewport.Width, h = device.Viewport.Height;
            if (w < 1 || h < 1) return;
            int side = Math.Max(1, (int)(Math.Min(w * .039f, h * .056f) + .5f));
            int step = side + Math.Max(1, (side + 6) / 12);
            // Leave room for non-blocking fairy dialogue at the bottom.
            int centerY = (int)(h * .785f + .5f);
            int now = Environment.TickCount;
            for (int i = 0; i < count; ++i)
            {
                int offset = 4 * i;
                int tile = ((packed >> offset) & 15) - 1;
                if (((packed ^ queuePrevious) & (15 << offset)) != 0) queuePulseAt[i] = now;
                uint age = unchecked((uint)(now - queuePulseAt[i]));
                int size = side;
                if (age < 140u) size += (int)(side * .08f * (1f - age / 140f) + .5f);
                int x = (w - (count - 1) * step - size) / 2 + i * step;
                Rectangle dest = new Rectangle(x, centerY - size / 2, size, size);
                Rectangle src = new Rectangle(50 * (tile % 5), 156 + 49 * (tile / 5), 50, 49);
                sprites.Draw(atlas, dest, src, Color.White);
            }
            queuePrevious = packed;
        }

        private static Texture2D recipeCard;
        private static string recipeText;

        // Only the most recent title is cached. Avoid creating intermediate
        // textures while the player scrolls rapidly through several entries.
        private static Texture2D RecipeCard(GraphicsDevice device, out Color tint)
        {
            tint = Color.White;
            RuntimeHooks.WheelRecipe hint = RuntimeHooks.Recipe;
            if (hint == null || hint.Ready || !RuntimeHooks.FpsLayout || !RuntimeHooks.HudEnabled) return null;
            uint age = unchecked((uint)(Environment.TickCount - hint.Started));
            if (age < 70u || age >= 3600u) return null;
            if (age > 3250u) tint.A = (byte)((3600u-age)*255u/350u);
            if (recipeCard != null && !recipeCard.IsDisposed && recipeText == hint.Text)
                return recipeCard;
            if (recipeCard != null) recipeCard.Dispose();
            recipeText = hint.Text;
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
                    owner = device;
                    sprites = new SpriteBatch(device);
                    card = Make(device, 662, RuntimeHooks.DialProfile ? 630 : 524, null);
                    escape = Make(device, 380, 36, "Часто нажимайте G, чтобы вырваться");
                    magick = Make(device, 44, 30, "G");
                    prompt = Make(device, 44, 30, "V");
                    tip = RuntimeHooks.DialProfile ? Make(device, 428, 34, "X   Круг стихий        F1   Управление")
                        : Make(device, 194, 34, "F1    Управление");
                    firstFrame = Environment.TickCount;
                }
                int w = device.Viewport.Width, h = device.Viewport.Height;
                bool help = RuntimeHooks.FpsLayout && RuntimeHooks.ControlHelp;
                Texture2D t = help ? card : RuntimeHooks.EscapePrompt ? escape :
                    RuntimeHooks.MagickPrompt ? magick : InteractionPrompt(device, RuntimeHooks.AimCursor);
                if (t == null && RuntimeHooks.FpsLayout && unchecked((uint)(Environment.TickCount - firstFrame)) < 8000u)
                    t = tip;
                Magicka.GameLogic.Entities.Avatar avatar = help ? null : RuntimeHooks.HudAvatar;
                int wheel = help ? 0 : RuntimeHooks.SpellWheelView;
                if (wheel != 0) t = null;
                if (t == null && avatar == null && wheel == 0) return;
                Texture2D row = null;
                Color tint = Color.White;
                if (avatar != null && wheel == 0 && !RuntimeHooks.EscapePrompt)
                {
                    try { row = RecipeCard(device, out tint); }
                    catch (Exception) { recipeCard = null; }
                }
                float scale = Math.Min(w / 1120f, h / 660f);
                sprites.Begin(SpriteBlendMode.AlphaBlend, SpriteSortMode.Immediate, SaveStateMode.SaveState);
                try
                {
                    if (avatar != null)
                    {
                        CombatHud.Draw(device, sprites, avatar);
                        DrawSpellQueue(device, sprites, avatar);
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
                    if (wheel != 0)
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
