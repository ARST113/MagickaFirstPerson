using System;
using System.IO;
using G = System.Drawing;
using G2 = System.Drawing.Drawing2D;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MagickaFirstPerson
{
    // One cached sheet of original ornament and type. Each recipe stays
    // horizontal and reads left to right, regardless of its compass point.
    internal static class FavoriteView
    {
        private static Texture2D sheet;
        private static bool failed;

        internal static void Dispose()
        {
            if (sheet != null) sheet.Dispose();
            sheet = null;
            failed = false;
        }

        private static G.Color Rgb(int rgb)
        {
            return G.Color.FromArgb(unchecked((int)0xFF000000) | rgb);
        }

        private static G2.LinearGradientBrush Shade(int y, int h, int top, int bottom)
        {
            return new G2.LinearGradientBrush(new G.Rectangle(0,y,2,h),Rgb(top),Rgb(bottom),90f);
        }

        private static void Gem(G.Graphics g, G.Brush ink, float x, float y, float w, float h)
        {
            g.FillPolygon(ink,new G.PointF[] {new G.PointF(x-w,y),new G.PointF(x,y-h),
                new G.PointF(x+w,y),new G.PointF(x,y+h)});
        }

        // Two separate inlays on each tray leave the middle free for live icons.
        private static void Tray(G.Graphics g, int y, bool hot)
        {
            G2.GraphicsState old = g.Save();
            g.TranslateTransform(0,y);
            G.Point[] path = { new G.Point(4,35), new G.Point(15,13), new G.Point(33,5),
                new G.Point(251,5), new G.Point(269,13), new G.Point(280,35),
                new G.Point(269,57),new G.Point(251,65),new G.Point(33,65),new G.Point(15,57) };
            using (G.Brush body = Shade(3,64,hot ? 0x7B4517 : 0x33262A,hot ? 0x321806 : 0x151219))
            using (G.Brush edge = Shade(2,66,hot ? 0xFFF9C5 : 0xE2B775,hot ? 0xF9B242 : 0x92623A))
            using (G.Pen rim = new G.Pen(edge,hot ? 3f : 1.8f))
            using (G.Pen dark = new G.Pen(Rgb(0x0C0911),5f))
            using (G.Pen seam = new G.Pen(hot ? Rgb(0xEBA044) : Rgb(0x7B5436),1f))
            {
                g.DrawPolygon(dark,path);
                g.FillPolygon(body,path);
                g.DrawPolygon(rim,path);
                g.DrawLine(seam,31,9,253,9);
                g.DrawLine(seam,31,61,253,61);
                Gem(g,edge,13,35,3.8f,8);
                Gem(g,edge,271,35,3.8f,8);
            }
            g.Restore(old);
        }

        private static void Paint(G.Graphics g)
        {
            g.ScaleTransform(2f,2f);
            g.SmoothingMode = G2.SmoothingMode.AntiAlias;
            g.TextRenderingHint = G.Text.TextRenderingHint.AntiAliasGridFit;
            using (G.StringFormat center = new G.StringFormat())
            using (G.Font title = new G.Font("Georgia",21,G.FontStyle.Bold,G.GraphicsUnit.Pixel))
            using (G.Font key = new G.Font("Georgia",33,G.FontStyle.Bold,G.GraphicsUnit.Pixel))
            using (G.Font text = new G.Font("Segoe UI",20,G.FontStyle.Bold,G.GraphicsUnit.Pixel))
            using (G.Brush brass = Shade(2,286,0xF6D398,0x94613A))
            using (G.Brush disk = Shade(0,290,0x30252D,0x13121C))
            using (G.Brush amber = Shade(0,95,0xA35816,0x432207))
            using (G.Brush gold = Shade(10,58,0xFFF7B6,0xEEA135))
            using (G.Brush ivory = new G.SolidBrush(Rgb(0xFFF0CB)))
            using (G.Brush sun = new G.SolidBrush(Rgb(0xFFD477)))
            using (G.Brush muted = new G.SolidBrush(Rgb(0xCCB399)))
            using (G.Brush well = new G.SolidBrush(Rgb(0x17121B)))
            using (G.Brush dark = new G.SolidBrush(Rgb(0x2F1808)))
            using (G.Pen rim = new G.Pen(brass,2f))
            using (G.Pen line = new G.Pen(Rgb(0x856042),1.25f))
            using (G.Pen bright = new G.Pen(sun,2f))
            using (G.Pen shade = new G.Pen(Rgb(0x0C0911),5f))
            {
                center.Alignment = center.LineAlignment = G.StringAlignment.Center;
                center.FormatFlags = G.StringFormatFlags.NoWrap;
                g.DrawEllipse(shade,5,5,280,280);
                g.FillEllipse(disk,5,5,280,280);
                g.DrawEllipse(rim,5,5,280,280);
                g.DrawEllipse(line,11,11,268,268);
                g.DrawEllipse(line,68,68,154,154);
                g.FillEllipse(well,73,73,144,144);
                g.DrawEllipse(rim,73,73,144,144);
                for (int i=0; i<4; i++)
                {
                    G2.GraphicsState old = g.Save();
                    g.TranslateTransform(145,145);
                    g.RotateTransform(45+90*i);
                    g.DrawLine(line,0,-134,0,-78);
                    Gem(g,brass,0,-109,6,13);
                    Gem(g,well,0,-109,2,6);
                    for (int k=-5; k<=5; k++)
                    {
                        double a=k*Math.PI/45;
                        float x=(float)Math.Sin(a), y=-(float)Math.Cos(a);
                        int r = (k%5==0) ? 124 : 129;
                        g.DrawLine(line,r*x,r*y,134*x,134*y);
                    }
                    g.Restore(old);
                }
                // A compass star and two flecks above the serif title.
                Gem(g,sun,145,111,5,18);
                Gem(g,sun,145,111,16,5);
                Gem(g,ivory,145,111,3,7);
                Gem(g,brass,119,111,2,4);
                Gem(g,brass,171,111,2,4);
                g.DrawString("Избранное",title,ivory,145,146,center);
                g.DrawLine(line,116,178,135,178);
                g.DrawLine(line,155,178,174,178);
                Gem(g,brass,145,178,5,5);

                // Draw the active quadrant once. SpriteBatch rotates it about
                // the compass origin. A separate upright letter sits over it.
                using (G2.GraphicsPath wedge = new G2.GraphicsPath())
                {
                    wedge.AddArc(264,5,280,280,231,78);
                    wedge.AddArc(327,68,154,154,309,-78);
                    wedge.CloseFigure();
                    g.FillPath(amber,wedge);
                    g.DrawPath(bright,wedge);
                    g.DrawArc(line,270,11,268,268,233,74);
                }
                g.FillEllipse(gold,377,12,54,54);
                g.DrawEllipse(bright,377,12,54,54);
                g.DrawEllipse(line,381,16,46,46);
                const string letters="TYHJ";
                for (int i=0; i<4; ++i)
                {
                    int x=145+106*Dx(i), y=145+106*Dy(i);
                    g.FillEllipse(well,x-26,y-26,52,52);
                    g.DrawEllipse(rim,x-26,y-26,52,52);
                    g.DrawEllipse(line,x-22,y-22,44,44);
                    g.DrawString(letters[i].ToString(),key,ivory,x,y+1,center);
                    g.DrawString(letters[i].ToString(),key,dark,323+54*i,132,center);
                }

                for (int i=0; i<2; ++i)
                {
                    int x=323+54*i;
                    g.FillEllipse(well,x-24,161,48,48);
                    g.DrawEllipse(i==1 ? bright : line,x-24,161,48,48);
                }
                g.DrawString("Пусто",text,muted,457,184,center);
                g.FillEllipse(well,329,213,122,44);
                g.DrawString("Запись",text,sun,390,233,center);

                // Text fallback for the short interval before the HUD atlas loads.
                const string symbols="ЗВХОМАЖЩЛП";
                for (int i=0; i<10; i++)
                    g.DrawString(symbols[i].ToString(),text,ivory,315+42*(i%5),282+42*(i/5),center);

                Tray(g,290,false);
                Tray(g,360,true);
                using (G.Brush banner = new G.SolidBrush(G.Color.FromArgb(235,17,13,19)))
                {
                    for (int i=0; i<2; i++)
                    {
                        int y=450+41*i;
                        G.Point[] ribbon={ new G.Point(4,y), new G.Point(21,y-17),
                            new G.Point(439,y-17), new G.Point(456,y),
                            new G.Point(439,y+17), new G.Point(21,y+17) };
                        g.FillPolygon(banner,ribbon);
                        g.DrawPolygon(line,ribbon);
                        g.DrawString(i==1 ? "Для записи нажмите T, Y, H или J" :
                            "Отпустите для выбора   •   ПКМ  Отмена",text,i==1 ? sun : ivory,230,y-1,center);
                    }
                }
            }
        }

        private static Texture2D Make(GraphicsDevice device)
        {
            using (G.Bitmap image = new G.Bitmap(1024,1024))
            using (G.Graphics g = G.Graphics.FromImage(image))
            using (MemoryStream data = new MemoryStream())
            {
                Paint(g);
                image.Save(data,G.Imaging.ImageFormat.Png);
                data.Position=0;
                return Texture2D.FromFile(device,data);
            }
        }

        private static int Dx(int i) { return i==1 ? 1 : i==3 ? -1 : 0; }
        private static int Dy(int i) { return i==0 ? -1 : i==2 ? 1 : 0; }

        private static Rectangle Box(float x,float y,float width,float height,float scale)
        {
            int w=Math.Max(1,(int)Math.Round(width*scale));
            int h=Math.Max(1,(int)Math.Round(height*scale));
            return new Rectangle((int)Math.Round(x-w*.5f),(int)Math.Round(y-h*.5f),w,h);
        }

        private static Rectangle Cell(int x,int y,int w,int h)
        {
            return new Rectangle(x*2,y*2,w*2,h*2);
        }

        internal static void Draw(GraphicsDevice device, SpriteBatch sprites, Texture2D atlas, int view, int[] favorites)
        {
            int state=view&7;
            if (failed || state<1 || state>5 || device==null || sprites==null) return;
            try
            {
                if (sheet==null || sheet.IsDisposed || sheet.GraphicsDevice!=device)
                {
                    Dispose();
                    sheet=Make(device);
                }
                float w=device.Viewport.Width, h=device.Viewport.Height;
                float scale=Math.Min(w/912f,h/750f);
                float cx=w*.5f,cy=h*.425f;
                bool writing=(view&8)!=0;
                int aim=state-2;
                bool live=atlas!=null && !atlas.IsDisposed && atlas.GraphicsDevice==device &&
                    atlas.Width>=250 && atlas.Height>=254;
                sprites.Draw(sheet,Box(cx,cy,290,290,scale),Cell(0,0,290,290),Color.White);
                if (aim>=0 && !writing)
                {
                    sprites.Draw(sheet,new Vector2(cx,cy),Cell(296,0,216,104),Color.White,
                        aim*MathHelper.PiOver2,new Vector2(216,290),scale*.5f,SpriteEffects.None,0f);
                    sprites.Draw(sheet,Box(cx+106*Dx(aim)*scale,cy+106*Dy(aim)*scale,54,54,scale),
                        Cell(296+54*aim,104,54,54),Color.White);
                }
                if (writing)
                    sprites.Draw(sheet,Box(cx,cy+33*scale,110,40,scale),Cell(335,213,110,40),Color.White);

                for (int i=0; i<4; ++i)
                {
                    int packed=favorites!=null && favorites.Length>i ? favorites[i] : 0;
                    int n=SpellSlots.Count(packed);
                    if (n>5) n=0;
                    bool hot=aim==i;
                    float x=cx+289*Dx(i)*scale, y=cy+183*Dy(i)*scale;
                    sprites.Draw(sheet,Box(x,y,284,70,scale),Cell(0,hot ? 360 : 290,284,70),Color.White);
                    if (n==0)
                        sprites.Draw(sheet,Box(x,y,94,48,scale),Cell(410,160,94,48),Color.White);
                    for (int j=0; j<n; ++j)
                    {
                        int tile=SpellSlots.Tile(packed,j);
                        if (tile<0 || tile>=10) continue;
                        float px=x+(j-(n-1)*.5f)*49*scale;
                        sprites.Draw(sheet,Box(px,y,54,54,scale),Cell(hot ? 350 : 296,158,54,54),Color.White);
                        if (live)
                        {
                            int d=hot ? 50 : 47;
                            sprites.Draw(atlas,Box(px,y,d,d,scale),
                                new Rectangle(50*(tile%5),156+49*(tile/5),50,49),Color.White);
                        }
                        else sprites.Draw(sheet,Box(px,y,42,42,scale),Cell(294+42*(tile%5),
                            261+42*(tile/5),42,42),Color.White);
                    }
                }
                sprites.Draw(sheet,Box(cx,h*.89f,460,40,scale),Cell(0,writing ? 471 : 430,460,40),Color.White);
            }
            catch (Exception ex)
            {
                failed=true;
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.log"),"Favorites: "+ex+Environment.NewLine); }
                catch { }
            }
        }
    }
}
