using System;
using Microsoft.Xna.Framework;
namespace Magicka.Graphics {
    public class TextBox { public object Owner; }
    public class CutsceneText : TextBox { }
}
class RenderManager {
    public static RenderManager Instance = new RenderManager();
    public Point ScreenSize;
}
class Layout {
    static bool RenderActive, sRemapped;
    static object sAvatar;
    // HOOK
    public static int Main() {
        try {
            object a = new object();
            for(int flags=0;flags<128;++flags) {
                Magicka.Graphics.TextBox b = (flags&1)!=0 ? new Magicka.Graphics.CutsceneText() : new Magicka.Graphics.TextBox();
                sAvatar = (flags&2)!=0 ? null : a;
                b.Owner = (flags&4)!=0 ? new object() : a;
                bool screen = (flags&8)!=0, force = (flags&16)==0;
                RenderActive = (flags&32)==0; sRemapped=(flags&64)==0;
                Vector3 v = new Vector3(1,2,3);
                RenderManager.Instance.ScreenSize=new Point(1280,720);
                PositionLocalDialog(b, new Vector2(572,26), ref v, ref screen, ref force);
                if (flags==0 && (!screen || force || v.Z!=0)) throw new Exception("local box missed");
                if (flags!=0 && (screen!=((flags&8)!=0) || force!=((flags&16)==0) || v!=new Vector3(1,2,3)))
                    throw new Exception("unrelated box changed "+flags);
            }
            RenderActive = sRemapped = true; sAvatar = a;
            Magicka.Graphics.TextBox box=new Magicka.Graphics.TextBox(); box.Owner=a;
            int[,] resolutions={{640,480},{800,450},{800,600},{1024,768},{1280,720},{1366,768},{1920,1080},{2560,1440},{3440,1440},{3840,2160}};
            int[,] sizes={{572,26},{551,78},{234,26},{178,26},{157,26},{385,26},{310,26},{600,78},{600,26}};
            int n=0;
            for(int i=0;i<resolutions.GetLength(0);i++) {
                int w=resolutions[i,0],h=resolutions[i,1]; RenderManager.Instance.ScreenSize=new Point(w,h);
                for(int j=0;j<sizes.GetLength(0);j++) {
                    Vector2 size=new Vector2(sizes[j,0],sizes[j,1]);
                    bool screen=false,force=true; Vector3 v=new Vector3(32,2,-47);
                    PositionLocalDialog(box,size,ref v,ref screen,ref force);
                    int x=(int)Math.Floor(w*.5f*(1+v.X)),y=(int)Math.Floor(h*.5f*(1+v.Y));
                    for(int step=0;step<=20;step++) {
                        float x0=x-size.X*step/40f-16, x1=2*x-x0;
                        float y0=y-size.Y*step/40f-16, y1=2*y-y0;
                        if(x0<0 || y0<0 || x1>w || y1>h)throw new Exception("clipped "+w+" "+size);
                        if(x0<277 && y1>h-164)throw new Exception("key overlap "+w+" "+size);
                        if(y1>h*.75f && y0<h*.82f) throw new Exception("queue overlap "+w+" "+size);
                        n++;
                    }
                    if(j==0) Console.WriteLine("{0}x{1} bridge -> center {2},{3}, text starts x={4}",w,h,x,y,x-286);
                }
            }
            Console.WriteLine("PASS 128 gate cases, {0} bounded + key and queue clearances",n);
            return 0;
        }catch(Exception e){Console.WriteLine(e.Message);return 1;}
    }
}
