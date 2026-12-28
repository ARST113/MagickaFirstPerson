// Read-only stock XNB analysis. No images or texture binaries are written.
using System;
using System.IO;
using System.Globalization;
internal static class Rock {
    static void Main(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        foreach(string name in args) {
            var t=XnbTextureDecode.ReadTexture(name);
            string f=XnbTextureDecode.SurfaceFormatName(t.Format);
            var tex=XnbTextureDecode.DecodeMip(t.Mips[0],f);
            double[] totals=new double[3];
            int[] hist=new int[256];int n=tex.Length/4;
            for(int p=0;p<n;p++){
                int b=tex[4*p],g=tex[4*p+1],r=tex[4*p+2];
                int y=(r*54+g*183+b*19+128)/256;
                totals[0]+=r; totals[1]+=g; totals[2]+=b;hist[y]++;
            }
            Console.Write("{0} {1} {2}x{3}  mean RGB=({4:F2},{5:F2},{6:F2})  luma p0/2/10/50/90/98/100=",Path.GetFileName(name),f,t.Width,t.Height,totals[0]/n,totals[1]/n,totals[2]/n);
            int next=0,count=0;
            foreach(double q in new[]{1E-10,.02,.1,.5,.9,.98,1.0}) {
                while(count<q*n&&next<256)count+=hist[next++];
                Console.Write(" {0}",next-1);
            }
            Console.WriteLine();
        }
    }
}
