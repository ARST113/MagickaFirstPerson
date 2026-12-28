using System;
using Microsoft.Xna.Framework;
using MagickaFirstPerson;

internal static class HintPlacementTests
{
    public static int Main()
    {
        int checks = 0;
        foreach (Point screen in new Point[] {new Point(800,600),new Point(1024,768),
            new Point(1280,720),new Point(1366,768),new Point(1920,1080),
            new Point(2560,1080),new Point(3440,1440),new Point(3840,2160)})
        {
            float scale = Math.Min(screen.X/1120f, screen.Y/720f);
            foreach (float height in new float[] {32, 64, 80, 118, 144})
            {
                foreach (float width in new float[] {.5f, .8f, .9f})
                {
                    Vector2 box = new Vector2(width*screen.X, height);
                    foreach (float left in new float[] {(screen.X-box.X)/2f, .95f*screen.X-box.X})
                    {
                        float y = RuntimeHooks.HintCenter(72,box,screen,left);
                        float minY = left < 240f*scale+20f ? 112f*scale+18f : 64f;
                        if (y-height/2 < minY || y+height/2+12 > screen.Y)
                            throw new Exception("HUD collision on " + screen + " size " + box +
                                " predicted y=" + y + " min=" + minY.ToString("R") + " left=" + left +
                                " difference=" + (y-height/2-minY).ToString("R"));
                        ++checks;
                    }
                }
            }
        }
        Console.WriteLine("PASS: " + checks + " wide and narrow hint placements");
        return 0;
    }
}
