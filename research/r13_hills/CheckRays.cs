// Offline comparison of the background ray mask and the captured flat colour.
using System;
using System.IO;
using System.Drawing;
using System.Globalization;
internal static class CheckRays {
    static double Smooth(double lo,double hi,double x) {
        double t=Math.Max(0,Math.Min(1,(x-lo)/(hi-lo)));
        return t*t*(3-2*t);
    }
    static void Check(string[] f) {
        string file=f[0], label=Path.GetFileNameWithoutExtension(file);
        double x=double.Parse(f[1]),y=double.Parse(f[2]),z=double.Parse(f[3]);
        double fx=double.Parse(f[4]),fy=double.Parse(f[5]),fz=double.Parse(f[6]);
        bool ruins=f[8]=="hl_s4",boss=f[8].Equals("hl_s5BF",StringComparison.OrdinalIgnoreCase);
        double slope=ruins?1.17625:.76,intercept=ruins?60.565:18,depth=ruins?17:22;
        double horizontal=Math.Sqrt(fx*fx+fz*fz);
        double rx=-fz/horizontal, rz=fx/horizontal;
        double ux=-rz*fy,uy=rz*fx-rx*fz,uz=rx*fy;
        using(Bitmap b=new Bitmap(file)){
            int samples=0,sea=0,land=0,fade=0,untouched=0;
            double focal=.5*b.Height/Math.Tan(.5*double.Parse(f[7]));
            for(int j=0;j<b.Height;j++)for(int i=0;i<b.Width;i++) {
                Color pixel=b.GetPixel(i,j);
                // Only the exact uniform low-hill colour from R13k.
                if (pixel.R!=36 || pixel.G!=56 || pixel.B!=63)continue;
                double du=(i+.5-.5*b.Width)/focal, dv=(.5*b.Height-j-.5)/focal;
                double dx=fx+du*rx+dv*ux, dy=fy+dv*uy, dz=fz+du*rz+dv*uz;
                double len=Math.Sqrt(dx*dx+dy*dy+dz*dz);
                dx/=len;dy/=len;dz/=len;
                if(dy>=-.036)continue;
                double range=Math.Max(.01,y+depth)/Math.Max(.012,-dy);
                double coast=x+z*slope;
                double dot=dx+slope*dz;
                double shore=coast+275*dot/Math.Sqrt(Math.Max(.0001,dx*dx+dz*dz))-intercept;
                double mask=Math.Max(Smooth(-30,4,shore),Smooth(.075,.29,-dy));
                double c=Smooth(-16,1,coast+range*dot-intercept);
                if (boss) {
                    double d=275/Math.Sqrt(Math.Max(.0001,dx*dx+dz*dz));
                    double a=x+d*dx,bz=z+d*dz;
                    c=1;mask=Smooth(-30,4,Math.Max(a-54,Math.Min(-bz-166,a)));
                }
                samples++;
                if(mask<.05)untouched++;
                else if(c>.95 && mask>.95)sea++;
                else if(c<.05 && mask>.95)land++;
                else fade++;
            }
            Console.WriteLine("{0} R13k flat RGB(36,56,63) below horizon={1}, sea={2}, mist={3}, mix={4}, kept={5}",label,samples,sea,land,fade,untouched);
            if(label=="crashSeaK4"||label=="crashSeaK5") {
                if(samples<10000 || sea<samples*.88) throw new InvalidDataException("coast coverage");
            }
        }
    }
    static void Main(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        foreach(string row in File.ReadAllLines(args[0]))Check(row.Split('\t'));
        double bridge=-2.3188-.76*13.8969;
        if(Smooth(2,19,bridge)!=0)throw new InvalidDataException("bridge");
        Console.WriteLine("PASS bridge centre x=-2.3188 z=-13.8969, vertical ray water weight=0");
    }
}
