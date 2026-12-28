using System;
using System.IO;
using G = System.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MagickaFirstPerson
{
    // One cached sheet for bezel, highlight and labels. Draw spell icons
    // directly from the existing HUD texture. No disk-backed assets.
    internal static class SpellDialView
    {
        private static Texture2D sheet;
        private static bool failed;
        private static readonly int[] tiles = { 1, 6, 7, 2, 4, 5, 0, 3 };
        private static readonly string[] names = { "Вода", "Жизнь", "Щит", "Холод",
            "Молния", "Волшебство", "Земля", "Огонь", "Стихии" };
        private static readonly string[] keys = { "Shift + Q   /   1", "Shift + E   /   2",
            "Shift + R   /   3", "Shift + F   /   4", "Q", "E", "R", "F", "Мышь" };

        private static void Caption(G.Graphics g, G.Font font, G.Brush ink, int x, int y, string text)
        {
            G.SizeF size = g.MeasureString(text, font);
            g.DrawString(text, font, ink, x - size.Width * .5f, y - size.Height * .5f);
        }

        internal static void Dispose()
        {
            if (sheet != null) sheet.Dispose();
            sheet = null;
            failed = false;
        }

        private static void Paint(G.Graphics g)
        {
            g.SmoothingMode = G.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = G.Text.TextRenderingHint.AntiAliasGridFit;
            using (G.Brush back = new G.SolidBrush(G.Color.FromArgb(196, 16, 15, 20)))
            using (G.Brush well = new G.SolidBrush(G.Color.FromArgb(174, 28, 22, 21)))
            using (G.Brush ink = new G.SolidBrush(G.Color.FromArgb(255, 243, 211)))
            using (G.Brush gold = new G.SolidBrush(G.Color.FromArgb(255, 201, 95)))
            using (G.Brush glow = new G.SolidBrush(G.Color.FromArgb(128, 180, 110, 31)))
            using (G.Pen rim = new G.Pen(G.Color.FromArgb(234, 173, 131, 74), 2f))
            using (G.Pen dim = new G.Pen(G.Color.FromArgb(132, 169, 140, 101), 1.5f))
            using (G.Pen light = new G.Pen(G.Color.FromArgb(255, 229, 147), 3f))
            using (G.Font title = new G.Font("Georgia", 21, G.FontStyle.Bold, G.GraphicsUnit.Pixel))
            using (G.Font key = new G.Font("Segoe UI", 18, G.FontStyle.Bold, G.GraphicsUnit.Pixel))
            {
                g.FillEllipse(back, 6, 6, 428, 428);
                g.DrawEllipse(rim, 7, 7, 426, 426);
                g.DrawEllipse(dim, 13, 13, 414, 414);
                g.FillEllipse(well, 118, 118, 204, 204);
                g.DrawEllipse(dim, 116, 116, 208, 208);
                g.DrawEllipse(rim, 121, 121, 198, 198);
                for (int i = 0; i < 8; ++i)
                {
                    double a = Math.PI * .25 * i;
                    float x = (float)Math.Sin(a), y = -(float)Math.Cos(a);
                    g.FillEllipse(well, 181 + 157*x, 181 + 157*y, 78, 78);
                    g.DrawEllipse(dim, 181 + 157*x, 181 + 157*y, 78, 78);
                    x = (float)Math.Sin(a + Math.PI/8);
                    y = -(float)Math.Cos(a + Math.PI/8);
                    g.DrawLine(dim, 220 + 110*x, 220 + 110*y, 220 + 201*x, 220 + 201*y);
                }
                g.FillEllipse(glow, 6, 450, 94, 94);
                g.DrawEllipse(light, 9, 453, 88, 88);
                g.DrawEllipse(rim, 4, 448, 98, 98);
                g.FillEllipse(ink, 117, 456, 16, 16);
                g.DrawEllipse(rim, 115, 454, 20, 20);
                for (int i = 0; i < names.Length; ++i)
                {
                    int cy = i * 64 + 32;
                    Caption(g, title, ink, 552, cy - 13, names[i]);
                    Caption(g, key, gold, 552, cy + 14, keys[i]);
                }
                g.FillRectangle(back, 3, 585, 437, 38);
                g.DrawRectangle(rim, 3, 585, 437, 38);
                Caption(g, key, ink, 221, 603, "ЛКМ   Добавить       ПКМ   Закрыть");
                Caption(g, key, gold, 283, 471, "Отпусти для выбора");
                Caption(g, key, gold, 283, 515, "ЛКМ ещё раз");
            }
        }

        private static Texture2D Make(GraphicsDevice device)
        {
            using (G.Bitmap image = new G.Bitmap(672, 630))
            using (G.Graphics g = G.Graphics.FromImage(image))
            using (MemoryStream data = new MemoryStream())
            {
                Paint(g);
                image.Save(data, G.Imaging.ImageFormat.Png);
                data.Position = 0;
                return Texture2D.FromFile(device, data);
            }
        }

        private static Rectangle Box(float x, float y, float w, float h, float scale)
        {
            return new Rectangle((int)Math.Round(x - w*scale*.5f), (int)Math.Round(y - h*scale*.5f),
                Math.Max(1, (int)Math.Round(w*scale)), Math.Max(1, (int)Math.Round(h*scale)));
        }

        internal static void Draw(GraphicsDevice device, SpriteBatch sprites, Texture2D atlas, int view)
        {
            if (failed || view == 0) return;
            try
            {
                if (sheet == null || sheet.IsDisposed || sheet.GraphicsDevice != device)
                {
                    Dispose();
                    sheet = Make(device);
                }
                float w = device.Viewport.Width, h = device.Viewport.Height;
                float scale = Math.Min(w / 610f, h / 750f);
                float cx = w * .5f, cy = h * .442f;
                int aim = (view & 15) - 2;
                sprites.Draw(sheet, Box(cx, cy, 440, 440, scale), new Rectangle(0,0,440,440), Color.White);
                for (int i = 0; i < 8; i++)
                {
                    float x = cx + 157f * scale * (float)Math.Sin(i * Math.PI / 4);
                    float y = cy - 157f * scale * (float)Math.Cos(i * Math.PI / 4);
                    if (aim == i)
                        sprites.Draw(sheet, Box(x,y,106,106,scale), new Rectangle(0,444,106,106), Color.White);
                    int binding = SpellDial.Binding(i);
                    int side = aim == i ? 82 : 65;
                    if (atlas != null && !atlas.IsDisposed && atlas.GraphicsDevice == device &&
                        atlas.Width >= 250 && atlas.Height >= 254)
                    {
                        int tile = tiles[binding];
                        sprites.Draw(atlas, Box(x,y,side,side,scale),
                            new Rectangle(50*(tile%5),156+49*(tile/5),50,49), Color.White);
                    }
                    else
                        sprites.Draw(sheet, Box(x,y,200,64,scale*.54f),
                            new Rectangle(452,64*binding,200,64), Color.White);
                }
                int label = aim < 0 ? 8 : SpellDial.Binding(aim);
                sprites.Draw(sheet, Box(cx,cy-7*scale,200,64,scale), new Rectangle(452,64*label,200,64), Color.White);
                if (aim >= 0)
                    sprites.Draw(sheet, Box(cx,cy+43*scale,238,36,scale*.69f),
                        new Rectangle(164, (view & (1<<20)) != 0 ? 497 : 453,238,36), Color.White);
                float vx = ((view >> 4) & 255) - 72, vy = ((view >> 12) & 255) - 72;
                if (aim >= 0)
                {
                    float length = (float)Math.Sqrt(vx*vx + vy*vy);
                    float ratio = (101f + length*.12f) / Math.Max(length,1f);
                    sprites.Draw(sheet, Box(cx+vx*ratio*scale,cy+vy*ratio*scale,26,26,scale),
                        new Rectangle(112,451,26,26), Color.White);
                }
                sprites.Draw(sheet, Box(cx,h*.89f,443,44,scale), new Rectangle(0,582,443,44), Color.White);
            }
            catch (Exception ex)
            {
                failed = true;
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.log"), "Spell dial: " + ex + Environment.NewLine); }
                catch { }
            }
        }
    }
}
