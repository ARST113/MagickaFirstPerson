using System;
using System.IO;
using G = System.Drawing;
using G2 = System.Drawing.Drawing2D;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.Entities.CharacterStates;
using Magicka.GameLogic.Entities.Items;
using Magicka.GameLogic.Spells;
using Magicka.GameLogic.Spells.SpellEffects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MagickaFirstPerson
{
    internal static class SpellQueueView
    {
        private static Texture2D plate;
        private static bool failed;
        private static volatile WeakReference caster;
        private static volatile int committed;
        private static readonly int[] pulse = new int[5];
        private static int previous;

        // Game thread, before Avatar.CombineSpell clears the native queue.
        // Never hold a reference to a level across transitions.
        internal static void Capture(Avatar avatar)
        {
            committed = 0;
            try
            {
                int value = Snapshot(avatar.SpellQueue);
                if (value <= 0) return;
                WeakReference current = caster;
                if (current == null || !Object.ReferenceEquals(current.Target, avatar))
                    caster = new WeakReference(avatar);
                committed = value;
            }
            catch (Exception) { committed = 0; }
        }

        // A transient read interrupted by a cast/merge must not manufacture a
        // new slot. The next frame will sample the resolved list again.
        internal static int Snapshot(Magicka.StaticList<Spell> slots)
        {
            if (slots == null) return 0;
            int n = slots.Count, packed = 0;
            if (n < 0 || n > 5) return -1;
            try
            {
                for (int i=0; i<n; ++i)
                {
                    packed = SpellSlots.Append(packed, i, (int)slots[i].Element);
                    if (packed < 0) return -1;
                }
                if (slots.Count != n) return -1;
                for (int i=0; i<n; ++i)
                    if ((int)slots[i].Element != 1 << SpellSlots.Tile(packed,i)) return -1;
                return slots.Count == n ? packed : -1;
            }
            catch (IndexOutOfRangeException) { return -1; }
            catch (ArgumentOutOfRangeException) { return -1; }
        }

        // A weapon can be charged by other spells, dropped, or emptied.
        // Never infer its state from clicks or cast type.
        private static int WeaponSnapshot(Avatar avatar)
        {
            Attachment[] gear = avatar.Equipment;
            if (gear == null || gear.Length == 0) return 0;
            Attachment hand = gear[0];
            Item item = hand == null ? null : hand.Item;
            if (item == null || !item.SpellCharged) return 0;
            Magicka.StaticList<Spell> slots = item.SpellList;
            int packed = Snapshot(slots);
            return packed > 0 && item.SpellCharged && Object.ReferenceEquals(item.SpellList,slots) &&
                Object.ReferenceEquals(avatar.Equipment,gear) && Object.ReferenceEquals(gear[0],hand) &&
                Object.ReferenceEquals(hand.Item,item) ? packed : 0;
        }

        private static bool Holding(Avatar avatar)
        {
            WeakReference current = caster;
            if (current == null || !Object.ReferenceEquals(current.Target, avatar)) return false;
            CastType cast = avatar.CastType;
            SpellEffect effect = avatar.CurrentSpell;
            return (cast == CastType.Force || cast == CastType.Area) &&
                avatar.CastButton(cast) && (avatar.CurrentState is ChargeState ||
                (avatar.CurrentState is CastState && (effect == null || effect.Active)));
        }

        internal static void Dispose()
        {
            if (plate != null) plate.Dispose();
            plate = null;
            previous = 0;
            failed = false;
        }

        private const int WeaponTop = 200;
        private static void MakeWeaponPlate(G.Graphics g, int count)
        {
            G2.GraphicsState previousState = g.Save();
            g.TranslateTransform(0,WeaponTop+(count-1)*60);
            int w = SpellSlots.WeaponWidth(count);
            G.Point[] frame = {
                new G.Point(3,30), new G.Point(18,5), new G.Point(w-20,5),
                new G.Point(w-9,11), new G.Point(w-3,30), new G.Point(w-9,49),
                new G.Point(w-20,55), new G.Point(18,55)
            };
            using (G2.LinearGradientBrush body = new G2.LinearGradientBrush(
                new G.Rectangle(0,0,w,60), G.Color.FromArgb(239,47,45,73), G.Color.FromArgb(237,10,11,24),90f))
            using (G.Pen shadow = new G.Pen(G.Color.FromArgb(218,8,7,17),4f))
            using (G.Pen rim = new G.Pen(G.Color.FromArgb(186,191,236),1.4f))
            using (G.Pen silver = new G.Pen(G.Color.FromArgb(199,226,255),1.6f))
            using (G.Brush bevel = new G.SolidBrush(G.Color.FromArgb(137,170,216)))
            using (G.Pen handle = new G.Pen(G.Color.FromArgb(161,99,47),5f))
            using (G.Pen guard = new G.Pen(G.Color.FromArgb(255,209,124),3f))
            {
                g.DrawPolygon(shadow,frame);
                g.FillPolygon(body,frame);
                g.DrawPolygon(rim,frame);
                g.DrawLine(handle,16,45,25,36);
                g.FillPolygon(bevel,new G.Point[] {new G.Point(20,33),new G.Point(39,14),
                    new G.Point(49,12),new G.Point(47,22),new G.Point(28,41)});
                g.FillPolygon(G.Brushes.AliceBlue,new G.Point[] {new G.Point(20,33),
                    new G.Point(39,14),new G.Point(49,12),new G.Point(24,37)});
                g.DrawLine(guard,15,28,33,46);
                g.FillEllipse(G.Brushes.Wheat,13,42,6,6);
                for (int i=0; i<count; ++i)
                    g.DrawEllipse(silver,62+48*i,8,44,44);
            }
            g.Restore(previousState);
        }

        // The small plate, counter and rings are rendered once, at 2x.
        // Element artwork always comes from the live game's HUD atlas.
        private static Texture2D Make(GraphicsDevice device)
        {
            using (G.Bitmap image = new G.Bitmap(SpellSlots.Width*2, 1024))
            using (G.Graphics g = G.Graphics.FromImage(image))
            using (G.Font font = new G.Font("Segoe UI", 21, G.FontStyle.Bold, G.GraphicsUnit.Pixel))
            using (G.StringFormat center = new G.StringFormat())
            using (G2.LinearGradientBrush metal = new G2.LinearGradientBrush(
                new G.Rectangle(0,0,352,60), G.Color.FromArgb(245,209,144), G.Color.FromArgb(130,92,55), 90f))
            using (G2.LinearGradientBrush backing = new G2.LinearGradientBrush(
                new G.Rectangle(0,0,352,60), G.Color.FromArgb(233,42,33,27), G.Color.FromArgb(235,12,10,12),90f))
            using (G.Pen rim = new G.Pen(metal,1.35f))
            using (G.Pen dark = new G.Pen(G.Color.FromArgb(220,9,6,7),3.7f))
            using (G.Pen dull = new G.Pen(G.Color.FromArgb(193,129,99,66),1.35f))
            using (G.Pen gold = new G.Pen(G.Color.FromArgb(252,213,122),2.1f))
            using (G.Pen blue = new G.Pen(G.Color.FromArgb(136,226,255),2f))
            using (G.Brush mark = new G.SolidBrush(G.Color.FromArgb(193,129,99,66)))
            using (G.Brush well = new G.SolidBrush(G.Color.FromArgb(202,12,10,13)))
            using (G.Brush ivory = new G.SolidBrush(G.Color.FromArgb(255,235,184)))
            using (MemoryStream data = new MemoryStream())
            {
                g.ScaleTransform(2,2);
                g.SmoothingMode = G2.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                center.Alignment = center.LineAlignment = G.StringAlignment.Center;
                center.FormatFlags = G.StringFormatFlags.NoWrap;
                G.Point[] contour = {
                    new G.Point(3,30), new G.Point(14,7), new G.Point(30,3),
                    new G.Point(258,3), new G.Point(277,7), new G.Point(322,7),
                    new G.Point(348,30), new G.Point(322,53), new G.Point(277,53),
                    new G.Point(258,57), new G.Point(30,57), new G.Point(14,53)
                };
                g.DrawPolygon(dark,contour);
                g.FillPolygon(backing,contour);
                g.DrawPolygon(rim,contour);
                for (int i=0; i<5; ++i)
                {
                    int cx=33+i*56;
                    g.FillEllipse(well,cx-24,6,48,48);
                    g.DrawEllipse(dull,cx-24,6,48,48);
                    G.Point[] diamond = { new G.Point(cx,26), new G.Point(cx+4,30),
                        new G.Point(cx,34), new G.Point(cx-4,30) };
                    g.FillPolygon(mark,diamond);
                }
                g.DrawLine(dull,280,14,280,46);
                g.DrawEllipse(gold,5,69,50,50);
                g.DrawEllipse(blue,65,69,50,50);
                g.DrawEllipse(dull,126,70,48,48);
                g.FillPolygon(ivory,new G.Point[] { new G.Point(144,70), new G.Point(156,70),
                    new G.Point(150,76) });
                for (int i=1; i<=5; ++i)
                    g.DrawString(i.ToString()+"/5",font,ivory,i*58+29,156,center);
                for (int i=1; i<=5; ++i) MakeWeaponPlate(g,i);
                image.Save(data,G.Imaging.ImageFormat.Png);
                data.Position=0;
                return Texture2D.FromFile(device,data);
            }
        }

        private static void DrawWeapon(GraphicsDevice device, SpriteBatch sprites, Texture2D atlas, int packed, bool footer, bool pickup)
        {
            int n = SpellSlots.Count(packed);
            if (n == 0) return;
            int x,y;
            float scale = SpellSlots.WeaponLayout(device.Viewport.Width,device.Viewport.Height,footer,pickup,out x,out y);
            if (scale <= 0f) return;
            int width = SpellSlots.WeaponWidth(n);
            sprites.Draw(plate,new Rectangle(x,y,(int)Math.Round(width*scale),(int)Math.Round(60*scale)),
                new Rectangle(0,(WeaponTop+(n-1)*60)*2,width*2,120),Color.White);
            int side = (int)Math.Round(43*scale);
            int cy = y+(int)Math.Round(30*scale);
            for (int i=0; i<n; ++i)
            {
                int tile = SpellSlots.Tile(packed,i);
                int cx = x+(int)Math.Round((84+i*48)*scale);
                sprites.Draw(atlas,new Rectangle(cx-side/2,cy-side/2,side,side),
                    new Rectangle(50*(tile%5),156+49*(tile/5),50,49),Color.White);
            }
        }

        internal static void Draw(GraphicsDevice device, SpriteBatch sprites, Texture2D atlas, Avatar avatar, bool wheel)
        {
            if (failed || avatar == null || avatar.Dead || atlas == null || atlas.IsDisposed ||
                atlas.GraphicsDevice != device || atlas.Width < 250 || atlas.Height < 254) return;
            try
            {
                Magicka.GameLogic.Player player = avatar.Player;
                if (player == null || player.IsNetworkGamer || !Object.ReferenceEquals(player.Avatar,avatar) ||
                    player.IconRenderer == null) return;
                int live = Snapshot(avatar.SpellQueue);
                int saved = committed;
                bool held = live == 0 && saved > 0 && Holding(avatar);
                int packed = SpellSlots.VisibleQueue(live,saved,held);
                int weapon = WeaponSnapshot(avatar);
                if (packed == 0) previous = 0;
                if (packed == 0 && weapon == 0) return;
                bool footer = wheel || RuntimeHooks.FavoriteMenu != 0;
                bool pickup = player.ObtainedTextBox != null && player.ObtainedTextBox.Visible;
                if (plate == null || plate.IsDisposed || plate.GraphicsDevice != device)
                {
                    Dispose();
                    plate = Make(device);
                }
                if (weapon != 0) DrawWeapon(device,sprites,atlas,weapon,footer,pickup);
                if (packed == 0) return;
                int x,y;
                float scale = SpellSlots.Layout(device.Viewport.Width,device.Viewport.Height,footer,pickup,out x,out y);
                if (scale <= 0f) return;
                int count = SpellSlots.Count(packed);
                sprites.Draw(plate,new Rectangle(x,y,(int)Math.Round(SpellSlots.Width*scale),
                    (int)Math.Round(SpellSlots.Height*scale)),
                    new Rectangle(0,0,SpellSlots.Width*2,SpellSlots.Height*2),Color.White);
                int cy = y+(int)Math.Round(30*scale);
                int now = Environment.TickCount;
                for (int i=0; i<5; ++i)
                {
                    int cx = x+(int)Math.Round((33+i*56)*scale);
                    if (i < count)
                    {
                        int tile = SpellSlots.Tile(packed,i);
                        if (tile != SpellSlots.Tile(previous,i)) pulse[i]=now;
                        uint age = unchecked((uint)(now-pulse[i]));
                        int side = (int)Math.Round((age < 145u ? 52f+4f*(1f-age/145f) : 52f)*scale);
                        sprites.Draw(atlas,new Rectangle(cx-side/2,cy-side/2,side,side),
                            new Rectangle(50*(tile%5),156+49*(tile/5),50,49),Color.White);
                    }
                    if (i < count || (i == count && !held))
                    {
                        int ring = i == count ? 2 : held ? 1 : 0;
                        int d = (int)Math.Round(60*scale);
                        sprites.Draw(plate,new Rectangle(cx-d/2,cy-d/2,d,d),
                            new Rectangle(ring*120,128,120,120),Color.White);
                    }
                }
                int cw = (int)Math.Round(58*scale), ch = (int)Math.Round(40*scale);
                sprites.Draw(plate,new Rectangle(x+(int)Math.Round(279*scale),cy-ch/2,cw,ch),
                    new Rectangle(count*116,272,116,80),Color.White);
                previous = packed;
            }
            catch (Exception ex)
            {
                failed = true;
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.log"),"Spell HUD: "+ex+Environment.NewLine); }
                catch { }
            }
        }
    }
}
