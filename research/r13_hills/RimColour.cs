// Read-only photometric comparison. Samples only at edges where native blue
// water and the former background are both visible in the supplied capture.
using System;
using System.IO;
using System.Drawing;
using System.Globalization;
using System.Collections.Generic;
internal static class RimColour {
    static double gain,quadratic;
    static double Smooth(double a,double b,double x) {
        double f=Math.Min(1,Math.Max(0,(x-a)/(b-a)));
        return f*f*(3-2*f);
    }
    static SVec Unit(SVec p){return p*(1/p.Length());}
    static double Sin(double x,double z,SVec a){return Math.Sin(x*a.x+z*a.z);}
    static double Mix(double x,double y,double t){return x+(y-x)*t;}
    static double Tone(double x){return x*(gain+quadratic*x);}
    static double Round(double v){return Math.Round(v,2);}
    static int[] Rgb(Color c){return new[]{(int)c.R,(int)c.G,(int)c.B};}
    static double[] MeanSea(double h) {
        double t=Smooth(.205,.585,-h),v=Smooth(0,.175,-h);
        return new[]{Tone(Mix(.333,Mix(.272,.233,t),v)),Tone(Mix(.397,Mix(.372,.331,t),v)),Tone(Mix(.443,Mix(.433,.386,t),v))};
    }
    sealed class Capture:IDisposable {
        public Bitmap Image;
        public string Name;
        public SVec Eye,Forward,Right,Up;
        double focal,cx,cy;
        public Capture(string[] line) {
            Name=Path.GetFileNameWithoutExtension(line[1]);Image=new Bitmap(line[1]);
            Eye=new SVec(double.Parse(line[2]),double.Parse(line[3]),double.Parse(line[4]));
            Forward=new SVec(double.Parse(line[5]),double.Parse(line[6]),double.Parse(line[7]));
            Right=Unit(Forward.Cross(new SVec(0,1,0)));Up=Right.Cross(Forward);
            focal=.5*Image.Height/Math.Tan(.5*double.Parse(line[8]));
            cx=.5*Image.Width-.5;cy=.5*Image.Height-.5;
        }
        public void Dispose(){Image.Dispose();}
        public SVec Ray(double px,double py){
            return Unit(Forward+Right*((px-cx)/focal)+Up*((cy-py)/focal));
        }
        public bool Project(SVec p,out double x,out double y) {
            SVec v=p-Eye;double z=v.Dot(Forward);
            x=cx+v.Dot(Right)*focal/z;y=cy-v.Dot(Up)*focal/z;
            return z>0 && x>=6 && y>=6 && x<Image.Width-6 && y<Image.Height-6;
        }
    }
    // Fit a single radiometric response using the existing bare sky in the
    // earlier hl_s1 capture. Do not fit on the edge samples being evaluated.
    static void Calibrate(Capture frame){
        double p2=0,p3=0,p4=0,t1=0,t2=0;
        for(int i=310;i<485;i++)for(int j=1;j<frame.Image.Height;j++){
            SVec d=frame.Ray(i,j);
            double h=d.y;
            if(h<=-.12 || h>.20)continue;
            SVec a=Unit(new SVec(d.x,0,d.z));
            double ridge=.105+.032*(Sin(8,5,a)+.46*Sin(-13,19,a))-Math.Abs(.023*Sin(34,-22,a)+.012*Sin(52,71,a))+.005*Sin(93,-136,a);
            double bank=.028+.013*Sin(-7,16,a)+.006*Sin(27,44,a)+.003*Sin(126,-94,a);
            double[] v;
            if(h<ridge-.01 && h>bank+.006) {
                double k=Smooth(.01,.16,h);
                v=new[]{.226+.067*k,.289+.061*k,.326+.063*k};
            } else if(h<bank-.007) {
                double k=Smooth(-.036,.046,h);
                v=new[]{.095+.070*k,.140+.088*k,.158+.086*k};
            } else continue;
            int[] p=Rgb(frame.Image.GetPixel(i,j));
            for(int c=0;c<3;c++){
                double x=v[c]; p2+=x*x;p3+=x*x*x;p4+=x*x*x*x;t1+=x*p[c];t2+=x*x*p[c];
            }
        }
        double det=p2*p4-p3*p3;
        gain=(t1*p4-t2*p3)/det;quadratic=(t2*p2-t1*p3)/det;
        if(!(gain>200 && gain<600 && !double.IsNaN(quadratic)))throw new InvalidDataException("frame transfer");
        Console.WriteLine("Fit to bare hl_s1 frame response = {0:F3} x + {1:F3} x^2",gain,quadratic);
    }
    static bool Background(Color c) {
        return Math.Abs((int)c.R-36)<=3 && Math.Abs((int)c.G-56)<=3 && Math.Abs((int)c.B-63)<=3;
    }
    static bool Water(Color c){
        return c.B>c.R+49 && c.G>c.R+26 && c.B<240 && c.B>112;
    }
    public static void Check(string output,string name,double y,Dictionary<long,int> edges,double[,] data,int[] opaque) {
        string camera=Environment.GetEnvironmentVariable("HILLS_CAPTURES");
        if(string.IsNullOrEmpty(camera))return;
        using(StreamWriter w=File.CreateText(Path.Combine(output,name+"-colour.tsv"))){
            w.WriteLine("frame\tprojected_edges\tclear_samples\tnative_r\tnative_g\tnative_b\tapprox_r\tapprox_g\tapprox_b\tdelta_r\tdelta_g\tdelta_b");
            foreach(string row in File.ReadAllLines(camera)){
                string[] line=row.Split('\t');
                if(!String.Equals(line[0],name,StringComparison.OrdinalIgnoreCase))continue;
                using(Capture frame=new Capture(line)) {
                    if(name=="hl_s1")Calibrate(frame);
                    if(!(gain>0))throw new InvalidDataException("missing calibration");
                    var sums=new double[6];int count=0,visible=0;
                    foreach(var edge in edges){
                        if(edge.Value!=1)continue;
                        int i=(int)(edge.Key>>32),j=(int)edge.Key;
                        if(opaque[i]==0 && opaque[j]==0)continue;
                        double ax,ay,bx,by;
                        if(!frame.Project(new SVec(data[i,0],y,data[i,1]),out ax,out ay) ||
                           !frame.Project(new SVec(data[j,0],y,data[j,1]),out bx,out by))continue;
                        visible++;
                        double dx=bx-ax,dy=by-ay,m=Math.Sqrt(dx*dx+dy*dy);
                        if(m<.01)continue;
                        int steps=(int)Math.Max(1,Math.Floor(m/3));
                        for(int k=0;k<steps;k++){
                            double x=ax+dx*(k+.5)/steps,b=ay+dy*(k+.5)/steps;
                            foreach(int sign in new[]{1,-1}){
                                int u=(int)Math.Round(x+sign*dy*5/m),v=(int)Math.Round(b-sign*dx*5/m);
                                int ou=(int)Math.Round(x-sign*dy*5/m),ov=(int)Math.Round(b+sign*dx*5/m);
                                Color c=frame.Image.GetPixel(u,v);
                                if(!Water(c)||!Background(frame.Image.GetPixel(ou,ov)))continue;
                                var p=Rgb(c);var predicted=MeanSea(frame.Ray(u,v).y);
                                for(int l=0;l<3;l++){sums[l]+=p[l];sums[l+3]+=predicted[l];}
                                count++;break;
                            }
                        }
                    }
                    w.Write("{0}\t{1}\t{2}",frame.Name,visible,count);
                    if(count>0) {
                        foreach(double x in sums)w.Write("\t"+Round(x/count));
                        for(int l=0;l<3;l++)w.Write("\t"+Round((sums[l+3]-sums[l])/count));
                    }
                    w.WriteLine();
                }
            }
        }
    }
}
