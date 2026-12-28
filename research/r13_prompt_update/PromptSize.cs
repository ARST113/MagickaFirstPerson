using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
class PromptSize {
    static List<RectangleF> actual=new List<RectangleF>();
    static int overlap,overflow,labels;
    static float smallestGap=999;
    static SizeF Ink(string text, Font font, float x, float y, int width, int height, bool caption){
        using(Bitmap bitmap=new Bitmap(900,80))
        using(Graphics g=Graphics.FromImage(bitmap)){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            SizeF bytes=g.MeasureString(text,font);
            if(caption){x=(width-bytes.Width)/2.0f;y=(height-bytes.Height)/2.0f;}
            int offX=(int)Math.Floor(x),offY=(int)Math.Floor(y);
            g.DrawString(text,font,Brushes.White,8+x-offX,8+y-offY);
            int l=900,t=80,r=-1,b=-1;
            for(int j=0;j<80;j++)for(int i=0;i<Math.Min(900,bytes.Width+20);i++){
                if(bitmap.GetPixel(i,j).A==0)continue;
                l=Math.Min(l,i);t=Math.Min(t,j);r=Math.Max(r,i);b=Math.Max(b,j);
            }
            if(r<l||b<t)throw new Exception("No glyphs "+text);
            RectangleF shape=RectangleF.FromLTRB(offX+l-8,offY+t-8,offX+r-7,offY+b-7);
            Console.WriteLine("{0}x{1} measured={2:F1}x{3:F1} ink=({4},{5})-({6},{7}) marginR={8} marginB={9} {10}",
                width,height,bytes.Width,bytes.Height,shape.Left,shape.Top,shape.Right,shape.Bottom,width-shape.Right,height-shape.Bottom,text);
            if(shape.Left<2||shape.Top<2||shape.Right>width-2||shape.Bottom>height-2)overflow++;
            if(!caption) {
                foreach(RectangleF other in actual){
                    if(shape.IntersectsWith(other))overlap++;
                    if(shape.Top<other.Bottom&&shape.Bottom>other.Top)
                        smallestGap=Math.Min(smallestGap,Math.Max(shape.Left-other.Right,other.Left-shape.Right));
                }
                actual.Add(shape);
            }
            labels++;
            return new SizeF(shape.Width,shape.Height);
        }
    }
    static void Label(string s,Font f,int x,int y){Ink(s,f,x,y,662,490,false);}
    static int Main(){
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        string[] m=File.ReadAllLines("Make-captions.txt");
        string[] d=File.ReadAllLines("Draw-captions.txt");
        if(m.Length!=44||d.Length<4||m[43]!=d[0]+"."||d[1]!="G"||d[2]!="V")throw new InvalidDataException("Staged captions differ");
        using(Font title=new Font(m[0],26,FontStyle.Bold,GraphicsUnit.Pixel))
        using(Font label=new Font(m[1],18,FontStyle.Regular,GraphicsUnit.Pixel))
        using(Font key=new Font(m[2],18,FontStyle.Bold,GraphicsUnit.Pixel)){
            Console.WriteLine("Fonts "+title.Name+" / "+label.Name+" / "+key.Name);
            SizeF prompt=Ink(d[0],key,0,0,380,36,true);
            Ink(d[1],key,0,0,44,30,true);
            Ink(d[2],key,0,0,44,30,true);
            Ink(d[3],key,0,0,194,34,true);
            foreach(Point screen in new Point[]{new Point(640,360),new Point(800,450),new Point(1024,768),new Point(1280,720),new Point(1920,1080)}){
                float scale=Math.Min(screen.X/1120f,screen.Y/660f);
                int pw=(int)(380*scale),ph=(int)(36*scale),w=(int)(662*scale),h=(int)(490*scale);
                int y=screen.Y/2-ph-(int)(20*scale);
                Console.WriteLine("Screen {0}x{1} prompt {2}x{3} at {4},{5}, ink {6:F1}x{7:F1}, help {8}x{9}",
                    screen.X,screen.Y,pw,ph,(screen.X-pw)/2,y,prompt.Width*pw/380f,prompt.Height*ph/36f,w,h);
                if(pw>screen.X||y<0||y+ph>=screen.Y||w>screen.X||h>screen.Y)overflow++;
            }
            for(int swap=0;swap<2;swap++){
                actual.Clear();
                Label(m[3],title,23,16);
                Label(m[4],label,522,21);
                for(int i=0;i<8;i++)Label(m[i+5],key,23+(i%4)*157,76+(i/4)*34);
                string hit=m[13+swap],cast=m[15+swap];
                string[] keys={m[17],m[18],m[19],m[20],m[21],m[22],hit,cast,m[23]+cast,m[24],m[25],m[26]};
                for(int i=0;i<12;i++){
                    int x=i<6?23:310,y=165+(i%6)*32;
                    Label(keys[i],key,x,y);
                    Label(m[27+i],label,x+(i<6?92:120),y);
                }
                Label(m[39],key,23,378);
                Label(m[40],label,115,378);
                Label(m[41],label,115,407);
                Label(m[42],key,23,445);
                Label(m[43],label,115,445);
            }
        }
        Console.WriteLine("labels={0} overflow={1} overlaps={2} smallest row gap={3}px",labels,overflow,overlap,smallestGap);
        return (overflow+overlap)>0?1:0;
    }
}
