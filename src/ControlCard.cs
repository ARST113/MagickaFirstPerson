using System;
using System.IO;
using Gdi = System.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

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
                        hit, cast, "Shift + "+cast, "C / СКМ", "G", "Колесо" };
                    string[] labels = { "Движение", "Прыжок", "Взаимодействие", "Блок",
                        "Инвентарь", "Камера / руки", "Удар или чары оружия", "Чары вперёд",
                        "По площади", "На себя", "Магика / усиление", "Выбор магики" };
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
                }
                image.Save(data, System.Drawing.Imaging.ImageFormat.Png);
                data.Position = 0;
                return Texture2D.FromFile(device, data);
            }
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
                    if (tip != null) tip.Dispose();
                    if (escape != null) escape.Dispose();
                    if (magick != null) magick.Dispose();
                    owner = device;
                    sprites = new SpriteBatch(device);
                    card = Make(device, 662, 490, null);
                    escape = Make(device, 380, 36, "Часто нажимайте G, чтобы вырваться");
                    magick = Make(device, 44, 30, "G");
                    prompt = Make(device, 44, 30, "V");
                    tip = Make(device, 194, 34, "F1    Управление");
                    firstFrame = Environment.TickCount;
                }
                int w = device.Viewport.Width, h = device.Viewport.Height;
                bool help = RuntimeHooks.FpsLayout && RuntimeHooks.ControlHelp;
                Texture2D t = help ? card : RuntimeHooks.EscapePrompt ? escape :
                    RuntimeHooks.MagickPrompt ? magick : RuntimeHooks.AimCursor > 0 ? prompt :
                    unchecked((uint)(Environment.TickCount - firstFrame)) < 8000u ? tip : null;
                if (t == null) return;
                float scale = Math.Min(w / 1120f, h / 660f);
                int tw = (int)(t.Width * scale), th = (int)(t.Height * scale);
                int y = help ? (h-th)/2 : t == tip ? 20 : h/2 - th - (int)(20*scale);
                sprites.Begin(SpriteBlendMode.AlphaBlend, SpriteSortMode.Immediate, SaveStateMode.SaveState);
                try { sprites.Draw(t, new Rectangle((w-tw)/2, y, tw, th), Color.White); }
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
