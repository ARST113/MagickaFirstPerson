using System;
using Microsoft.Xna.Framework;

class RenderManager
{
    public static RenderManager Instance = new RenderManager();
    public Point ScreenSize;
}

class Layout
{
    static bool RenderActive, sRemapped;
            public static void AvoidSpellIcons(ref Vector2 position, Vector2 size,
            bool screen, bool named)
        {
            if (screen || !named || !RenderActive || !sRemapped) return;
            KeepSpeechClear(RenderManager.Instance.ScreenSize, size, ref position);
        }

        internal static void KeepSpeechClear(Point view, Vector2 size, ref Vector2 position)
        {
            // KeyboardHUD is in pixels, including the atlas and the glyph caps.
            // Reserve the entire box during its typing/growth animation.
            if (view.X <= 0 || view.Y <= 0 || size.X <= 0 || size.Y <= 0) return;
            float halfW = size.X * .5f + 16f, halfH = size.Y * .5f + 16f;
            float above = view.Y - 164f - halfH;
            float right = 278f + halfW;
            if (!(position.Y > above && position.X < right)) return;
            if (right + halfW <= view.X - (float)Math.Floor(view.X * .05f))
                position.X = right;
            else
                position.Y = Math.Max(halfH, above);
        }

    static int checks;
    static void Check(bool ok)
    {
        ++checks;
        if (!ok) throw new Exception("Test failed at " + checks);
    }

    static void Test(Point view, Vector2 size, Vector2 pixel)
    {
        RenderManager.Instance.ScreenSize = view;
        for (int i=0;i<16;++i)
        {
            RenderActive = (i & 1)==0;
            sRemapped = (i & 2)==0;
            Vector2 result = pixel;
            AvoidSpellIcons(ref result,size,(i&4)!=0,(i&8)==0);
            if (i!=0 || pixel.Y+size.Y*.5f+16 <= view.Y-164 ||
                pixel.X-size.X*.5f-16 >= 278)
            {
                Check(result==pixel);
                continue;
            }
            Check(result.Y+size.Y*.5f+16 <= view.Y-164 ||
                result.X-size.X*.5f-16 >= 278);
            Check(result.Y-size.Y*.5f-16>=0 && result.X+size.X*.5f+16 <= view.X);
            Vector2 second = result;
            AvoidSpellIcons(ref second,size,false,true);
            Check(result==second);
        }
    }

    static void Main()
    {
        foreach (Point view in new Point[]{
            new Point(640,480),new Point(800,450),new Point(1024,768),
            new Point(1280,720),new Point(1920,1080),new Point(2560,1440),
            new Point(3440,1440),new Point(3840,2160)})
        foreach (int width in new int[]{64,220,392,504,572,616,878,1000,1232})
        foreach (int lines in new int[]{1,2,3,5,7})
        {
            Vector2 size = new Vector2(width,26*lines);
            int left = width/2+16+view.X/20, top = 13*lines+16+view.Y/20;
            if (2*left>view.X || 2*top>view.Y) continue;
            for(int i=0;i<=12;++i)
            for(int j=0;j<=12;++j)
                Test(view,size,new Vector2(left+i*(view.X-2*left)/12,
                    top+j*(view.Y-2*top)/12));
        }
        Console.WriteLine("PASS {0} NPC box assertions",checks);
    }
}

