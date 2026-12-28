// UI-independent test. Text/layout snippets are taken from the patched copy.
using System;
using System.IO;
using System.Drawing;
using System.Globalization;
using MagickaFirstPerson;
class HintProbe {
    enum Language { rus,deu,fra,hun,ita,pol,spa,eng,other }
    class LanguageManager {
        public static LanguageManager Instance=new LanguageManager();
        public Language CurrentLanguage;
    }
    class RuntimeHooks {
        public static bool FpsLayout=true,ControlHelp,EscapePrompt,MagickPrompt;
        public static int AimCursor,SpellWheelView;
    }
    class GraphicsDevice {}
    class Texture2D {
        public bool IsDisposed;
        public string Name;
        public int Width,Height;
        public Texture2D(string caption,int width,int height){ Name=caption;Width=width;Height=height; }
        public void Dispose(){IsDisposed=true;}
    }
    static int checks=0,labels=0;
    static void Check(bool success,string detail){checks++;if(!success)throw new Exception(detail);}
    static Texture2D Make(GraphicsDevice device,int width,int height,string caption){
        return new Texture2D(caption,width,height);
    }
    static Texture2D card=new Texture2D("help",662,630),tip=new Texture2D("tip",194,34),
        escape=new Texture2D("escape",380,36),magick=new Texture2D("G",44,30),prompt=new Texture2D("V",44,30);
    static int firstFrame=Environment.TickCount-9999;
    static GraphicsDevice device=new GraphicsDevice();
    // INSERT_APPROACH
    static Texture2D Show(int aim,int w,int h){
        RuntimeHooks.AimCursor=aim;
        // INSERT_PRIORITY
        // INSERT_WHEEL
        if(t!=null){
            float scale=Math.Min(w/1120f,h/660f);
            // INSERT_LAYOUT
            Check(tw>0 && tw<=w && y>=0 && y+th<=h,"viewport");
            if(t==approach){
                Check(y>h/2+.080f*h,"occluded sight or native name");
                Check(y+th<h*.73f,"overlap with spell queue");
            }
        }
        return t;
    }
    static void Locale(){
        int[,] frames={{800,450},{1024,768},{1280,1024},{1280,720},{1920,1080},{2560,1080},{3840,1080},{3840,2160}};
        using(Font key=new Font("Segoe UI",18f,FontStyle.Bold,GraphicsUnit.Pixel))
        using(Bitmap blank=new Bitmap(200,40))
        using(Graphics graphics=Graphics.FromImage(blank)){
            graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Texture2D previous=null;
            foreach(Language lang in Enum.GetValues(typeof(Language))){
                LanguageManager.Instance.CurrentLanguage=lang;
                Texture2D hint=Show(-5,800,450);
                Check(hint!=null&&hint!=prompt&&!hint.IsDisposed,"missing far text");
                Check(previous==null||previous.IsDisposed,"locale texture leak");
                Check(lang!=Language.rus||hint.Name=="Подойдите ближе","rus");
                Check(lang!=Language.eng&&lang!=Language.other||hint.Name=="Move closer","eng/fallback");
                SizeF size=graphics.MeasureString(hint.Name,key);
                Check(size.Width+8<hint.Width&&size.Height+4<hint.Height,"font overflow "+lang);
                Console.WriteLine("{0}: {1} {2:F1}x{3:F1} fits {4}x{5}",lang,hint.Name,size.Width,size.Height,hint.Width,hint.Height);
                for(int i=0;i<frames.GetLength(0);i++)foreach(int cursor in new int[]{1,2,3,5}){
                    int w=frames[i,0],h=frames[i,1];
                    Check(Show(-cursor,w,h)==hint,"cache/negative cursor");
                    Check(Show(cursor,w,h)==prompt,"missing V");
                    Check(Show(0,w,h)==null,"no target");
                    labels+=3;
                }
                previous=hint;
            }
        }
        approach.Dispose();
        Check(!Show(-2,800,450).IsDisposed,"restore disposed texture");
        RuntimeHooks.FpsLayout=false;Check(Show(-5,800,450)==null,"classic layout changed"); RuntimeHooks.FpsLayout=true;
        firstFrame=Environment.TickCount;Check(Show(0,800,450)==tip,"startup");Check(Show(-5,800,450)==approach,"startup overrides target");
        RuntimeHooks.SpellWheelView=1;Check(Show(-5,800,450)==null,"dial");
        RuntimeHooks.MagickPrompt=true;Check(Show(-5,800,450)==null,"dial with G");
        RuntimeHooks.SpellWheelView=0;Check(Show(-5,800,450)==magick,"magick");
        RuntimeHooks.EscapePrompt=true;Check(Show(-5,800,450)==escape,"grab");
        RuntimeHooks.ControlHelp=true;Check(Show(-5,800,450)==card,"help");
    }
    static void Buttons(){
        FpsButtons use=new FpsButtons();
        foreach(bool available in new bool[]{false,true}){
            use.Reset();use.Update(false,false,false,false,false,false);
            use.Update(false,false,false,true,false,available);
            Check(use.RouteUse(false,available)==available,"native route");
            Check(use.UseFallback!=available,"manual fallback");
            use.Update(false,false,false,true,false,available);
            Check(!use.RouteUse(false,available)&&!use.UseFallback,"held V repeats");
        }
    }
    static void Main(){
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        Locale(); Buttons();
        Console.WriteLine("PASS {0} checks including {1} HUD states, 8 installed languages and fallback, V route/hold",checks,labels);
    }
}
