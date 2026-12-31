using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using G = System.Drawing;
using G2 = System.Drawing.Drawing2D;

namespace MagickaFirstPerson
{
    // One cached sheet for the whole book. Choice positions are anchored to
    // the crosshair, never the mouse. The live HUD supplies the small icons.
    internal static class ChainView
    {
        private const int W = 206, H = 46, InfoW = 486, InfoH = 88;
        private static Texture2D sheet;
        internal static void Dispose()
        {
            if (sheet != null) sheet.Dispose();
            sheet = null;
        }

        private static void Frame(G.Graphics g, G.Brush ink, G.Pen rim, int x, int y, int w, int h)
        {
            int r = x + w - 3, b = y + h - 3;
            x += 2; y += 2;
            G.Point[] corners = { new G.Point(x+10,y), new G.Point(r-10,y), new G.Point(r,y+10),
                new G.Point(r,b-10), new G.Point(r-10,b), new G.Point(x+10,b),
                new G.Point(x,b-10), new G.Point(x,y+10) };
            g.FillPolygon(ink,corners);
            g.DrawPolygon(rim,corners);
        }

        private static Rectangle Option(int n)
        {
            return new Rectangle(((n-1)%3)*W, ((n-1)/3)*H, W, H);
        }
        private static Rectangle Info(int n)
        {
            return new Rectangle(((n-1)%3)*InfoW, 13*H + ((n-1)/3)*InfoH, InfoW, InfoH);
        }

        private static Texture2D Make(GraphicsDevice device)
        {
            string primary = RuntimeHooks.Swapped ? "ПКМ" : "ЛКМ";
            string cancel = RuntimeHooks.Swapped ? "ЛКМ" : "ПКМ";
            using (G.Bitmap image = new G.Bitmap(3*InfoW, 13*(H+InfoH)))
            using (G.Graphics g = G.Graphics.FromImage(image))
            using (G.SolidBrush ink = new G.SolidBrush(G.Color.FromArgb(224, 18, 15, 25)))
            using (G.SolidBrush gold = new G.SolidBrush(G.Color.FromArgb(255, 213, 132)))
            using (G.SolidBrush text = new G.SolidBrush(G.Color.FromArgb(255, 247, 226)))
            using (G.SolidBrush sub = new G.SolidBrush(G.Color.FromArgb(208, 200, 187)))
            using (G.SolidBrush accent = new G.SolidBrush(G.Color.White))
            using (G.Pen rim = new G.Pen(G.Color.FromArgb(218, 180, 138, 72), 1.6f))
            using (G.Font name = new G.Font("Segoe UI", 17, G.FontStyle.Bold, G.GraphicsUnit.Pixel))
            using (G.Font key = new G.Font("Georgia", 21, G.FontStyle.Bold, G.GraphicsUnit.Pixel))
            using (G.Font hint = new G.Font("Segoe UI", 16, G.FontStyle.Regular, G.GraphicsUnit.Pixel))
            using (MemoryStream data = new MemoryStream())
            {
                g.SmoothingMode = G2.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                G.Color[] colors = { G.Color.FromArgb(255,160,119), G.Color.FromArgb(142,209,255),
                                     G.Color.FromArgb(156,234,159) };
                for (int n=1; n<=39; ++n)
                {
                    SpellChain.Choice pick = SpellChain.At(n);
                    Rectangle src = Option(n);
                    int x = src.X, y = src.Y, col = (n-1)%3;
                    accent.Color = colors[col];
                    Frame(g, ink, rim, x, y, W, H);
                    g.DrawString("QER"[col].ToString(), key, accent, x+12, y+10);
                    g.DrawLine(rim,x+40,y+9,x+40,y+H-9);
                    g.DrawString(pick.Name,name,text,x+47,y+11);
                    src = Info(n);
                    x = src.X; y = src.Y;
                    Frame(g, ink, rim, x, y, InfoW, InfoH);
                    g.DrawString(SpellChain.Path(n) + "     " + pick.Name, name, gold,x+14,y+8);
                    if (pick.Target == 0)
                    {
                        g.DrawString("Выберите заклинание клавишей Q, E или R", name, text, x+14, y+33);
                        g.DrawString("Третий шаг по желанию     ·     " + cancel + "  отмена", hint, sub,x+14,y+57);
                    }
                    else
                    {
                        string action = pick.Route == SpellChain.Self ? primary + " или СКМ  на себя" :
                            primary + "  " + SpellChain.Verb(pick.Route) + "   ·   СКМ  на себя";
                        g.DrawString(action + "   ·   " + cancel + "  отмена",name,text,x+14,y+33);
                        g.DrawString((SpellChain.Final(n) ? "Вручную   " : "Можно усилить     ·     Вручную   ") +
                            V3HintKeys.ForPacked(pick.Target),hint,sub,x+14,y+57);
                    }
                }
                image.Save(data,System.Drawing.Imaging.ImageFormat.Png);
                data.Position=0;
                return Texture2D.FromFile(device,data);
            }
        }

        private static Rectangle Place(int cx, int cy, int x, int y, int w, int h, float scale)
        {
            return new Rectangle(cx + (int)Math.Round(x*scale), cy + (int)Math.Round(y*scale),
                (int)Math.Round(w*scale),(int)Math.Round(h*scale));
        }

        internal static void Draw(GraphicsDevice device, SpriteBatch sprites, Texture2D atlas, int node)
        {
            if (node < -1 || node == 0 || node > 39) return;
            if (node == -1) node = 0;
            if (sheet == null || sheet.IsDisposed || sheet.GraphicsDevice != device)
            {
                Dispose();
                sheet = Make(device);
            }
            int cx = device.Viewport.Width/2, cy = device.Viewport.Height/2;
            float scale = Math.Min(cx/565f,cy/360f);
            if (!SpellChain.Final(node))
            {
                for (int i=0; i<3; ++i)
                {
                    Rectangle dst = Place(cx,cy, (i-1)*181-W/2, (i==1 ? -91 : 0)-H/2, W,H,scale);
                    sprites.Draw(sheet,dst,Option(SpellChain.Next(node,i)),Color.White);
                }
            }
            if (node == 0) return;
            int top = SpellChain.Final(node) ? 58 : 78;
            sprites.Draw(sheet,Place(cx,cy,-InfoW/2,top,InfoW,InfoH,scale),Info(node),Color.White);
            if (atlas == null || atlas.IsDisposed) return;
            int packed = SpellChain.At(node).Target;
            int count = SpellSlots.Count(packed);
            for (int i=0;i<count;++i)
            {
                int tile = SpellSlots.Tile(packed,i);
                Rectangle icon = new Rectangle(50*(tile%5),156+49*(tile/5),50,49);
                if (icon.Bottom <= atlas.Height && icon.Right <= atlas.Width)
                    sprites.Draw(atlas,Place(cx,cy,InfoW/2-14-(count-i)*27,top+6,25,25,scale),icon,Color.White);
            }
        }
    }
}
