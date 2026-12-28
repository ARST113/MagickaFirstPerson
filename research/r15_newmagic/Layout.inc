using System;
using Microsoft.Xna.Framework;
using Box = Magicka.Graphics.TextBox;
namespace Magicka.Graphics {
    public class TextBox { public object Owner; public int Width, Height; public bool Visible; }
    public class CutsceneText : TextBox { }
}
class RenderManager {
    public static RenderManager Instance = new RenderManager();
    public Point ScreenSize;
}
class Player { public Box ObtainedTextBox; }
class SpellList { public int Count; }
class Avatar {
    public Player Player = new Player();
    public SpellList SpellQueue = new SpellList();
}
class Layout {
    static bool RenderActive, sRemapped, sCombatHud;
    static Avatar sAvatar;
    static int checks;
    // ORIGINAL
    // HOOK
    static void Check(bool success, string label) {
        ++checks;
        if(!success)throw new Exception(label);
    }
    static Rectangle Draw(Box b,bool old, float scale) {
        bool screen=false,force=true;
        Vector3 p=Vector3.Zero;
        Point r=RenderManager.Instance.ScreenSize;
        Vector2 size=new Vector2(b.Width,b.Height);
        if(old) Original(b,size,ref p,ref screen,ref force);
        else PositionLocalDialog(b,size,ref p,ref screen,ref force);
        Check(screen && !force, "no local anchor");
        int x=(int)Math.Floor(r.X*.5f*(1+p.X)),y=(int)Math.Floor(r.Y*.5f*(1+p.Y));
        int hw=(int)Math.Ceiling(.5f*b.Width*scale+16),hh=(int)Math.Ceiling(.5f*b.Height*scale+16);
        return new Rectangle(x-hw,y-hh,2*hw,2*hh);
    }
    public static int Main() {
        try {
            Avatar a=new Avatar();
            Box book=new Box();book.Owner=a;book.Width=337;book.Height=23;book.Visible=true;
            a.Player.ObtainedTextBox=book;
            for(int flags=0;flags<128;++flags) {
                Box b=(flags&1)!=0 ? new Magicka.Graphics.CutsceneText() : new Box();
                sAvatar=(flags&2)!=0 ? null : a;
                b.Owner=(flags&4)!=0 ? new object() : a;
                bool screen=(flags&8)!=0, force=(flags&16)==0;
                RenderActive=(flags&32)==0; sRemapped=(flags&64)==0;
                Vector3 v=new Vector3(1,2,3);
                RenderManager.Instance.ScreenSize=new Point(1280,720);
                PositionLocalDialog(b,new Vector2(560,52),ref v,ref screen,ref force);
                if(flags==0)Check(screen&&!force&&v.Z==0,"local box missed");
                else Check(screen==((flags&8)!=0)&&force==((flags&16)==0)&&v==new Vector3(1,2,3),"foreign box "+flags);
            }
            RenderActive=sRemapped=sCombatHud=true;sAvatar=a;
            Box speech=new Box();speech.Owner=a;speech.Visible=true;
            int[,] resolutions={{640,480},{800,450},{800,600},{1024,768},{1280,720},{1366,768},{1920,1080},{2560,1440},{3440,1440},{3840,2160}};
            int[,] sizes={{560,52},{572,26},{551,78},{234,26},{178,26},{157,26},{385,26},{310,26},{600,78},{600,26}};
            int n=0;
            for(int i=0;i<resolutions.GetLength(0);i++) {
                int w=resolutions[i,0],h=resolutions[i,1];RenderManager.Instance.ScreenSize=new Point(w,h);
                for(int j=0;j<sizes.GetLength(0);j++) {
                    speech.Width=sizes[j,0];speech.Height=sizes[j,1];
                    Rectangle orig=Draw(speech,true,1);
                    book.Visible=false; Check(Draw(speech,false,1)==orig,"C22 standalone changed");
                    book.Visible=true;book.Owner=new object();Check(Draw(speech,false,1)==orig,"other avatar");
                    book.Owner=a;a.Player.ObtainedTextBox=null;Check(Draw(speech,false,1)==orig,"missing pickup");
                    a.Player.ObtainedTextBox=book;
                    for(int queue=0;queue<=1;queue++) {
                        a.SpellQueue.Count=queue*5;
                        for(int k=0;k<=20;k++) {
                            float t=k/20f; Rectangle d=Draw(speech,false,t);
                            Rectangle p=Draw(book,false,1);
                            Check(p==Draw(book,true,1),"book moved");
                            Check(d.Bottom+10<=p.Top,"overlap "+w+"x"+h+" "+d+" "+p);
                            Check(d.Top>=0 && d.Left>=0 && d.Right<=w && d.Bottom<=h,"clipped "+w+" "+d);
                            Check(d.Left>=277 || d.Bottom<=h-164,"keyboard overlap");
                            if(queue>0)Check(d.Bottom<=.75f*h || d.Top>=.82f*h-1,"queue overlap "+w+" "+d);
                            if(j==0&&k==20&&w==1280){
                                Check(orig.Intersects(p),"R15c overlap not reproduced");
                                Console.WriteLine("C21 queue {0} before {1} after {2} pickup {3}",queue,orig,d,p);
                            }
                            ++n;
                        }
                    }
                }
            }
            Console.WriteLine("PASS 128 gate cases, {0} layout states and {1} checks",n,checks); return 0;
        }catch(Exception e){Console.WriteLine(e.Message);return 1;}
    }
}
