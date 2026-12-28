// FPS-only readout for the local wizard. GDI resources are used only when
// creating the small sprite atlas. The render loop reads the native counters.
using System;
using System.IO;
using Gdi = System.Drawing;
using Gdi2 = System.Drawing.Drawing2D;
using Magicka.GameLogic.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MagickaFirstPerson
{
    internal static class CombatHud
    {
        private static Texture2D sheet;
        private static GraphicsDevice owner;
        private static bool failed;
        private static readonly Magicka.StatusEffects[] effects = {
            Magicka.StatusEffects.Burning, Magicka.StatusEffects.Poisoned, Magicka.StatusEffects.Frozen,
            Magicka.StatusEffects.Bleeding, Magicka.StatusEffects.Wet, Magicka.StatusEffects.Cold,
            Magicka.StatusEffects.Greased, Magicka.StatusEffects.Steamed
        };
        private static readonly string[] labels = {
            "Горение", "Яд", "Заморозка", "Кровотечение", "Вода", "Холод", "Масло", "Пар"
        };

        private static void Frame(Gdi.Graphics g, int y, bool shield)
        {
            using (Gdi.Pen rim = new Gdi.Pen(Gdi.Color.FromArgb(210,172,105), 1.5f))
            using (Gdi.SolidBrush well = new Gdi.SolidBrush(Gdi.Color.FromArgb(244,24,16,15)))
            using (Gdi.SolidBrush jewel = new Gdi.SolidBrush(shield ?
                Gdi.Color.FromArgb(84,62,29) : Gdi.Color.FromArgb(122,22,32)))
            {
                g.FillRectangle(well, 14,y+3,205,26);
                g.DrawRectangle(rim, 16,y+5,201,22);
                g.FillEllipse(Gdi.Brushes.Black, 0,y,32,32);
                g.FillEllipse(jewel, 2,y+2,28,28);
                g.DrawEllipse(rim, 2,y+2,28,28);
                if (shield)
                {
                    Gdi.Point[] badge = {new Gdi.Point(9,y+10),new Gdi.Point(16,y+8),
                        new Gdi.Point(23,y+10),new Gdi.Point(22,y+18),new Gdi.Point(16,y+25),
                        new Gdi.Point(10,y+18)};
                    g.FillPolygon(Gdi.Brushes.Wheat, badge);
                }
                else
                {
                    g.FillRectangle(Gdi.Brushes.Ivory, 13,y+8,6,16);
                    g.FillRectangle(Gdi.Brushes.Ivory, 8,y+13,16,6);
                }
            }
        }

        // A single outward chevron in the unused space beside the status labels.
        private static void DamageGlyph(Gdi.Graphics g)
        {
            Gdi.Point[] shape = {
                new Gdi.Point(175,117),new Gdi.Point(200,101),
                new Gdi.Point(225,117),new Gdi.Point(200,111)
            };
            using (Gdi.Pen shade = new Gdi.Pen(Gdi.Color.FromArgb(245,36,13,9),3.6f))
            using (Gdi.Brush fill = new Gdi.SolidBrush(Gdi.Color.FromArgb(236,57,38)))
            using (Gdi.Pen rim = new Gdi.Pen(Gdi.Color.FromArgb(255,197,122),1.6f))
            {
                shade.LineJoin = Gdi2.LineJoin.Round;
                g.DrawPolygon(shade,shape);
                g.FillPolygon(fill,shape);
                g.DrawLine(rim,shape[0],shape[1]);
                g.DrawLine(rim,shape[1],shape[2]);
            }
        }

        private static Texture2D MakeSheet(GraphicsDevice device)
        {
            using (Gdi.Bitmap image = new Gdi.Bitmap(512, 688))
            using (Gdi.Graphics g = Gdi.Graphics.FromImage(image))
            using (Gdi.Font num = new Gdi.Font("Segoe UI", 17, Gdi.FontStyle.Bold, Gdi.GraphicsUnit.Pixel))
            using (Gdi.Font small = new Gdi.Font("Segoe UI", 15, Gdi.FontStyle.Bold, Gdi.GraphicsUnit.Pixel))
            using (Gdi.StringFormat center = new Gdi.StringFormat())
            using (Gdi.Brush panel = new Gdi.SolidBrush(Gdi.Color.FromArgb(225,27,19,17)))
            using (MemoryStream data = new MemoryStream())
            {
                g.ScaleTransform(2,2);
                g.SmoothingMode = Gdi2.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                center.Alignment = center.LineAlignment = Gdi.StringAlignment.Center;
                center.FormatFlags = Gdi.StringFormatFlags.NoWrap;
                Frame(g, 0, false);
                Frame(g, 34, true);
                DamageGlyph(g);
                for (int i=0; i<2; ++i)
                {
                    int x = 224+i*14;
                    using (Gdi.Brush fill = new Gdi2.LinearGradientBrush(new Gdi.Rectangle(x, 0, 12, 20),
                        i == 0 ? Gdi.Color.FromArgb(224,64,59) : Gdi.Color.FromArgb(214,176,77),
                        i == 0 ? Gdi.Color.FromArgb(128,12,23) : Gdi.Color.FromArgb(129,82,27), 90f))
                        g.FillRectangle(fill, x,0,12,20);
                    g.FillRectangle(i == 0 ? Gdi.Brushes.Salmon : Gdi.Brushes.Wheat, x,1,12,1);
                }
                const string glyphs = "0123456789/";
                for (int i=0; i<glyphs.Length; ++i)
                {
                    string glyph = glyphs[i].ToString();
                    int x = 8+16*i;
                    for (int dx=-1; dx<=1; ++dx)
                        for (int dy=-1; dy<=1; ++dy)
                            if (dx!=0 || dy!=0) g.DrawString(glyph,num,Gdi.Brushes.Black,x+dx,81+dy,center);
                    g.DrawString(glyph,num,Gdi.Brushes.Ivory,x,81,center);
                }
                for (int i=0; i<labels.Length; ++i)
                {
                    int y = 96+27*i;
                    g.FillRectangle(panel, 0,y,132,24);
                    g.DrawString(labels[i],small,i<4 ? Gdi.Brushes.LightSalmon : Gdi.Brushes.Wheat,66,y+12,center);
                }
                g.FillRectangle(panel, 0,314,174,24);
                g.DrawString("Невидимость",small,Gdi.Brushes.PaleTurquoise,61,326,center);
                g.DrawString("с",small,Gdi.Brushes.PaleTurquoise,158,326,center);
                image.Save(data, System.Drawing.Imaging.ImageFormat.Png);
                data.Position = 0;
                return Texture2D.FromFile(device, data);
            }
        }

        // All rectangles use the same rounded edges to keep the cropped fill
        // inside the frame even on small and non-widescreen monitors.
        private static void Part(SpriteBatch batch, float s, float x, float y, float w, float h,
            int left, int top, int width, int height)
        {
            int l=(int)Math.Round(x*s), t=(int)Math.Round(y*s);
            int r=(int)Math.Round((x+w)*s), b=(int)Math.Round((y+h)*s);
            if (r<=l || b<=t) return;
            batch.Draw(sheet, new Rectangle(l,t,r-l,b-t),
                new Rectangle(2*left,2*top,2*width,2*height),Color.White);
        }

        private static int Digits(int n)
        {
            int count=1;
            while (n>=10) { n/=10; ++count; }
            return count;
        }

        private static void Number(SpriteBatch batch, float s, int right, int y, int n)
        {
            do
            {
                right -= 10;
                Part(batch,s,right-3,y+3,16,26,16*(n%10),68,16,26);
                n/=10;
            } while (n>0);
        }

        // The game can cancel this buff before expiry. Read the local wizard's
        // own clock, which also follows pause and changes in game speed.
        internal static int InvisibleSeconds(float remaining)
        {
            if (!(remaining>0f) || float.IsInfinity(remaining)) return 0;
            return (int)Math.Ceiling(Math.Min(remaining,99f));
        }

        private static void Bar(SpriteBatch batch, float s, int y, float hp, float max, bool armor)
        {
            if (!(hp>=0 && max>0) || float.IsInfinity(hp) || float.IsInfinity(max)) return;
            int value=(int)Math.Ceiling(Math.Min(999999f,hp)), cap=(int)Math.Ceiling(Math.Min(999999f,max));
            Part(batch,s,20,y,220,32,0,armor?34:0,220,32);
            Part(batch,s,52,y+7,183*Math.Min(hp/max,1f),18,armor?240:226,1,8,18);
            int slash=144+5*(Digits(value)-Digits(cap));
            Number(batch,s,slash-8,y,value);
            Part(batch,s,slash-8,y+3,16,26,160,68,16,26);
            Number(batch,s,slash+8+10*Digits(cap),y,cap);
        }

        internal static void Draw(GraphicsDevice device, SpriteBatch sprites, Avatar avatar)
        {
            if (failed || avatar==null || avatar.Dead) return;
            try
            {
                if (sheet==null || sheet.IsDisposed || device!=owner)
                {
                    if (sheet!=null) sheet.Dispose();
                    sheet=MakeSheet(device);
                    owner=device;
                }
                float s=Math.Min(device.Viewport.Width/1120f,device.Viewport.Height/720f);
                Magicka.GameLogic.GameStates.PlayState state=avatar.PlayState;
                Magicka.GameLogic.Entities.Bosses.BossFight boss=state==null ? null : state.BossFight;
                // BossHealthBar uses fixed screen pixels (Y 8..32). Keep an 8 px gap.
                int hpY=18;
                if (s>0f && boss!=null && boss.IsRunning && !boss.Dead)
                {
                    // CountryDefense also draws the five houses below the health bar.
                    bool houses=state.Level!=null && state.Level.CurrentScene!=null &&
                        String.Equals(state.Level.CurrentScene.Name,"hl_s5bf",StringComparison.OrdinalIgnoreCase);
                    hpY=Math.Max(hpY,(int)Math.Ceiling((houses ? 100f : 40f)/s));
                }
                float angle;
                byte opacity;
                if (RuntimeHooks.DamageArrow(out angle,out opacity))
                {
                    float radius = device.Viewport.Height*.135f;
                    Vector2 centre = new Vector2(device.Viewport.Width*.5f + radius*(float)Math.Sin(angle),
                        device.Viewport.Height*.5f - radius*(float)Math.Cos(angle));
                    Color tint = Color.White;
                    tint.A = opacity;
                    sprites.Draw(sheet,centre,new Rectangle(342,194,116,48),tint,angle,
                        new Vector2(58,24),Math.Max(.21f,s*.5f),SpriteEffects.None,0f);
                }
                Bar(sprites,s,hpY,avatar.HitPoints,avatar.MaxHitPoints,false);
                int y=hpY+35;
                if (avatar.IsSelfShielded)
                {
                    Character.SelfShield shield=avatar.CurrentShield;
                    if (shield.Health>0 && shield.MaxHealth>0)
                    {
                        Bar(sprites,s,y,shield.Health,shield.MaxHealth,true);
                        y+=35;
                    }
                }
                int seconds=InvisibleSeconds(avatar.InvisibilityTimer);
                if (seconds>0)
                {
                    Part(sprites,s,26,y,174,24,0,314,174,24);
                    Number(sprites,s,26+147,y-4,seconds);
                    y+=26;
                }
                Magicka.StatusEffects active=avatar.CurrentStatusEffect;
                for (int i=0; i<effects.Length; ++i)
                    if ((active & effects[i])!=0)
                    {
                        Part(sprites,s,26,y,132,24,0,96+27*i,132,24);
                        y+=26;
                    }
            }
            catch (Exception ex)
            {
                failed=true;
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.log"),"Combat HUD: "+ex+Environment.NewLine); }
                catch { }
            }
        }
    }
}
