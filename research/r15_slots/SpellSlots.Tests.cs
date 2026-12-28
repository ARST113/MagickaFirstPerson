using System;
using MagickaFirstPerson;
class Checks
{
    static int selections;
    static void Check(bool ok) { if (!ok) throw new Exception("Invalid slot or overlapping HUD"); }
    static void Visit(int packed, int depth)
    {
        Check(SpellSlots.Count(packed)==depth);
        if (depth == 5) { Check(SpellSlots.Append(packed,depth,1) == -1); return; }
        for (int i=0; i<10; ++i)
        {
            int value=SpellSlots.Append(packed,depth,1<<i);
            Check(SpellSlots.Tile(value,depth)==i);
            for (int j=0; j<depth; ++j) Check(SpellSlots.Tile(packed,j)==SpellSlots.Tile(value,j));
            ++selections;
            Visit(value,depth+1);
        }
    }
    static void Main()
    {
        Visit(0,0);
        foreach (int i in new int[]{-1,0,3,111,1024,65535}) Check(SpellSlots.Append(0,0,i)<0);
        int layouts=0;
        for (int h=480;h<=2160;h+=4)
            foreach (float ratio in new float[]{1.25f,4f/3f,1.6f,16f/9f,21f/9f,32f/9f})
            {
                int w=(int)Math.Round(h*ratio),x,y;
                float scale=SpellSlots.Layout(w,h,out x,out y);
                int r=x+(int)Math.Round(SpellSlots.Width*scale),b=y+(int)Math.Round(SpellSlots.Height*scale);
                Check(x>=0 && r<=w && b<=h && scale>0);
                Check((x>=272 || b<h-152) && y>h*.736f && b<=h*.82f+1);
                int wx,wy;
                float ws=SpellSlots.WeaponLayout(w,h,out wx,out wy);
                Check(ws>0 && wx>=0 && wy>=y && (wx>r || wy>b));
                Check(wy+Math.Round(ws*SpellSlots.Height)<=h);
                for(int n=1;n<=5;++n)
                {
                    int right=wx+(int)Math.Round(ws*SpellSlots.WeaponWidth(n));
                    Check(right<=w && right>wx && wx+(84+(n-1)*48+22)*ws<=right);
                }
                ++layouts;
            }
        Console.WriteLine("PASS ordered spell HUD: {0} resolved combinations, {1} layouts, {2} weapon strips",selections,layouts,layouts*5);
    }
}
