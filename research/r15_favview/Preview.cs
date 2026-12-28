using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
using Microsoft.Xna.Framework;
using G=System.Drawing;
using G2=System.Drawing.Drawing2D;
using MagickaFirstPerson;
namespace Sim
{
    internal enum Color {White}
    internal enum SpriteEffects {None}
    internal class GraphicsDevice { internal Rectangle Viewport; }
    internal class Texture2D : IDisposable
    {
        internal GraphicsDevice GraphicsDevice;
        internal G.Bitmap Image;
        internal bool IsDisposed;
        internal int Width { get {return Image.Width;} }
        internal int Height { get {return Image.Height;} }
        internal static int Created;
        public void Dispose(){ if(!IsDisposed) Image.Dispose(); IsDisposed=true; }
        internal static Texture2D FromFile(GraphicsDevice device,MemoryStream data)
        {
            Created++;
            using (G.Bitmap source=new G.Bitmap(data)) return new Texture2D{Image=new G.Bitmap(source),GraphicsDevice=device};
        }
        internal static Texture2D Hud(GraphicsDevice device,string path)
        {
            object texture=typeof(XnbTextureDecode).GetMethod("ReadTexture",BindingFlags.Static|BindingFlags.NonPublic)
                .Invoke(null,new object[]{path});
            int fmt=(int)texture.GetType().GetField("Format").GetValue(texture);
            XnbTextureDecode.Mip mip=((List<XnbTextureDecode.Mip>)texture.GetType().GetField("Mips").GetValue(texture))[0];
            // XNA 3.1 Color on Windows is already BGRA in this D3D9 XNB.
            if(XnbTextureDecode.SurfaceFormatName(fmt)!="Color") throw new InvalidDataException("HUD format");
            byte[] data=mip.Data;
            var image=new G.Bitmap(mip.Width,mip.Height,G.Imaging.PixelFormat.Format32bppArgb);
            var view=image.LockBits(new G.Rectangle(0,0,mip.Width,mip.Height),G.Imaging.ImageLockMode.WriteOnly,G.Imaging.PixelFormat.Format32bppArgb);
            Marshal.Copy(data,0,view.Scan0,data.Length);
            image.UnlockBits(view);
            return new Texture2D{Image=image,GraphicsDevice=device};
        }
    }
    internal class SpriteBatch
    {
        public Texture2D native;
        public G.Graphics g;
        public int w,h,rows,labels,rotated,draws;
        public int active=-1;
        public bool bad;
        public List<int> icons=new List<int>();
        public int bottom=0;
        public void Rect(Texture2D t,Rectangle dst,Rectangle src)
        {
            if(g==null)return;
            g.DrawImage(t.Image,new G.Rectangle(dst.X,dst.Y,dst.Width,dst.Height),src.X,src.Y,src.Width,src.Height,G.GraphicsUnit.Pixel);
        }
        public void Draw(Texture2D t,Rectangle dst,Rectangle src,Color tint)
        {
            draws++;
            if(t.IsDisposed || src.X<0 || src.Y<0 || src.Right>t.Width || src.Bottom>t.Height) bad=true;
            if(dst.X<0 || dst.Y<0 || dst.Right>w || dst.Bottom>h) bad=true;
            if(src.Width==920){
                labels++;
                if (dst.Y<.82*h || Math.Abs((dst.Y+dst.Height*.5)-h*.89)>1.1)bad=true;
            }
            else {
                if(dst.Bottom>.74*h)bad=true;
                bottom=Math.Max(dst.Bottom,bottom);
            }
            if(src.Width==568){
                if(src.Y==720) active=rows;
                float px=dst.Center.X-w*.5f,py=dst.Center.Y-h*.425f;
                if((rows==0&&py>=0)||(rows==1&&px<=0)||(rows==2&&py<=0)||(rows==3&&px>=0))bad=true;
                rows++;
            }
            if(t==native){
                if(src.Width!=50 || src.Height!=49 || src.X%50!=0 || (src.Y-156)%49!=0)bad=true;
                icons.Add(src.X/50+(src.Y-156)/49*5);
            }
            Rect(t,dst,src);
        }
        public void Draw(Texture2D t,Vector2 c,Rectangle src,Color tint,float rad,Vector2 origin,float scale,SpriteEffects effect,float depth)
        {
            rotated++;
            if (g==null)return;
            var state=g.Save();
            g.TranslateTransform(c.X,c.Y);
            g.RotateTransform(MathHelper.ToDegrees(rad));
            g.ScaleTransform(scale,scale);
            Rect(t,new Rectangle(-(int)origin.X,-(int)origin.Y,src.Width,src.Height),src);
            g.Restore(state);
        }
    }
    internal static class FavoritePreview
    {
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
                for (int i=0; i<=5; ++i)
                    g.DrawString(i.ToString()+"/5",font,ivory,i*58+29,156,center);
                for (int i=1; i<=5; ++i) MakeWeaponPlate(g,i);
                image.Save(data,G.Imaging.ImageFormat.Png);
                data.Position=0;
                return Texture2D.FromFile(device,data);
            }
        }


        static int Encode(params int[] tiles){
            int packed=0;
            for(int j=0;j<tiles.Length;j++) packed=SpellSlots.Append(packed,j,1<<tiles[j]);
            return packed;
        }
        static readonly int[] saved={Encode(8,8,4,5,7),Encode(0,3,3),Encode(1,2,6,9),Encode(7,4)};
        static readonly int[] full={Encode(8,8,4,5,7),Encode(0,3,3,3,3),Encode(9,9,4,5,5),Encode(7,2,2,2,2)};
        static void Check(bool yes,string what){if(!yes)throw new InvalidDataException(what);}
        static void Panel(SpriteBatch batch,Texture2D plate,bool write)
        {
            int x,y;
            float s=SpellSlots.Layout(batch.w,batch.h,out x,out y);
            batch.Rect(plate,new Rectangle(x,y,(int)Math.Round(352*s),(int)Math.Round(60*s)),new Rectangle(0,0,704,120));
            int n=write?5:0;
            for(int j=0;j<5;j++) {
                int px=x+(int)Math.Round((33+56*j)*s),py=y+(int)Math.Round(30*s);
                int tile=SpellSlots.Tile(saved[0],j), d=(int)Math.Round(52*s);
                if(write)batch.Rect(batch.native,new Rectangle(px-d/2,py-d/2,d,d),new Rectangle(50*(tile%5),156+49*(tile/5),50,49));
                d=(int)Math.Round(60*s);
                if(write||j==0)batch.Rect(plate,new Rectangle(px-d/2,py-d/2,d,d),new Rectangle(write?0:240,128,120,120));
            }
            batch.Rect(plate,new Rectangle(x+(int)Math.Round(279*s),y+(int)Math.Round(10*s),(int)Math.Round(58*s),(int)Math.Round(40*s)),new Rectangle(n*116,272,116,80));
        }
        static void Render(GraphicsDevice device,Texture2D hud,Texture2D plate,int w,int h,string file,int state,int[] favorites,bool missing)
        {
            using(var image=new G.Bitmap(w,h))
            using(var g=G.Graphics.FromImage(image))
            using(var bg=new G2.LinearGradientBrush(new G.Rectangle(0,0,w,h),G.Color.FromArgb(110,153,160),G.Color.FromArgb(68,51,48),78f))
            {
                g.InterpolationMode=G2.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=G2.PixelOffsetMode.Half;
                g.FillRectangle(bg,0,0,w,h);
                device.Viewport=new Rectangle(0,0,w,h);
                var b=new SpriteBatch{g=g,native=hud,w=w,h=h};
                Panel(b,plate,(state&8)!=0);
                FavoriteView.Draw(device,b,missing?null:hud,state,favorites);
                Check(!b.bad&&b.labels==1,"overlay size "+file);
                image.Save(file+".png",G.Imaging.ImageFormat.Png);
                Console.WriteLine(file+".png "+w+"x"+h+" icons="+b.icons.Count+" bottom="+b.bottom+" / "+h+" active="+b.active);
            }
        }
        static int Main(string[] args)
        {
            try {
                var dev=new GraphicsDevice();
                using(var hud=Texture2D.Hud(dev,args[0]))
                using(var plate=Make(dev)){
                    Render(dev,hud,plate,1280,720,"favorite",2,saved,false);
                    Render(dev,hud,plate,742,418,"select",3,full,false);
                    Render(dev,hud,plate,800,450,"write",9,new int[]{saved[0],0,saved[1],0},false);
                    Render(dev,hud,plate,800,600,"neutral",1,saved,false);
                    Render(dev,hud,plate,742,418,"down",4,saved,false);
                    Render(dev,hud,plate,742,418,"left",5,new int[4],false);
                    Render(dev,hud,plate,742,418,"fallback",13,saved,true);
                    int n=0;
                    foreach(int h in new int[]{240,360,418,450,480,600,720,768,900,1080,1440,2160})
                    foreach(float aspect in new float[]{4f/3,1.6f,16f/9,21f/9,32f/9}) {
                       int w=(int)Math.Round(h*aspect);
                       dev.Viewport=new Rectangle(0,0,w,h);
                       foreach(int state in new int[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15}){
                          var b=new SpriteBatch{native=hud,w=w,h=h};
                          int dir=(state&7)-2;
                          FavoriteView.Draw(dev,b,hud,state,saved);
                          bool valid=(dir>=-1 && dir<4);
                          Check(!b.bad && b.rows==(valid?4:0) && b.active==(valid?dir:-1) && b.labels==(valid?1:0),"regions");
                          Check(b.rotated==(valid&&dir>=0&&(state&8)==0?1:0),"highlight");
                          Check(string.Join(",",b.icons.ToArray())==(valid?"8,8,4,5,7,0,3,3,1,2,6,9,7,4":""),"live slots");
                          n++;
                       }
                    }
                    Check(Texture2D.Created==2,"per-frame allocation");
                    FavoriteView.Dispose();
                    FavoriteView.Draw(dev,new SpriteBatch{w=dev.Viewport.Width,h=dev.Viewport.Height},null,1,null);
                    Check(Texture2D.Created==3,"resource reload");
                    FavoriteView.Dispose();
                    Console.WriteLine("OK "+n+" geometry and state cases, all 10 atlas cells, blank/fallback slots, one sheet and dispose/reload");
                }
                return 0;
            }catch(Exception ex){Console.WriteLine(ex.ToString());return 2;}
        }
    }
}

